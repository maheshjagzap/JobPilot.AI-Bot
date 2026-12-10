using JobApplyBot.Helpers;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace JobApplyBot.Services;

/// <summary>
/// No-DB email sender. Works off an in-memory list of pending send records.
/// Credentials come from appsettings.json (Smtp section).
/// </summary>
public class NoDbEmailSenderService : BackgroundService
{
    private readonly InMemoryStore _store;
    private readonly IConfiguration _config;
    private readonly ILogger<NoDbEmailSenderService> _logger;
    private readonly IWebHostEnvironment _env;

    private volatile bool _running = false;
    private CancellationTokenSource? _batchCts;
    private List<int>? _pendingIds;

    public bool IsRunning => _running;

    public NoDbEmailSenderService(
        InMemoryStore store,
        IConfiguration config,
        ILogger<NoDbEmailSenderService> logger,
        IWebHostEnvironment env)
    {
        _store  = store;
        _config = config;
        _logger = logger;
        _env    = env;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.CompletedTask;

    /// <summary>Queue a batch of send-record IDs and start processing.</summary>
    public void Start(List<int> recordIds)
    {
        if (_running) return;
        _running    = true;
        _pendingIds = recordIds;
        _batchCts   = new CancellationTokenSource();
        _ = ProcessAsync(_batchCts.Token);
    }

    public void Stop() => _batchCts?.Cancel();

    private async Task ProcessAsync(CancellationToken ct)
    {
        var delay = _config.GetValue<int>("ApplicationSettings:DelayBetweenEmailsMs", 3000);

        try
        {
            var ids = _pendingIds ?? new List<int>();
            _pendingIds = null;

            foreach (var id in ids)
            {
                if (ct.IsCancellationRequested) break;

                // Work on a snapshot — the list is shared
                var record = _store.SendHistory.FirstOrDefault(r => r.Id == id);
                if (record == null) continue;

                _store.UpdateSendRecord(id, "Processing");

                var (ok, err) = await SendAsync(record, ct);

                if (ok)
                {
                    _store.UpdateSendRecord(id, "Sent", sentAt: DateTime.UtcNow);
                    _logger.LogInformation("Email sent to {Email}", record.Email);
                }
                else
                {
                    _store.UpdateSendRecord(id, "Failed", error: err);
                    _logger.LogWarning("Email failed for {Email}: {Err}", record.Email, err);
                }

                await Task.Delay(delay, ct);
            }

            _logger.LogInformation("Email batch complete.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Email batch stopped by user.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in email sender.");
        }
        finally
        {
            _running = false;
        }
    }

    private async Task<(bool Ok, string? Error)> SendAsync(SendRecord record, CancellationToken ct)
    {
        var host     = _config["Smtp:Host"]     ?? "smtp.gmail.com";
        var username = _config["Smtp:Username"] ?? "";
        var password = _config["Smtp:Password"] ?? "";
        var fromName = _config["Smtp:FromName"] ?? username;
        var portRaw  = _config["Smtp:Port"]     ?? "587";
        var port     = int.TryParse(portRaw, out var p) ? p : 587;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return (false, "SMTP credentials are not configured in appsettings.json.");

        // Attach default resume if it exists on disk
        var resume  = _store.GetDefaultResume();
        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        string? resumePath = null;
        if (resume != null)
        {
            resumePath = FileHelper.GetFullPath(webRoot, resume.FilePath);
            if (!File.Exists(resumePath)) resumePath = null;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromName, username));
            message.To.Add(new MailboxAddress(record.Email, record.Email));
            message.Subject = record.Subject;

            var builder = new BodyBuilder { TextBody = record.Body };

            if (resumePath != null)
                builder.Attachments.Add(resumePath);

            message.Body = builder.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(host, port, SecureSocketOptions.StartTls, ct);
            try
            {
                await client.AuthenticateAsync(username, password, ct);
                await client.SendAsync(message, ct);
            }
            finally
            {
                try { await client.DisconnectAsync(true, ct); } catch { /* best effort */ }
            }

            return (true, null);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return (false, ex.Message); }
    }
}
