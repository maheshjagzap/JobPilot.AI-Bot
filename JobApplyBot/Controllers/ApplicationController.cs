using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Application;
using JobApplyBot.Helpers;
using JobApplyBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/application")]
[Authorize]
[Produces("application/json")]
public class ApplicationController : ControllerBase
{
    private readonly InMemoryStore _store;
    private readonly NoDbEmailSenderService _emailSender;
    private readonly IConfiguration _config;

    public ApplicationController(InMemoryStore store, NoDbEmailSenderService emailSender, IConfiguration config)
    {
        _store       = store;
        _emailSender = emailSender;
        _config      = config;
    }

    private string CurrentUserFullName =>
        User.FindFirstValue(JwtRegisteredClaimNames.Name)
        ?? User.FindFirstValue(ClaimTypes.Name)
        ?? _config["SingleUser:FullName"]
        ?? "Applicant";

    /// <summary>
    /// Quick Email: paste HR email addresses, pick them up from your default resume + template, send.
    /// </summary>
    // POST /api/application/quick-send
    [HttpPost("quick-send")]
    [ProducesResponseType(typeof(ApiResponse<QuickSendResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public IActionResult QuickSend([FromBody] QuickSendRequest request)
    {
        if (request.EmailAddresses == null || request.EmailAddresses.Count == 0)
            return BadRequest(ApiResponse.Fail("Enter at least one HR email address."));

        if (_emailSender.IsRunning)
            return BadRequest(ApiResponse.Fail(
                "Email sending is already in progress. Wait for it to finish, then try again."));

        var maxBatch = _config.GetValue("ApplicationSettings:MaxEmailsPerBatch", 50);

        // ── 1. Validate emails ────────────────────────────────────────────
        var valid   = new List<string>();
        var invalid = new List<string>();

        foreach (var raw in request.EmailAddresses)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;

            if (!System.Net.Mail.MailAddress.TryCreate(raw.Trim(), out var addr))
            {
                invalid.Add(raw.Trim());
                continue;
            }

            var normalized = addr.Address.ToLowerInvariant();
            if (!valid.Contains(normalized))
                valid.Add(normalized);
        }

        if (valid.Count == 0)
            return BadRequest(ApiResponse.Fail(
                "No valid email addresses provided. Invalid: " + string.Join(", ", invalid)));

        if (valid.Count > maxBatch)
            return BadRequest(ApiResponse.Fail(
                $"Too many recipients ({valid.Count}). The batch limit is {maxBatch}."));

        // ── 2. Default resume ─────────────────────────────────────────────
        var resume = _store.GetDefaultResume();
        if (resume == null)
            return BadRequest(ApiResponse.Fail(
                "No default resume set. Upload a resume first."));

        // ── 3. Default template ───────────────────────────────────────────
        var template = _store.GetDefaultTemplate();
        if (template == null)
            return BadRequest(ApiResponse.Fail(
                "No default email template set. Create a template first."));

        // ── 4. Subject and body ───────────────────────────────────────────
        var candidateName = _config["SingleUser:FullName"];

        var savedSubject = template.SubjectTemplate?.Trim();
        var hasUnresolvable =
            savedSubject != null && (
                savedSubject.Contains("{JobTitle}", StringComparison.OrdinalIgnoreCase) ||
                savedSubject.Contains("{CompanyName}", StringComparison.OrdinalIgnoreCase));

        var subject = !string.IsNullOrWhiteSpace(savedSubject) && !hasUnresolvable
            ? EmailGeneratorHelper.ResolveCandidatePlaceholder(savedSubject, candidateName)
            : EmailGeneratorHelper.GenerateQuickSubject(candidateName);

        var body = EmailGeneratorHelper.ResolveCandidatePlaceholder(
            template.UniversalMessage, candidateName);

        // ── 5. Create send records and queue ──────────────────────────────
        var batchId = Guid.NewGuid().ToString("N");
        var newIds  = new List<int>();

        foreach (var email in valid)
        {
            var record = _store.AddSendRecord(batchId, email, subject, body);
            newIds.Add(record.Id);
        }

        _emailSender.Start(newIds);

        var response = new QuickSendResponse
        {
            BatchId        = batchId,
            InvalidEmails  = invalid,
            Subject        = subject,
            ResumeFileName = resume.FileName,
            TemplateName   = template.TemplateName,
            TotalRecipients = valid.Count,
            Created        = newIds.Count
        };

        return Ok(ApiResponse<QuickSendResponse>.Ok(response,
            $"Quick Email batch started: {newIds.Count} recipient(s), {invalid.Count} invalid."));
    }

    /// <summary>Status of a Quick Email batch.</summary>
    // GET /api/application/quick-send/status/{batchId}
    [HttpGet("quick-send/status/{batchId}")]
    [ProducesResponseType(typeof(ApiResponse<QuickSendStatusResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult QuickSendStatus(string batchId)
    {
        var records = _store.GetBatch(batchId);
        if (records.Count == 0)
            return NotFound(ApiResponse.Fail("Batch not found."));

        var status = new QuickSendStatusResponse
        {
            BatchId = batchId,
            Total   = records.Count
        };

        foreach (var r in records)
        {
            switch (r.Status)
            {
                case "Pending":    status.Pending++;    break;
                case "Processing": status.Processing++; break;
                case "Sent":       status.Sent++;       break;
                default:           status.Failed++;     break;
            }

            status.Recipients.Add(new QuickSendRecipientStatus
            {
                ApplicationId = r.Id,
                Email         = r.Email,
                Status        = r.Status,
                ErrorMessage  = r.Error,
                SentAt        = r.SentAt
            });
        }

        status.IsFinished = status.Pending + status.Processing == 0;

        return Ok(ApiResponse<QuickSendStatusResponse>.Ok(status,
            status.IsFinished
                ? $"Batch finished. {status.Sent} sent, {status.Failed} failed."
                : "Batch is still processing."));
    }

    /// <summary>Stop the background email sender.</summary>
    // POST /api/application/stop
    [HttpPost("stop")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public IActionResult Stop()
    {
        _emailSender.Stop();
        return Ok(ApiResponse.Ok("Stop signal sent."));
    }

    /// <summary>Get all send records (in-memory history).</summary>
    // GET /api/application
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<ApplicationResponse>), StatusCodes.Status200OK)]
    public IActionResult GetAll([FromQuery] string? status = null)
    {
        var list = _store.SendHistory.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(status))
            list = list.Where(r => string.Equals(r.Status, status, StringComparison.OrdinalIgnoreCase));

        var mapped = list.OrderByDescending(r => r.CreatedAt).Select(MapToResponse);
        return Ok(ApiListResponse<ApplicationResponse>.Ok(mapped));
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static ApplicationResponse MapToResponse(SendRecord r) => new()
    {
        Id             = r.Id,
        RecruiterEmail = r.Email,
        Subject        = r.Subject,
        Status         = r.Status,
        SentAt         = r.SentAt,
        CreatedAt      = r.CreatedAt
    };
}
