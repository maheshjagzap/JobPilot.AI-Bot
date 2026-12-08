using JobApplyBot.Data;
using JobApplyBot.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace JobApplyBot.Helpers;

/// <summary>
/// Background service that processes Pending applications and sends emails via Gmail SMTP.
/// A simple in-process queue suitable for a single-user application.
/// </summary>
public class EmailSenderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<EmailSenderService> _logger;
    private readonly IWebHostEnvironment _env;

    // Thread-safe state
    private volatile bool _running = false;
    private CancellationTokenSource? _batchCts;
    private int _currentUserId = 0;
    private List<int>? _targetApplicationIds = null;

    public bool IsRunning => _running;

    public EmailSenderService(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<EmailSenderService> logger,
        IWebHostEnvironment env)
    {
        _scopeFactory = scopeFactory;
        _config       = config;
        _logger       = logger;
        _env          = env;
    }

    /// <summary>
    /// On startup, reset any applications stuck in Processing state back to Pending.
    /// This handles the case where the app crashed mid-send.
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResetStuckProcessingRecordsAsync();

        // Service stays alive but only processes when Start() is called
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task ResetStuckProcessingRecordsAsync()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<JobApplyBotDbContext>();

            var stuckCount = await db.Applications
                .Where(a => a.Status == ApplicationStatus.Processing)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, ApplicationStatus.Pending));

            if (stuckCount > 0)
                _logger.LogWarning(
                    "Reset {Count} application(s) from Processing to Pending on startup (previous session may have crashed).",
                    stuckCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset stuck Processing records on startup.");
        }
    }

    /// <summary>
    /// Starts processing all Pending applications for the given user.
    /// When <paramref name="applicationIds"/> is provided, ONLY those
    /// applications are processed (targeted batch, used by Quick Email);
    /// the user's other pending applications are left untouched.
    /// </summary>
    public void Start(int userId, List<int>? applicationIds = null)
    {
        if (_running) return;
        _running              = true;
        _currentUserId        = userId;
        _targetApplicationIds = applicationIds is { Count: > 0 } ? applicationIds : null;
        _batchCts             = new CancellationTokenSource();
        _ = ProcessPendingAsync(_batchCts.Token);
    }

    /// <summary>Signals the current batch to stop after the current email completes.</summary>
    public void Stop()
    {
        _batchCts?.Cancel();
        // _running is set to false in the finally block of ProcessPendingAsync
    }

    private async Task ProcessPendingAsync(CancellationToken ct)
    {
        var delay    = _config.GetValue<int>("ApplicationSettings:DelayBetweenEmailsMs", 3000);
        var maxBatch = _config.GetValue<int>("ApplicationSettings:MaxEmailsPerBatch", 50);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<JobApplyBotDbContext>();

            // Capture the targeted IDs for this run (null = all pending)
            var targetIds = _targetApplicationIds;
            _targetApplicationIds = null;

            var query = db.Applications
                .Where(a => a.Status == ApplicationStatus.Pending
                         && a.Recruiter.UserId == _currentUserId);

            if (targetIds != null)
                query = query.Where(a => targetIds.Contains(a.Id));

            var pending = await query
                .Include(a => a.Recruiter)
                .Include(a => a.Resume)
                .OrderBy(a => a.CreatedAt)
                .Take(maxBatch)
                .ToListAsync(ct);

            _logger.LogInformation(
                "Email sender started for user {UserId}. {Count} pending application(s) found.{Scope}",
                _currentUserId, pending.Count,
                targetIds != null ? " (Targeted batch, only Quick Email applications will be sent.)" : "");

            foreach (var app in pending)
            {
                if (ct.IsCancellationRequested) break;

                // Mark as Processing before attempting send
                app.Status = ApplicationStatus.Processing;
                await db.SaveChangesAsync(ct);

                var (outcome, error) = await SendEmailAsync(app, ct);

                // outcome: 1 = accepted by SMTP server, 0 = definitely failed,
                //          2 = uncertain (never auto-retried to avoid duplicates)
                var success = outcome == 1;
                app.Status = success ? ApplicationStatus.Sent : ApplicationStatus.Failed;
                app.SentAt = success ? DateTime.UtcNow : null;

                // Log the attempt regardless of outcome
                await db.EmailLogs.AddAsync(new EmailLog
                {
                    ApplicationId  = app.Id,
                    RecipientEmail = app.Recruiter.Email,
                    Subject        = app.Subject,
                    Status         = app.Status,
                    ErrorMessage   = error,
                    SentAt         = success ? DateTime.UtcNow : null,
                    CreatedAt      = DateTime.UtcNow
                }, ct);

                await db.SaveChangesAsync(ct);

                if (success)
                    _logger.LogInformation(
                        "Email sent to {Email} (Application #{Id}). Note: SMTP acceptance does not guarantee delivery.",
                        app.Recruiter.Email, app.Id);
                else if (outcome == 2)
                    _logger.LogWarning(
                        "Delivery status for {Email} (Application #{Id}) is UNCERTAIN: {Error}. Recorded for manual review; not retried to avoid duplicate sends.",
                        app.Recruiter.Email, app.Id, error);
                else
                    _logger.LogWarning(
                        "Email failed for {Email} (Application #{Id}): {Error}",
                        app.Recruiter.Email, app.Id, error);

                // Delay between attempts (success or failure) to avoid SMTP rate limits
                await Task.Delay(delay, ct);
            }

            _logger.LogInformation("Email sender batch complete.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Email sending stopped by user request.");
            // Reset any applications still in Processing state back to Pending
            await ResetStuckProcessingRecordsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in email sender.");
            await ResetStuckProcessingRecordsAsync();
        }
        finally
        {
            _running = false;
        }
    }

    private async Task<(int Outcome, string? Error)> SendEmailAsync(Application app, CancellationToken ct)
    {
        // ── Resolve credentials: per-user settings first, global fallback ──
        string smtpHost, username, password, fromName;
        int    smtpPort;

        using var credScope = _scopeFactory.CreateScope();
        var credDb   = credScope.ServiceProvider.GetRequiredService<JobApplyBotDbContext>();
        var userSmtp = await credDb.UserSmtpSettings
            .FirstOrDefaultAsync(s => s.UserId == _currentUserId, ct);

        if (userSmtp != null)
        {
            var jwtKey = _config["Jwt:Key"] ?? "";
            try
            {
                smtpHost = userSmtp.SmtpHost;
                smtpPort = userSmtp.SmtpPort;
                username = userSmtp.FromEmail;
                fromName = userSmtp.FromName;
                password = EncryptionHelper.Decrypt(userSmtp.PasswordEncrypted, jwtKey);
            }
            catch (Exception ex)
            {
                return (0, $"Could not decrypt your saved SMTP password: {ex.Message}. Please re-enter it in Settings.");
            }
        }
        else
        {
            // Fall back to global appsettings.json credentials
            smtpHost = _config["Smtp:Host"]     ?? "smtp.gmail.com";
            username = _config["Smtp:Username"] ?? _config["SmtpSettings:Username"] ?? "";
            password = _config["Smtp:Password"] ?? _config["SmtpSettings:Password"] ?? "";
            fromName = _config["Smtp:FromName"] ?? _config["SmtpSettings:From"] ?? username;
            var portRaw = _config["Smtp:Port"]  ?? _config["SmtpSettings:Port"] ?? "587";
            smtpPort = int.TryParse(portRaw, out var p) ? p : 587;
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return (0,
                "SMTP credentials are not configured. Go to Settings → Email Account and enter your Gmail address and app password.");

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromName, username));
            message.To.Add(new MailboxAddress(
                app.Recruiter.RecruiterName ?? app.Recruiter.Email,
                app.Recruiter.Email));
            message.Subject = app.Subject;

            var builder = new BodyBuilder { TextBody = app.EmailBody };

            var webRoot        = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var resumeFullPath = FileHelper.GetFullPath(webRoot, app.Resume.FilePath);

            if (File.Exists(resumeFullPath))
                builder.Attachments.Add(resumeFullPath);
            else
                _logger.LogWarning(
                    "Resume file not found on disk for Application #{Id}: {Path}",
                    app.Id, resumeFullPath);

            message.Body = builder.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(smtpHost, smtpPort, SecureSocketOptions.StartTls, ct);
            try
            {
                await client.AuthenticateAsync(username, password, ct);
                await client.SendAsync(message, ct);
            }
            finally
            {
                try { await client.DisconnectAsync(true, ct); } catch { /* best effort */ }
            }

            return (1, null);
        }
        catch (OperationCanceledException) { throw; }
        catch (SmtpCommandException ex)    { return (0, ex.Message); }
        catch (SmtpProtocolException ex)
        {
            return (2, "Delivery status uncertain (SMTP protocol error; not retried to avoid duplicates) – " + ex.Message);
        }
        catch (TimeoutException ex)
        {
            return (2, "Delivery status uncertain (timeout; not retried to avoid duplicates) – " + ex.Message);
        }
        catch (IOException ex)
        {
            return (2, "Delivery status uncertain (connection lost; not retried to avoid duplicates) – " + ex.Message);
        }
        catch (Exception ex) { return (0, ex.Message); }
    }
}
