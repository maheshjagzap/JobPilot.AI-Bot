using System.Security.Claims;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Application;
using JobApplyBot.Helpers;
using JobApplyBot.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/application")]
[Authorize]
[Produces("application/json")]
public class ApplicationController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;
    private readonly EmailSenderService _emailSender;
    private readonly IConfiguration _config;

    public ApplicationController(JobApplyBotDbContext db, EmailSenderService emailSender, IConfiguration config)
    {
        _db          = db;
        _emailSender = emailSender;
        _config      = config;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("User identity not found."));

    /// <summary>
    /// Prepare application records for selected or all active recruiters.
    /// This does NOT send any emails. Call /start to begin sending.
    /// </summary>
    // POST /api/application/prepare
    [HttpPost("prepare")]
    [ProducesResponseType(typeof(ApiResponse<PrepareApplicationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Prepare([FromBody] PrepareApplicationRequest request)
    {
        var uid = CurrentUserId;

        // 1. Resolve resume
        Resume? resume;
        if (request.ResumeId.HasValue)
        {
            resume = await _db.Resumes.FirstOrDefaultAsync(
                r => r.Id == request.ResumeId.Value && r.UserId == uid && r.IsActive);
            if (resume == null)
                return BadRequest(ApiResponse.Fail("Selected resume not found or inactive."));
        }
        else
        {
            resume = await _db.Resumes.FirstOrDefaultAsync(
                r => r.UserId == uid && r.IsDefault && r.IsActive);
            if (resume == null)
                return BadRequest(ApiResponse.Fail(
                    "No default resume set. Upload a resume and set it as default, or specify a resumeId."));
        }

        // 2. Resolve template
        EmailTemplate? template;
        if (request.EmailTemplateId.HasValue)
        {
            template = await _db.EmailTemplates.FirstOrDefaultAsync(
                t => t.Id == request.EmailTemplateId.Value && t.UserId == uid && t.IsActive);
            if (template == null)
                return BadRequest(ApiResponse.Fail("Selected email template not found or inactive."));
        }
        else
        {
            template = await _db.EmailTemplates.FirstOrDefaultAsync(
                t => t.UserId == uid && t.IsDefault && t.IsActive);
            if (template == null)
                return BadRequest(ApiResponse.Fail(
                    "No default email template set. Create a template and set it as default, or specify an emailTemplateId."));
        }

        // 3. Candidate name from the resume's saved profile
        var profile       = await _db.CandidateProfiles.FirstOrDefaultAsync(c => c.ResumeId == resume.Id);
        var candidateName = profile?.CandidateName;

        // 4. Resolve target recruiters (must belong to this user)
        IQueryable<Recruiter> recruiterQuery = _db.Recruiters
            .Where(r => r.UserId == uid && r.IsActive);

        if (request.RecruiterIds.Count > 0)
            recruiterQuery = recruiterQuery.Where(r => request.RecruiterIds.Contains(r.Id));

        var recruiters = await recruiterQuery.ToListAsync();
        if (recruiters.Count == 0)
            return BadRequest(ApiResponse.Fail(
                "No active recruiters found. Add recruiters or check the specified IDs."));

        // 5. Find recruiters that already have an unsent/sent application
        //    Guard: if same recruiter already has Pending or Sent for ANY resume/template combo
        //    prevent re-sending to the same recruiter unless previous attempt Failed/Skipped
        var alreadySentOrPending = await _db.Applications
            .Where(a => a.Recruiter.UserId == uid
                     && (a.Status == ApplicationStatus.Pending
                         || a.Status == ApplicationStatus.Sent
                         || a.Status == ApplicationStatus.Processing))
            .Select(a => a.RecruiterId)
            .ToHashSetAsync();

        var response = new PrepareApplicationResponse();
        var newApps  = new List<Application>();

        foreach (var recruiter in recruiters)
        {
            if (alreadySentOrPending.Contains(recruiter.Id))
            {
                response.AlreadyPending++;
                continue;
            }

            var subject = EmailGeneratorHelper.GenerateSubject(recruiter.JobTitle, candidateName);
            var body    = EmailGeneratorHelper.ResolvePlaceholders(
                template.UniversalMessage,
                candidateName,
                recruiter.CompanyName,
                recruiter.JobTitle);

            newApps.Add(new Application
            {
                RecruiterId     = recruiter.Id,
                ResumeId        = resume.Id,
                EmailTemplateId = template.Id,
                Subject         = subject,
                EmailBody       = body,     // exact message, never auto-modified
                Status          = ApplicationStatus.Pending,
                CreatedAt       = DateTime.UtcNow
            });
        }

        if (newApps.Count > 0)
        {
            _db.Applications.AddRange(newApps);
            await _db.SaveChangesAsync();
        }

        // Reload with navigation properties for response
        var ids   = newApps.Select(a => a.Id).ToList();
        var saved = await _db.Applications
            .Where(a => ids.Contains(a.Id))
            .Include(a => a.Recruiter)
            .Include(a => a.Resume)
            .Include(a => a.EmailTemplate)
            .ToListAsync();

        response.TotalPrepared = newApps.Count;
        response.Applications  = saved.Select(MapToResponse).ToList();

        var msg = response.TotalPrepared == 0
            ? $"No new applications created. {response.AlreadyPending} recruiter(s) already have pending or sent applications."
            : $"{response.TotalPrepared} application(s) prepared. {response.AlreadyPending} already pending/sent (skipped).";

        return Ok(ApiResponse<PrepareApplicationResponse>.Ok(response, msg));
    }

    /// <summary>
    /// Start sending all Pending applications in the background.
    /// Only the authenticated user's pending applications are sent.
    /// </summary>
    // POST /api/application/start
    [HttpPost("start")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Start()
    {
        if (_emailSender.IsRunning)
            return BadRequest(ApiResponse.Fail("Email sending is already in progress."));

        var uid     = CurrentUserId;
        var pending = await _db.Applications.AnyAsync(
            a => a.Recruiter.UserId == uid && a.Status == ApplicationStatus.Pending);

        if (!pending)
            return BadRequest(ApiResponse.Fail(
                "No pending applications found. Use /prepare first."));

        _emailSender.Start(uid);
        return Ok(ApiResponse.Ok("Email sending started in the background."));
    }

    /// <summary>
    /// Quick Email: create applications for one or more HR email addresses using the
    /// user's default resume and default email template, then send only those applications.
    /// No recruiter name, company, or job details are required.
    /// </summary>
    // POST /api/application/quick-send
    [HttpPost("quick-send")]
    [ProducesResponseType(typeof(ApiResponse<QuickSendResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> QuickSend([FromBody] QuickSendRequest request)
    {
        var uid = CurrentUserId;

        // ── 1. Validate and normalize the addresses ───────────────────────
        if (request.EmailAddresses == null || request.EmailAddresses.Count == 0)
            return BadRequest(ApiResponse.Fail("Enter at least one HR email address."));

        var maxBatch = _config.GetValue("ApplicationSettings:MaxEmailsPerBatch", 50);

        var valid      = new List<string>();
        var invalid    = new List<string>();
        var duplicates = 0;

        foreach (var raw in request.EmailAddresses)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;

            if (!System.Net.Mail.MailAddress.TryCreate(raw.Trim(), out var addr))
            {
                invalid.Add(raw.Trim());
                continue;
            }

            var normalized = addr.Address.ToLowerInvariant();
            if (valid.Contains(normalized))
            {
                duplicates++;
                continue;
            }
            valid.Add(normalized);
        }

        if (valid.Count == 0)
            return BadRequest(ApiResponse.Fail(
                "No valid email addresses were provided. Invalid: " + string.Join(", ", invalid)));

        if (valid.Count > maxBatch)
            return BadRequest(ApiResponse.Fail(
                $"Too many recipients ({valid.Count}). The batch limit is {maxBatch}."));

        // Sending is single-flight; do not create any records if a batch is running.
        if (_emailSender.IsRunning)
            return BadRequest(ApiResponse.Fail(
                "Email sending is already in progress. Wait for it to finish, then try again."));

        // ── 2. Default resume ────────────────────────────────────────────
        var resume = await _db.Resumes.FirstOrDefaultAsync(
            r => r.UserId == uid && r.IsDefault && r.IsActive);
        if (resume == null)
            return BadRequest(ApiResponse.Fail(
                "No default resume set. Upload a resume and set it as default first."));

        // ── 3. Default email template ────────────────────────────────────
        var template = await _db.EmailTemplates.FirstOrDefaultAsync(
            t => t.UserId == uid && t.IsDefault && t.IsActive);
        if (template == null)
            return BadRequest(ApiResponse.Fail(
                "No default email template set. Create a template and set it as default first."));

        // ── 4. Candidate name (resume profile, then user account name) ────
        var profile = await _db.CandidateProfiles.FirstOrDefaultAsync(c => c.ResumeId == resume.Id);
        var user    = await _db.Users.FindAsync(uid);
        var candidateName = profile?.CandidateName ?? user?.FullName;

        // ── 5. Subject and body ───────────────────────────────────────────
        // The saved subject template is used when it can be fully resolved.
        // If it still contains {JobTitle} or {CompanyName} placeholders (Quick
        // Email knows neither), a generic subject that needs no company or
        // job information is used instead. The body is the exact saved
        // universal message with only the candidate name placeholder resolved.
        var savedSubject = template.SubjectTemplate?.Trim();
        var hasUnresolvablePlaceholders =
            savedSubject != null && (
                savedSubject.Contains("{JobTitle}", StringComparison.OrdinalIgnoreCase) ||
                savedSubject.Contains("{CompanyName}", StringComparison.OrdinalIgnoreCase));

        var subject = !string.IsNullOrWhiteSpace(savedSubject) && !hasUnresolvablePlaceholders
            ? EmailGeneratorHelper.ResolveCandidatePlaceholder(savedSubject, candidateName)
            : EmailGeneratorHelper.GenerateQuickSubject(candidateName);

        var body = EmailGeneratorHelper.ResolveCandidatePlaceholder(
            template.UniversalMessage, candidateName);

        // ── 6. Existing recruiters for these emails (reuse when present) ─
        var existingRecruiters = await _db.Recruiters
            .Where(r => r.UserId == uid && valid.Contains(r.Email.ToLower()))
            .ToListAsync();
        var recruiterByEmail = existingRecruiters
            .GroupBy(r => r.Email.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        // ── 7. Skip recipients that already have an unsent/sent application
        var busyRecruiterIds = await _db.Applications
            .Where(a => a.Recruiter.UserId == uid
                     && (a.Status == ApplicationStatus.Pending
                         || a.Status == ApplicationStatus.Sent
                         || a.Status == ApplicationStatus.Processing))
            .Select(a => a.RecruiterId)
            .ToHashSetAsync();

        var response = new QuickSendResponse
        {
            BatchId        = Guid.NewGuid().ToString("N"),
            InvalidEmails  = invalid,
            Subject        = subject,
            ResumeFileName = resume.FileName,
            TemplateName   = template.TemplateName
        };

        var newApps = new List<Application>();

        foreach (var email in valid)
        {
            if (!recruiterByEmail.TryGetValue(email, out var recruiter))
            {
                // Temporary recruiter record: only the email, everything else null.
                recruiter = new Recruiter
                {
                    UserId  = uid,
                    Email   = email,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                _db.Recruiters.Add(recruiter);
                await _db.SaveChangesAsync();
                recruiterByEmail[email] = recruiter;
            }

            if (busyRecruiterIds.Contains(recruiter.Id))
            {
                response.Skipped++;
                response.SkippedEmails.Add(email);
                continue;
            }

            newApps.Add(new Application
            {
                RecruiterId     = recruiter.Id,
                ResumeId        = resume.Id,
                EmailTemplateId = template.Id,
                Subject         = subject,
                EmailBody       = body,   // exact saved message for every recipient
                Status          = ApplicationStatus.Pending,
                BatchId         = response.BatchId,
                CreatedAt       = DateTime.UtcNow
            });
        }

        response.TotalRecipients = valid.Count;

        if (newApps.Count > 0)
        {
            _db.Applications.AddRange(newApps);
            await _db.SaveChangesAsync();
        }

        response.Created = newApps.Count;

        if (response.Created == 0)
            return BadRequest(ApiResponse.Fail(
                $"No new applications created. {response.Skipped} recipient(s) already have a pending or sent application. " +
                "Wait for those to finish, or use the Applications page to review them."));

        // ── 8. Send only the applications created by this request ────────
        var savedApps = await _db.Applications
            .Where(a => a.BatchId == response.BatchId)
            .Include(a => a.Recruiter)
            .Include(a => a.Resume)
            .Include(a => a.EmailTemplate)
            .ToListAsync();
        response.Applications = savedApps.Select(MapToResponse).ToList();

        _emailSender.Start(uid, savedApps.Select(a => a.Id).ToList());

        return Ok(ApiResponse<QuickSendResponse>.Ok(response,
            $"Quick Email batch started: {response.Created} recipient(s), {response.Skipped} skipped, {invalid.Count} invalid."));
    }

    /// <summary>Status of a Quick Email batch, scoped to the authenticated user.</summary>
    // GET /api/application/quick-send/status/{batchId}
    [HttpGet("quick-send/status/{batchId}")]
    [ProducesResponseType(typeof(ApiResponse<QuickSendStatusResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> QuickSendStatus(string batchId)
    {
        var uid = CurrentUserId;

        var apps = await _db.Applications
            .Where(a => a.Recruiter.UserId == uid && a.BatchId == batchId)
            .Include(a => a.Recruiter)
            .Include(a => a.EmailLogs)
            .OrderBy(a => a.Id)
            .ToListAsync();

        if (apps.Count == 0)
            return NotFound(ApiResponse.Fail("Quick Email batch not found."));

        var status = new QuickSendStatusResponse
        {
            BatchId = batchId,
            Total   = apps.Count
        };

        foreach (var app in apps)
        {
            switch (app.Status)
            {
                case ApplicationStatus.Pending:    status.Pending++;    break;
                case ApplicationStatus.Processing: status.Processing++; break;
                case ApplicationStatus.Sent:       status.Sent++;       break;
                default:                           status.Failed++;     break;
            }

            var lastLog = app.EmailLogs.OrderByDescending(l => l.Id).FirstOrDefault();

            status.Recipients.Add(new QuickSendRecipientStatus
            {
                ApplicationId = app.Id,
                Email         = app.Recruiter.Email,
                Status        = app.Status,
                ErrorMessage  = lastLog?.ErrorMessage,
                SentAt        = app.SentAt
            });
        }

        status.IsFinished = status.Pending + status.Processing == 0;

        return Ok(ApiResponse<QuickSendStatusResponse>.Ok(status,
            status.IsFinished
                ? $"Batch finished. {status.Sent} sent, {status.Failed} failed."
                : "Batch is still being processed."));
    }

    /// <summary>Stop the background email sender after the current email completes.</summary>
    // POST /api/application/stop
    [HttpPost("stop")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public IActionResult Stop()
    {
        _emailSender.Stop();
        return Ok(ApiResponse.Ok("Stop signal sent. The current email (if any) will finish before stopping."));
    }

    /// <summary>Get all applications. Optionally filter by status.</summary>
    // GET /api/application
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<ApplicationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] string? status = null)
    {
        var uid   = CurrentUserId;
        var query = _db.Applications
            .Include(a => a.Recruiter)
            .Include(a => a.Resume)
            .Include(a => a.EmailTemplate)
            .Where(a => a.Recruiter.UserId == uid);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var validStatuses = new[] {
                ApplicationStatus.Pending, ApplicationStatus.Processing,
                ApplicationStatus.Sent,    ApplicationStatus.Failed,
                ApplicationStatus.Skipped
            };
            if (!validStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                return BadRequest(ApiResponse.Fail(
                    $"Invalid status filter. Use: {string.Join(", ", validStatuses)}"));

            query = query.Where(a => a.Status == status);
        }

        var list = await query.OrderByDescending(a => a.CreatedAt).ToListAsync();
        return Ok(ApiListResponse<ApplicationResponse>.Ok(list.Select(MapToResponse)));
    }

    /// <summary>Get a single application by ID.</summary>
    // GET /api/application/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ApplicationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var uid = CurrentUserId;
        var app = await _db.Applications
            .Include(a => a.Recruiter)
            .Include(a => a.Resume)
            .Include(a => a.EmailTemplate)
            .FirstOrDefaultAsync(a => a.Id == id && a.Recruiter.UserId == uid);

        if (app == null)
            return NotFound(ApiResponse.Fail("Application not found."));

        return Ok(ApiResponse<ApplicationResponse>.Ok(MapToResponse(app)));
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static ApplicationResponse MapToResponse(Application a) => new()
    {
        Id              = a.Id,
        RecruiterId     = a.RecruiterId,
        RecruiterEmail  = a.Recruiter.Email,
        RecruiterName   = a.Recruiter.RecruiterName,
        CompanyName     = a.Recruiter.CompanyName,
        JobTitle       = a.Recruiter.JobTitle,
        ResumeId        = a.ResumeId,
        ResumeFileName  = a.Resume.FileName,
        EmailTemplateId = a.EmailTemplateId,
        TemplateName    = a.EmailTemplate.TemplateName,
        Subject         = a.Subject,
        EmailBody       = a.EmailBody,
        Status          = a.Status,
        SentAt          = a.SentAt,
        CreatedAt       = a.CreatedAt
    };
}
