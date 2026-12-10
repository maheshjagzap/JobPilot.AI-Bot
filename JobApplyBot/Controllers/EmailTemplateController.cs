using JobApplyBot.DTOs;
using JobApplyBot.DTOs.EmailTemplate;
using JobApplyBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/emailtemplate")]
[Authorize]
[Produces("application/json")]
public class EmailTemplateController : ControllerBase
{
    private readonly InMemoryStore _store;

    public EmailTemplateController(InMemoryStore store) => _store = store;

    /// <summary>Create a new email template.</summary>
    // POST /api/emailtemplate
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<EmailTemplateResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public IActionResult Create([FromBody] EmailTemplateRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var record = _store.AddTemplate(
            request.TemplateName.Trim(),
            request.SubjectTemplate?.Trim(),
            request.UniversalMessage,
            request.IsDefault);

        return CreatedAtAction(nameof(GetById), new { id = record.Id },
            ApiResponse<EmailTemplateResponse>.Ok(MapToResponse(record), "Template created."));
    }

    /// <summary>Get all email templates.</summary>
    // GET /api/emailtemplate
    [HttpGet]
    [ProducesResponseType(typeof(ApiListResponse<EmailTemplateResponse>), StatusCodes.Status200OK)]
    public IActionResult GetAll()
    {
        var list = _store.Templates.OrderByDescending(t => t.UpdatedAt).Select(MapToResponse);
        return Ok(ApiListResponse<EmailTemplateResponse>.Ok(list));
    }

    /// <summary>Get a single template by ID.</summary>
    // GET /api/emailtemplate/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<EmailTemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult GetById(int id)
    {
        var t = _store.GetTemplate(id);
        return t == null
            ? NotFound(ApiResponse.Fail("Template not found."))
            : Ok(ApiResponse<EmailTemplateResponse>.Ok(MapToResponse(t)));
    }

    /// <summary>Update a template.</summary>
    // PUT /api/emailtemplate/{id}
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<EmailTemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult Update(int id, [FromBody] EmailTemplateRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var ok = _store.UpdateTemplate(
            id,
            request.TemplateName.Trim(),
            request.SubjectTemplate?.Trim(),
            request.UniversalMessage,
            request.IsDefault);

        if (!ok) return NotFound(ApiResponse.Fail("Template not found."));

        var t = _store.GetTemplate(id)!;
        return Ok(ApiResponse<EmailTemplateResponse>.Ok(MapToResponse(t), "Template updated."));
    }

    /// <summary>Set a template as default.</summary>
    // PUT /api/emailtemplate/{id}/set-default
    [HttpPut("{id:int}/set-default")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult SetDefault(int id)
    {
        var t = _store.GetTemplate(id);
        if (t == null) return NotFound(ApiResponse.Fail("Template not found."));
        if (!t.IsActive)
            return BadRequest(ApiResponse.Fail("Cannot set an inactive template as default."));

        _store.SetDefaultTemplate(id);
        return Ok(ApiResponse.Ok($"'{t.TemplateName}' is now the default template."));
    }

    /// <summary>Delete a template.</summary>
    // DELETE /api/emailtemplate/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public IActionResult Delete(int id)
    {
        var t = _store.GetTemplate(id);
        if (t == null) return NotFound(ApiResponse.Fail("Template not found."));
        _store.DeleteTemplate(id);
        return Ok(ApiResponse.Ok("Template deleted."));
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static EmailTemplateResponse MapToResponse(EmailTemplateRecord t) => new()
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
        => ModelState.Values.SelectMany(v => v.Errors)
                            .FirstOrDefault()?.ErrorMessage ?? "Invalid request.";
}
