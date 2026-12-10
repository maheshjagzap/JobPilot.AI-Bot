using JobApplyBot.DTOs;
using JobApplyBot.DTOs.SmtpSettings;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MimeKit;

namespace JobApplyBot.Controllers;

/// <summary>
/// No-DB mode: SMTP settings come from appsettings.json (Smtp section).
/// GET returns current config; POST is not available — edit appsettings.json directly.
/// Test still works so you can verify the credentials before deploying.
/// </summary>
[ApiController]
[Route("api/smtp-settings")]
[Authorize]
[Produces("application/json")]
public class SmtpSettingsController : ControllerBase
{
    private readonly IConfiguration _config;

    public SmtpSettingsController(IConfiguration config) => _config = config;

    // ── GET /api/smtp-settings ────────────────────────────────────────────
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<SmtpSettingsResponse>), StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        var host  = _config["Smtp:Host"]     ?? "";
        var email = _config["Smtp:Username"] ?? "";
        var name  = _config["Smtp:FromName"] ?? email;
        var port  = int.TryParse(_config["Smtp:Port"], out var p) ? p : 587;
        var configured = !string.IsNullOrWhiteSpace(email);

        return Ok(ApiResponse<SmtpSettingsResponse>.Ok(new SmtpSettingsResponse
        {
            FromEmail    = email,
            FromName     = name,
            SmtpHost     = host,
            SmtpPort     = port,
            IsConfigured = configured,
            PasswordHint = configured ? "••••••••  (from config)" : "Not set"
        }));
    }

    // ── POST /api/smtp-settings ───────────────────────────────────────────
    // Not available in no-DB mode; direct users to edit appsettings.json
    [HttpPost]
    public IActionResult Save()
        => BadRequest(ApiResponse.Fail(
            "In no-DB mode SMTP settings are read from appsettings.json. " +
            "Update Smtp:Host, Smtp:Port, Smtp:Username, Smtp:Password, and Smtp:FromName there."));

    // ── POST /api/smtp-settings/test ─────────────────────────────────────
    [HttpPost("test")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Test()
    {
        var host     = _config["Smtp:Host"]     ?? "smtp.gmail.com";
        var username = _config["Smtp:Username"] ?? "";
        var password = _config["Smtp:Password"] ?? "";
        var fromName = _config["Smtp:FromName"] ?? username;
        var portRaw  = _config["Smtp:Port"]     ?? "587";
        var port     = int.TryParse(portRaw, out var p) ? p : 587;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return BadRequest(ApiResponse.Fail(
                "SMTP credentials are not configured. Set Smtp:Username and Smtp:Password in appsettings.json."));

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromName, username));
            message.To.Add(new MailboxAddress(fromName, username));
            message.Subject = "JobApplyBot – SMTP test email";
            message.Body    = new TextPart("plain")
            {
                Text = $"This is a test email from JobApplyBot.\n\nYour SMTP settings are working correctly.\n" +
                       $"From: {fromName} <{username}>\nHost: {host}:{port}"
            };

            using var client = new SmtpClient();
            await client.ConnectAsync(host, port, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(username, password);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            return Ok(ApiResponse.Ok($"Test email sent to {username}. Check your inbox."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse.Fail($"Test failed: {ex.Message}"));
        }
    }
}
