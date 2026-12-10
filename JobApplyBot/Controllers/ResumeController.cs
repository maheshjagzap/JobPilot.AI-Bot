using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Resume;
using JobApplyBot.Helpers;
using JobApplyBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/resume")]
[Authorize]
[Produces("application/json")]
public class ResumeController : ControllerBase
{
    private readonly InMemoryStore _store;
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    public ResumeController(InMemoryStore store, IConfiguration config, IWebHostEnvironment env)
    {
        _store  = store;
        _config = config;
        _env    = env;
    }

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
        var relativePath = await FileHelper.SaveResumeAsync(file, uploadRoot, 1); // userId = 1 (single user)
        var ext          = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();

        var record = _store.AddResume(Path.GetFileName(file.FileName), relativePath, ext);
        var dto    = MapToResponse(record);

        return CreatedAtAction(nameof(GetById), new { id = record.Id },
            ApiResponse<ResumeResponse>.Ok(dto, "Resume uploaded successfully."));
    }

    /// <summary>Get all resumes.</summary>
    // GET /api/resume
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<ResumeResponse>), StatusCodes.Status200OK)]
    public IActionResult GetAll()
    {
        var list = _store.Resumes.OrderByDescending(r => r.UploadedAt).Select(MapToResponse);
        return Ok(ApiListResponse<ResumeResponse>.Ok(list));
    }

    /// <summary>Get a single resume by ID.</summary>
    // GET /api/resume/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ResumeResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult GetById(int id)
    {
        var r = _store.GetResume(id);
        return r == null
            ? NotFound(ApiResponse.Fail("Resume not found."))
            : Ok(ApiResponse<ResumeResponse>.Ok(MapToResponse(r)));
    }

    /// <summary>Set a resume as the default.</summary>
    // PUT /api/resume/{id}/set-default
    [HttpPut("{id:int}/set-default")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult SetDefault(int id)
    {
        var ok = _store.SetDefaultResume(id);
        return ok
            ? Ok(ApiResponse.Ok("Default resume updated."))
            : NotFound(ApiResponse.Fail("Resume not found."));
    }

    /// <summary>Delete a resume.</summary>
    // DELETE /api/resume/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult Delete(int id)
    {
        var r = _store.GetResume(id);
        if (r == null) return NotFound(ApiResponse.Fail("Resume not found."));

        // Delete physical file
        var fullPath = FileHelper.GetFullPath(WebRoot, r.FilePath);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);

        _store.DeleteResume(id);
        return Ok(ApiResponse.Ok("Resume deleted."));
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static ResumeResponse MapToResponse(ResumeRecord r) => new()
    {
        Id         = r.Id,
        FileName   = r.FileName,
        FileType   = r.FileType,
        IsDefault  = r.IsDefault,
        UploadedAt = r.UploadedAt
    };
}
