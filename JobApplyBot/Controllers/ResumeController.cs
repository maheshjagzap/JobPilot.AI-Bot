using System.Security.Claims;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Resume;
using JobApplyBot.Helpers;
using JobApplyBot.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/resume")]
[Authorize]
[Produces("application/json")]
public class ResumeController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    public ResumeController(JobApplyBotDbContext db, IConfiguration config, IWebHostEnvironment env)
    {
        _db     = db;
        _config = config;
        _env    = env;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("User identity not found."));

    private string WebRoot => _env.WebRootPath
        ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

    /// <summary>Upload a PDF or DOCX resume (multipart/form-data).</summary>
    // POST /api/resume/upload
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<ResumeResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        var maxBytes = _config.GetValue<long>("FileStorage:MaxFileSizeBytes", 5_242_880);
        var (valid, error) = FileHelper.ValidateFile(file, maxBytes);
        if (!valid) return BadRequest(ApiResponse.Fail(error));

        var uploadRoot   = Path.Combine(WebRoot, "uploads");
        var relativePath = await FileHelper.SaveResumeAsync(file, uploadRoot, CurrentUserId);
        var ext          = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();

        // If this is the user's first resume, auto-set it as default
        bool hasAny = await _db.Resumes.AnyAsync(r => r.UserId == CurrentUserId);

        var resume = new Resume
        {
            UserId     = CurrentUserId,
            FileName   = Path.GetFileName(file.FileName),
            FilePath   = relativePath,
            FileType   = ext,
            IsDefault  = !hasAny,
            UploadedAt = DateTime.UtcNow
        };

        _db.Resumes.Add(resume);
        await _db.SaveChangesAsync();

        var dto = MapToResponse(resume);
        return CreatedAtAction(nameof(GetById), new { id = resume.Id },
            ApiResponse<ResumeResponse>.Ok(dto, "Resume uploaded successfully."));
    }

    /// <summary>Get all resumes for the authenticated user.</summary>
    // GET /api/resume
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<ResumeResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var resumes = await _db.Resumes
            .Where(r => r.UserId == CurrentUserId)
            .OrderByDescending(r => r.UploadedAt)
            .ToListAsync();

        return Ok(ApiListResponse<ResumeResponse>.Ok(resumes.Select(MapToResponse)));
    }

    /// <summary>Get a single resume by ID.</summary>
    // GET /api/resume/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ResumeResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var resume = await _db.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (resume == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        return Ok(ApiResponse<ResumeResponse>.Ok(MapToResponse(resume)));
    }

    /// <summary>Set a resume as the default for all future applications.</summary>
    // PUT /api/resume/{id}/set-default
    [HttpPut("{id:int}/set-default")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetDefault(int id)
    {
        var target = await _db.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (target == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        // Clear existing default for this user
        await _db.Resumes
            .Where(r => r.UserId == CurrentUserId && r.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsDefault, false));

        target.IsDefault = true;
        await _db.SaveChangesAsync();

        return Ok(ApiResponse.Ok($"'{target.FileName}' is now the default resume."));
    }

    /// <summary>Delete a resume. Resumes linked to application history cannot be deleted.</summary>
    // DELETE /api/resume/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        var resume = await _db.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (resume == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        bool linked = await _db.Applications.AnyAsync(a => a.ResumeId == id);
        if (linked)
            return Conflict(ApiResponse.Fail(
                "Cannot delete this resume because it is linked to application history."));

        // Delete physical file
        var fullPath = FileHelper.GetFullPath(WebRoot, resume.FilePath);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);

        _db.Resumes.Remove(resume);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("Resume deleted."));
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static ResumeResponse MapToResponse(Resume r) => new()
    {
        Id          = r.Id,
        FileName    = r.FileName,
        FileType    = r.FileType,
        IsDefault   = r.IsDefault,
        UploadedAt  = r.UploadedAt
    };
}
