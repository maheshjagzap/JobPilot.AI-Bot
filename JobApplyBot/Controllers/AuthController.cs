using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Auth;
using JobApplyBot.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace JobApplyBot.Controllers;

/// <summary>
/// No-DB auth: single user whose credentials live in appsettings.json under SingleUser.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _config;

    public AuthController(IConfiguration config) => _config = config;

    /// <summary>Authenticate and receive a JWT token.</summary>
    // POST /api/auth/login
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail(FirstError()));

        var cfgEmail    = _config["SingleUser:Email"]    ?? "";
        var cfgPassword = _config["SingleUser:Password"] ?? "";
        var fullName    = _config["SingleUser:FullName"] ?? "User";

        if (!string.Equals(request.Email.Trim(), cfgEmail, StringComparison.OrdinalIgnoreCase)
            || request.Password != cfgPassword)
            return Unauthorized(ApiResponse.Fail("Invalid email or password."));

        var token    = GenerateToken(cfgEmail, fullName);
        var response = BuildAuthResponse(cfgEmail, fullName, token);
        return Ok(ApiResponse<AuthResponse>.Ok(response, "Login successful."));
    }

    // ── Private helpers ───────────────────────────────────────────────────
    private string GenerateToken(string email, string fullName)
    {
        var key     = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds   = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var hours   = int.Parse(_config["Jwt:ExpiryHours"] ?? "720");
        var expires = DateTime.UtcNow.AddHours(hours);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(JwtRegisteredClaimNames.Sub,   "1"),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(JwtRegisteredClaimNames.Name,  fullName),
            new Claim(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer:             _config["Jwt:Issuer"],
            audience:           _config["Jwt:Audience"],
            claims:             claims,
            expires:            expires,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static AuthResponse BuildAuthResponse(string email, string fullName, string token)
    {
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        return new AuthResponse
        {
            Token     = token,
            FullName  = fullName,
            Email     = email,
            ExpiresAt = jwt.ValidTo
        };
    }

    private string FirstError()
        => ModelState.Values.SelectMany(v => v.Errors)
                            .FirstOrDefault()?.ErrorMessage ?? "Invalid request.";
}
