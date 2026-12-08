using System.Security.Claims;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.EmailTemplate;
using JobApplyBot.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/emailtemplate")]
[Authorize]
[Produces("application/json")]
public class EmailTemplateController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;

    public EmailTemplateController(JobApplyBotDbContext db) => _db = db;

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("User identity not found."));

    /// <summary>
    /// Create a new email template.
    /// The universal message is stored exactly as written — no automatic changes are made.
    /// Supported placeholders: {CandidateName}, {CompanyName}, {JobTitle}.
    /// </summary>
    // POST /api/emailtemplate
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<EmailTemplateResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] EmailTemplateRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        bool hasAny = await _db.EmailTemplates.AnyAsync(t => t.UserId == CurrentUserId);

        // If this is first template or user explicitly requests default, clear existing default
        bool makeDefault = request.IsDefault || !hasAny;
        if (makeDefault)
            await ClearDefaultAsync();

        var template = new EmailTemplate
        {
            UserId           = CurrentUserId,
            TemplateName     = request.TemplateName.Trim(),
            SubjectTemplate  = request.SubjectTemplate?.Trim(),
            UniversalMessage = request.UniversalMessage,  // preserved exactly
            IsDefault        = makeDefault,
            IsActive         = true,
            CreatedAt        = DateTime.UtcNow,
            UpdatedAt        = DateTime.UtcNow
        };

        _db.EmailTemplates.Add(template);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = template.Id },
            ApiResponse<EmailTemplateResponse>.Ok(MapToResponse(template), "Template created."));
    }

    /// <summary>Get all email templates for the authenticated user.</summary>
    // GET /api/emailtemplate
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<EmailTemplateResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var list = await _db.EmailTemplates
            .Where(t => t.UserId == CurrentUserId)
            .OrderByDescending(t => t.UpdatedAt)
            .ToListAsync();

        return Ok(ApiListResponse<EmailTemplateResponse>.Ok(list.Select(MapToResponse)));
    }

    /// <summary>Get a single template by ID.</summary>
    // GET /api/emailtemplate/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<EmailTemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var t = await _db.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);

        if (t == null)
            return NotFound(ApiResponse.Fail("Template not found."));

        return Ok(ApiResponse<EmailTemplateResponse>.Ok(MapToResponse(t)));
    }

    /// <summary>
    /// Update a template.
    /// The universal message body is replaced exactly with what you provide — it is never modified automatically.
    /// </summary>
    // PUT /api/emailtemplate/{id}
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<EmailTemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] EmailTemplateRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var template = await _db.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);

        if (template == null)
            return NotFound(ApiResponse.Fail("Template not found."));

        template.TemplateName     = request.TemplateName.Trim();
        template.SubjectTemplate  = request.SubjectTemplate?.Trim();
        template.UniversalMessage = request.UniversalMessage;  // preserved exactly
        template.UpdatedAt        = DateTime.UtcNow;

        if (request.IsDefault && !template.IsDefault)
        {
            await ClearDefaultAsync();
            template.IsDefault = true;
        }

        await _db.SaveChangesAsync();
        return Ok(ApiResponse<EmailTemplateResponse>.Ok(MapToResponse(template), "Template updated."));
    }

    /// <summary>Set a template as the default for all future application batches.</summary>
    // PUT /api/emailtemplate/{id}/set-default
    [HttpPut("{id:int}/set-default")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetDefault(int id)
    {
        var template = await _db.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);

        if (template == null)
            return NotFound(ApiResponse.Fail("Template not found."));

        if (!template.IsActive)
            return BadRequest(ApiResponse.Fail(
                "Cannot set an inactive template as default. Activate it first."));

        await ClearDefaultAsync();
        template.IsDefault = true;
        await _db.SaveChangesAsync();

        return Ok(ApiResponse.Ok($"'{template.TemplateName}' is now the default template."));
    }

    /// <summary>
    /// Delete a template.
    /// Templates linked to application history are deactivated instead of deleted to preserve records.
    /// </summary>
    // DELETE /api/emailtemplate/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var template = await _db.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);

        if (template == null)
            return NotFound(ApiResponse.Fail("Template not found."));

        bool linked = await _db.Applications.AnyAsync(a => a.EmailTemplateId == id);
        if (linked)
        {
            template.IsActive = false;
            await _db.SaveChangesAsync();
            return Ok(ApiResponse.Ok(
                "Template has application history and was deactivated to preserve records."));
        }

        _db.EmailTemplates.Remove(template);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("Template deleted."));
    }

    // ── Private helpers ───────────────────────────────────────────────────
    private async Task ClearDefaultAsync()
    {
        await _db.EmailTemplates
            .Where(t => t.UserId == CurrentUserId && t.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsDefault, false));
    }

    private static EmailTemplateResponse MapToResponse(EmailTemplate t) => new()
    {
        Id               = t.Id,
        TemplateName     = t.TemplateName,
        SubjectTemplate  = t.SubjectTemplate,
        UniversalMessage = t.UniversalMessage,
        IsDefault        = t.IsDefault,
        IsActive         = t.IsActive,
        CreatedAt        = t.CreatedAt,
        UpdatedAt        = t.UpdatedAt
    };

    private string FirstError()
        => ModelState.Values
            .SelectMany(v => v.Errors)
            .FirstOrDefault()?.ErrorMessage ?? "Invalid request.";
}
