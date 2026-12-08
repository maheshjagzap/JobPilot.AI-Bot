using System.Security.Claims;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Recruiter;
using JobApplyBot.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/recruiter")]
[Authorize]
[Produces("application/json")]
public class RecruiterController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;

    public RecruiterController(JobApplyBotDbContext db) => _db = db;

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("User identity not found."));

    /// <summary>Add a single recruiter.</summary>
    // POST /api/recruiter
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<RecruiterResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] RecruiterRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var email = request.Email.ToLowerInvariant().Trim();
        bool dup  = await _db.Recruiters.AnyAsync(r => r.UserId == CurrentUserId && r.Email == email);
        if (dup)
            return Conflict(ApiResponse.Fail($"A recruiter with email '{email}' already exists."));

        var recruiter = MapToEntity(request, CurrentUserId);
        _db.Recruiters.Add(recruiter);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = recruiter.Id },
            ApiResponse<RecruiterResponse>.Ok(MapToResponse(recruiter), "Recruiter added."));
    }

    /// <summary>
    /// Import multiple recruiters at once.
    /// Returns a summary of added, duplicate and invalid records.
    /// </summary>
    // POST /api/recruiter/import
    [HttpPost("import")]
    [ProducesResponseType(typeof(ApiResponse<ImportRecruitersResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Import([FromBody] ImportRecruitersRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var summary = new ImportRecruitersResponse();

        var existingEmails = await _db.Recruiters
            .Where(r => r.UserId == CurrentUserId)
            .Select(r => r.Email)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase);

        var toAdd = new List<Recruiter>();

        foreach (var item in request.Recruiters)
        {
            if (string.IsNullOrWhiteSpace(item.Email) || !IsValidEmail(item.Email))
            {
                summary.Invalid++;
                summary.InvalidEmails.Add(item.Email ?? "(empty)");
                continue;
            }

            var email = item.Email.ToLowerInvariant().Trim();
            if (existingEmails.Contains(email))
            {
                summary.Duplicates++;
                summary.DuplicateEmails.Add(email);
                continue;
            }

            var recruiter = new Recruiter
            {
                UserId         = CurrentUserId,
                RecruiterName  = item.RecruiterName?.Trim(),
                Email          = email,
                CompanyName    = item.CompanyName?.Trim(),
                JobTitle       = item.JobTitle?.Trim(),
                JobDescription = item.JobDescription?.Trim(),
                IsActive       = true,
                CreatedAt      = DateTime.UtcNow
            };
            toAdd.Add(recruiter);
            existingEmails.Add(email);
            summary.Added++;
        }

        if (toAdd.Count > 0)
        {
            _db.Recruiters.AddRange(toAdd);
            await _db.SaveChangesAsync();
            // IDs are now populated after SaveChanges
            summary.AddedRecruiters = toAdd.Select(MapToResponse).ToList();
        }

        return Ok(ApiResponse<ImportRecruitersResponse>.Ok(summary,
            $"Import complete: {summary.Added} added, {summary.Duplicates} duplicate(s), {summary.Invalid} invalid."));
    }

    /// <summary>Get all recruiters for the authenticated user.</summary>
    // GET /api/recruiter
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<RecruiterResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool? activeOnly = null)
    {
        var query = _db.Recruiters.Where(r => r.UserId == CurrentUserId);
        if (activeOnly.HasValue)
            query = query.Where(r => r.IsActive == activeOnly.Value);

        var list = await query.OrderByDescending(r => r.CreatedAt).ToListAsync();
        return Ok(ApiListResponse<RecruiterResponse>.Ok(list.Select(MapToResponse)));
    }

    /// <summary>Get a single recruiter by ID.</summary>
    // GET /api/recruiter/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<RecruiterResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var r = await _db.Recruiters
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (r == null)
            return NotFound(ApiResponse.Fail("Recruiter not found."));

        return Ok(ApiResponse<RecruiterResponse>.Ok(MapToResponse(r)));
    }

    /// <summary>Update a recruiter's details.</summary>
    // PUT /api/recruiter/{id}
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<RecruiterResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] RecruiterRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var recruiter = await _db.Recruiters
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (recruiter == null)
            return NotFound(ApiResponse.Fail("Recruiter not found."));

        var newEmail = request.Email.ToLowerInvariant().Trim();
        if (!recruiter.Email.Equals(newEmail, StringComparison.OrdinalIgnoreCase))
        {
            bool dup = await _db.Recruiters.AnyAsync(
                r => r.UserId == CurrentUserId && r.Email == newEmail && r.Id != id);
            if (dup)
                return Conflict(ApiResponse.Fail($"Another recruiter with email '{newEmail}' already exists."));

            recruiter.Email = newEmail;
        }

        recruiter.RecruiterName  = request.RecruiterName?.Trim();
        recruiter.CompanyName    = request.CompanyName?.Trim();
        recruiter.JobTitle       = request.JobTitle?.Trim();
        recruiter.JobDescription = request.JobDescription?.Trim();

        await _db.SaveChangesAsync();
        return Ok(ApiResponse<RecruiterResponse>.Ok(MapToResponse(recruiter), "Recruiter updated."));
    }

    /// <summary>
    /// Delete a recruiter. If linked to application history, deactivates instead of deleting.
    /// </summary>
    // DELETE /api/recruiter/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var recruiter = await _db.Recruiters
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (recruiter == null)
            return NotFound(ApiResponse.Fail("Recruiter not found."));

        bool linked = await _db.Applications.AnyAsync(a => a.RecruiterId == id);
        if (linked)
        {
            recruiter.IsActive = false;
            await _db.SaveChangesAsync();
            return Ok(ApiResponse.Ok(
                "Recruiter has application history and was deactivated to preserve records."));
        }

        _db.Recruiters.Remove(recruiter);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("Recruiter deleted."));
    }

    // ── Helpers ───────────────────────────────────────────────────────────
    private static Recruiter MapToEntity(RecruiterRequest r, int userId) => new()
    {
        UserId         = userId,
        RecruiterName  = r.RecruiterName?.Trim(),
        Email          = r.Email.ToLowerInvariant().Trim(),
        CompanyName    = r.CompanyName?.Trim(),
        JobTitle       = r.JobTitle?.Trim(),
        JobDescription = r.JobDescription?.Trim(),
        IsActive       = true,
        CreatedAt      = DateTime.UtcNow
    };

    private static RecruiterResponse MapToResponse(Recruiter r) => new()
    {
        Id             = r.Id,
        RecruiterName  = r.RecruiterName,
        Email          = r.Email,
        CompanyName    = r.CompanyName,
        JobTitle       = r.JobTitle,
        JobDescription = r.JobDescription,
        IsActive       = r.IsActive,
        CreatedAt      = r.CreatedAt
    };

    private static bool IsValidEmail(string email)
    {
        try { _ = new System.Net.Mail.MailAddress(email); return true; }
        catch { return false; }
    }

    private string FirstError()
        => ModelState.Values
            .SelectMany(v => v.Errors)
            .FirstOrDefault()?.ErrorMessage ?? "Invalid request.";
}
