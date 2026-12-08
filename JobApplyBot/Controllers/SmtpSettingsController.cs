using System.Security.Claims;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.SmtpSettings;
using JobApplyBot.Helpers;
using JobApplyBot.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/smtp-settings")]
[Authorize]
[Produces("application/json")]
public class SmtpSettingsController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;
    private readonly IConfiguration      _config;

    public SmtpSettingsController(JobApplyBotDbContext db, IConfiguration config)
    {
        _db     = db;
        _config = config;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException());

    private string AppSecret =>
        _config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key not configured.");

    // ── GET /api/smtp-settings ────────────────────────────────────────────
    /// <summary>Get the current user's saved SMTP settings (password is never returned).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<SmtpSettingsResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get()
    {
        var uid      = CurrentUserId;
        var settings = await _db.UserSmtpSettings.FirstOrDefaultAsync(s => s.UserId == uid);

        if (settings == null)
            return Ok(ApiResponse<SmtpSettingsResponse>.Ok(
                new SmtpSettingsResponse { IsConfigured = false, PasswordHint = "Not set" },
                "No SMTP settings saved yet."));

        return Ok(ApiResponse<SmtpSettingsResponse>.Ok(MapToResponse(settings)));
    }

    // ── POST /api/smtp-settings ───────────────────────────────────────────
    /// <summary>Save or update SMTP credentials. Password is AES-encrypted before storage.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<SmtpSettingsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Save([FromBody] SmtpSettingsRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var uid      = CurrentUserId;
        var settings = await _db.UserSmtpSettings.FirstOrDefaultAsync(s => s.UserId == uid);

        var encrypted = EncryptionHelper.Encrypt(request.AppPassword, AppSecret);

        if (settings == null)
        {
            settings = new UserSmtpSettings
            {
                UserId            = uid,
                FromEmail         = request.FromEmail.Trim().ToLowerInvariant(),
                FromName          = request.FromName.Trim(),
                SmtpHost          = request.SmtpHost.Trim(),
                SmtpPort          = request.SmtpPort,
                PasswordEncrypted = encrypted,
                CreatedAt         = DateTime.UtcNow,
                UpdatedAt         = DateTime.UtcNow
            };
            _db.UserSmtpSettings.Add(settings);
        }
        else
        {
            settings.FromEmail         = request.FromEmail.Trim().ToLowerInvariant();
            settings.FromName          = request.FromName.Trim();
            settings.SmtpHost          = request.SmtpHost.Trim();
            settings.SmtpPort          = request.SmtpPort;
            settings.PasswordEncrypted = encrypted;
            settings.UpdatedAt         = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return Ok(ApiResponse<SmtpSettingsResponse>.Ok(MapToResponse(settings),
            "SMTP settings saved. Use the Test button to verify they work."));
    }

    // ── DELETE /api/smtp-settings ─────────────────────────────────────────
    /// <summary>Remove saved SMTP credentials for the current user.</summary>
    [HttpDelete]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete()
    {
        var uid      = CurrentUserId;
        var settings = await _db.UserSmtpSettings.FirstOrDefaultAsync(s => s.UserId == uid);
        if (settings == null)
            return Ok(ApiResponse.Ok("No SMTP settings to remove."));

        _db.UserSmtpSettings.Remove(settings);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse.Ok("SMTP settings removed."));
    }

    // ── POST /api/smtp-settings/test ─────────────────────────────────────
    /// <summary>
    /// Send a test email to the user's own address to verify the credentials work.
    /// Uses the saved SMTP settings without exposing the password.
    /// </summary>
    [HttpPost("test")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Test()
    {
        var uid      = CurrentUserId;
        var settings = await _db.UserSmtpSettings.FirstOrDefaultAsync(s => s.UserId == uid);
        if (settings == null)
            return BadRequest(ApiResponse.Fail("No SMTP settings saved. Add your email and app password first."));

        string plainPassword;
        try
        {
            plainPassword = EncryptionHelper.Decrypt(settings.PasswordEncrypted, AppSecret);
        }
        catch
        {
            return BadRequest(ApiResponse.Fail(
                "Could not decrypt your saved password. Please re-enter your app password."));
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.FromEmail));
            message.To.Add(new MailboxAddress(settings.FromName, settings.FromEmail));
            message.Subject = "JobApplyBot – SMTP test email";
            message.Body    = new TextPart("plain")
            {
                Text = $"This is a test email from JobApplyBot.\n\n" +
                       $"Your SMTP settings are working correctly.\n" +
                       $"From: {settings.FromName} <{settings.FromEmail}>\n" +
                       $"Host: {settings.SmtpHost}:{settings.SmtpPort}\n\n" +
                       $"You can now send job applications from your own email address."
            };

            using var client = new SmtpClient();
            await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort,
                SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(settings.FromEmail, plainPassword);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            return Ok(ApiResponse.Ok(
                $"Test email sent to {settings.FromEmail}. Check your inbox to confirm it arrived."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse.Fail(
                $"Test failed: {ex.Message} — Check your app password and that 2-Step Verification is on."));
        }
    }

    // ── Mapping ───────────────────────────────────────────────────────────
    private static SmtpSettingsResponse MapToResponse(UserSmtpSettings s) => new()
    {
        Id           = s.Id,
        FromEmail    = s.FromEmail,
        FromName     = s.FromName,
        SmtpHost     = s.SmtpHost,
        SmtpPort     = s.SmtpPort,
        IsConfigured = true,
        PasswordHint = "••••••••  (saved)",
        UpdatedAt    = s.UpdatedAt
    };

    private string FirstError()
        => ModelState.Values.SelectMany(v => v.Errors)
                            .FirstOrDefault()?.ErrorMessage ?? "Invalid request.";
}
