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
            IsActive   = true,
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
            .Include(r => r.CandidateProfile)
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
            .Include(r => r.CandidateProfile)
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
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetDefault(int id)
    {
        var target = await _db.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (target == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        if (!target.IsActive)
            return BadRequest(ApiResponse.Fail("Cannot set an inactive resume as default. Activate it first."));

        // Clear existing default for this user
        await _db.Resumes
            .Where(r => r.UserId == CurrentUserId && r.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsDefault, false));

        target.IsDefault = true;
        await _db.SaveChangesAsync();

        return Ok(ApiResponse.Ok($"'{target.FileName}' is now the default resume."));
    }

    /// <summary>Activate a resume.</summary>
    // PUT /api/resume/{id}/activate
    [HttpPut("{id:int}/activate")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(int id)
    {
        var resume = await _db.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (resume == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        if (resume.IsActive)
            return Ok(ApiResponse.Ok("Resume is already active."));

        resume.IsActive = true;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("Resume activated."));
    }

    /// <summary>Deactivate a resume. The default resume cannot be deactivated.</summary>
    // PUT /api/resume/{id}/deactivate
    [HttpPut("{id:int}/deactivate")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Deactivate(int id)
    {
        var resume = await _db.Resumes
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (resume == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        if (resume.IsDefault)
            return BadRequest(ApiResponse.Fail(
                "Cannot deactivate the default resume. Set another resume as default first."));

        if (!resume.IsActive)
            return Ok(ApiResponse.Ok("Resume is already inactive."));

        resume.IsActive = false;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("Resume deactivated."));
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
            .Include(r => r.CandidateProfile)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (resume == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        bool linked = await _db.Applications.AnyAsync(a => a.ResumeId == id);
        if (linked)
            return Conflict(ApiResponse.Fail(
                "Cannot delete this resume because it is linked to application history. Deactivate it instead."));

        // Delete physical file first
        var fullPath = FileHelper.GetFullPath(WebRoot, resume.FilePath);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);

        // Remove candidate profile first (FK dependency)
        if (resume.CandidateProfile != null)
            _db.CandidateProfiles.Remove(resume.CandidateProfile);

        _db.Resumes.Remove(resume);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("Resume deleted."));
    }

    /// <summary>Analyse a resume and extract candidate details. Result is saved to CandidateProfiles.</summary>
    // POST /api/resume/{id}/analyze
    [HttpPost("{id:int}/analyze")]
    [ProducesResponseType(typeof(ApiResponse<ResumeAnalysisResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Analyze(int id)
    {
        var resume = await _db.Resumes
            .Include(r => r.CandidateProfile)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);

        if (resume == null)
            return NotFound(ApiResponse.Fail("Resume not found."));

        var fullPath = FileHelper.GetFullPath(WebRoot, resume.FilePath);
        if (!System.IO.File.Exists(fullPath))
            return BadRequest(ApiResponse.Fail("Resume file is missing from disk. Please re-upload."));

        ResumeAnalysisResponse analysis;
        string extractedText;

        try
        {
            analysis      = ResumeAnalysisHelper.Analyze(fullPath, resume.FileName, resume.Id);
            extractedText = ResumeAnalysisHelper.ExtractText(fullPath);
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse.Fail(
                $"Could not parse the resume file. It may be corrupted or password-protected. Detail: {ex.Message}"));
        }

        // Persist / update candidate profile
        var profile = resume.CandidateProfile;
        if (profile == null)
        {
            profile = new CandidateProfile
            {
                ResumeId  = resume.Id,
                CreatedAt = DateTime.UtcNow
            };
            _db.CandidateProfiles.Add(profile);
        }

        profile.CandidateName   = analysis.CandidateName;
        profile.Email           = analysis.Email;
        profile.Phone           = analysis.Phone;
        profile.ExperienceYears = analysis.ExperienceYears;
        profile.Skills          = string.Join(", ", analysis.Skills);
        profile.Summary         = analysis.Summary;
        profile.ExtractedText   = extractedText;
        profile.AnalysisDate    = DateTime.UtcNow;
        profile.UpdatedAt       = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(ApiResponse<ResumeAnalysisResponse>.Ok(analysis,
            "Resume analysed successfully. Note: HeuristicScore is an internal rule-based score, not a certified ATS score."));
    }

    /// <summary>Get the saved analysis for a resume.</summary>
    // GET /api/resume/{id}/analysis
    [HttpGet("{id:int}/analysis")]
    [ProducesResponseType(typeof(ApiResponse<ResumeAnalysisResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAnalysis(int id)
    {
        var profile = await _db.CandidateProfiles
            .Include(c => c.Resume)
            .FirstOrDefaultAsync(c => c.ResumeId == id && c.Resume.UserId == CurrentUserId);

        if (profile == null)
            return NotFound(ApiResponse.Fail(
                "No analysis found for this resume. POST to /api/resume/{id}/analyze first."));

        var fullPath = FileHelper.GetFullPath(WebRoot, profile.Resume.FilePath);
        if (!System.IO.File.Exists(fullPath))
            return BadRequest(ApiResponse.Fail("Resume file is missing from disk. Please re-upload."));

        var analysis = ResumeAnalysisHelper.Analyze(fullPath, profile.Resume.FileName, profile.ResumeId);
        return Ok(ApiResponse<ResumeAnalysisResponse>.Ok(analysis));
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static ResumeResponse MapToResponse(Resume r) => new()
    {
        Id          = r.Id,
        FileName    = r.FileName,
        FileType    = r.FileType,
        IsDefault   = r.IsDefault,
        IsActive    = r.IsActive,
        UploadedAt  = r.UploadedAt,
        HasAnalysis = r.CandidateProfile != null
    };
}
