using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Dashboard;
using JobApplyBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
[Produces("application/json")]
public class DashboardController : ControllerBase
{
    private readonly InMemoryStore _store;

    public DashboardController(InMemoryStore store) => _store = store;

    /// <summary>Get overall statistics from the in-memory store.</summary>
    // GET /api/dashboard/stats
    [HttpGet("stats")]
    [ProducesResponseType(typeof(ApiResponse<DashboardStatsResponse>), StatusCodes.Status200OK)]
    public IActionResult GetStats()
    {
        var history = _store.SendHistory;
        var stats = new DashboardStatsResponse
        {
            TotalResumes          = _store.Resumes.Count,
            DefaultResumeFileName = _store.GetDefaultResume()?.FileName,
            TotalRecruiters       = 0,
            ActiveRecruiters      = 0,
            TotalEmailsSent       = history.Count(r => r.Status == "Sent"),
            PendingApplications   = history.Count(r => r.Status == "Pending"),
            FailedApplications    = history.Count(r => r.Status == "Failed"),
            TotalApplications     = history.Count,
            TotalTemplates        = _store.Templates.Count
        };

        return Ok(ApiResponse<DashboardStatsResponse>.Ok(stats));
    }

    /// <summary>Get the most recent send history.</summary>
    // GET /api/dashboard/recent-applications
    [HttpGet("recent-applications")]
    [ProducesResponseType(typeof(ApiListResponse<RecentApplicationItem>), StatusCodes.Status200OK)]
    public IActionResult GetRecentApplications([FromQuery] int count = 10)
    {
        if (count < 1 || count > 100) count = 10;

        var list = _store.SendHistory
            .OrderByDescending(r => r.CreatedAt)
            .Take(count)
            .Select(r => new RecentApplicationItem
            {
                Id             = r.Id,
                RecruiterEmail = r.Email,
                RecruiterName  = null,
                CompanyName    = null,
                Subject        = r.Subject,
                Status         = r.Status,
                SentAt         = r.SentAt,
                CreatedAt      = r.CreatedAt
            });

        return Ok(ApiListResponse<RecentApplicationItem>.Ok(list));
    }
}
