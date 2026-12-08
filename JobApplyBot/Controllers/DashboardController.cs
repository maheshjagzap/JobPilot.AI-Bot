using System.Security.Claims;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Dashboard;
using JobApplyBot.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
[Produces("application/json")]
public class DashboardController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;

    public DashboardController(JobApplyBotDbContext db) => _db = db;

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("User identity not found."));

    /// <summary>Get overall statistics for the authenticated user.</summary>
    // GET /api/dashboard/stats
    [HttpGet("stats")]
    [ProducesResponseType(typeof(ApiResponse<DashboardStatsResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats()
    {
        var uid = CurrentUserId;

        var totalResumes  = await _db.Resumes.CountAsync(r => r.UserId == uid);
        var defaultResume = await _db.Resumes
            .FirstOrDefaultAsync(r => r.UserId == uid && r.IsDefault);
        var totalRec      = await _db.Recruiters.CountAsync(r => r.UserId == uid);
        var activeRec     = await _db.Recruiters.CountAsync(r => r.UserId == uid && r.IsActive);
        var totalApps     = await _db.Applications.CountAsync(a => a.Recruiter.UserId == uid);
        var sent          = await _db.Applications.CountAsync(a => a.Recruiter.UserId == uid && a.Status == ApplicationStatus.Sent);
        var pending       = await _db.Applications.CountAsync(a => a.Recruiter.UserId == uid && a.Status == ApplicationStatus.Pending);
        var failed        = await _db.Applications.CountAsync(a => a.Recruiter.UserId == uid && a.Status == ApplicationStatus.Failed);
        var totalTemplates = await _db.EmailTemplates.CountAsync(t => t.UserId == uid);

        var stats = new DashboardStatsResponse
        {
            TotalResumes          = totalResumes,
            DefaultResumeFileName = defaultResume?.FileName,
            TotalRecruiters       = totalRec,
            ActiveRecruiters      = activeRec,
            TotalEmailsSent       = sent,
            PendingApplications   = pending,
            FailedApplications    = failed,
            TotalApplications     = totalApps,
            TotalTemplates        = totalTemplates
        };

        return Ok(ApiResponse<DashboardStatsResponse>.Ok(stats));
    }

    /// <summary>Get the most recent application activity.</summary>
    // GET /api/dashboard/recent-applications
    [HttpGet("recent-applications")]
    [ProducesResponseType(typeof(ApiListResponse<RecentApplicationItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecentApplications([FromQuery] int count = 10)
    {
        if (count < 1 || count > 100) count = 10;
        var uid = CurrentUserId;

        var list = await _db.Applications
            .Where(a => a.Recruiter.UserId == uid)
            .Include(a => a.Recruiter)
            .OrderByDescending(a => a.CreatedAt)
            .Take(count)
            .Select(a => new RecentApplicationItem
            {
                Id             = a.Id,
                RecruiterEmail = a.Recruiter.Email,
                RecruiterName  = a.Recruiter.RecruiterName,
                CompanyName    = a.Recruiter.CompanyName,
                Subject        = a.Subject,
                Status         = a.Status,
                SentAt         = a.SentAt,
                CreatedAt      = a.CreatedAt
            })
            .ToListAsync();

        return Ok(ApiListResponse<RecentApplicationItem>.Ok(list));
    }

    /// <summary>Get a summary of all uploaded resumes.</summary>
    // GET /api/dashboard/resumes
    [HttpGet("resumes")]
    [ProducesResponseType(typeof(ApiListResponse<DashboardResumeItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetResumes()
    {
        var uid  = CurrentUserId;
        var list = await _db.Resumes
            .Where(r => r.UserId == uid)
            .Include(r => r.CandidateProfile)
            .OrderByDescending(r => r.UploadedAt)
            .Select(r => new DashboardResumeItem
            {
                Id          = r.Id,
                FileName    = r.FileName,
                IsDefault   = r.IsDefault,
                IsActive    = r.IsActive,
                HasAnalysis = r.CandidateProfile != null,
                UploadedAt  = r.UploadedAt
            })
            .ToListAsync();

        return Ok(ApiListResponse<DashboardResumeItem>.Ok(list));
    }

    /// <summary>Get per-recruiter application statistics.</summary>
    // GET /api/dashboard/recruiter-stats
    [HttpGet("recruiter-stats")]
    [ProducesResponseType(typeof(ApiListResponse<RecruiterStatsItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecruiterStats()
    {
        var uid   = CurrentUserId;
        var stats = await _db.Recruiters
            .Where(r => r.UserId == uid)
            .Select(r => new RecruiterStatsItem
            {
                RecruiterId       = r.Id,
                Email             = r.Email,
                RecruiterName     = r.RecruiterName,
                CompanyName       = r.CompanyName,
                TotalApplications = r.Applications.Count,
                LastStatus        = r.Applications
                    .OrderByDescending(a => a.CreatedAt)
                    .Select(a => a.Status)
                    .FirstOrDefault(),
                LastSentAt = r.Applications
                    .Where(a => a.SentAt != null)
                    .OrderByDescending(a => a.SentAt)
                    .Select(a => a.SentAt)
                    .FirstOrDefault()
            })
            .ToListAsync();

        return Ok(ApiListResponse<RecruiterStatsItem>.Ok(stats));
    }
}
