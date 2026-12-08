using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using JobApplyBot.Data;
using JobApplyBot.DTOs;
using JobApplyBot.DTOs.Auth;
using JobApplyBot.Helpers;
using JobApplyBot.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace JobApplyBot.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly JobApplyBotDbContext _db;
    private readonly IConfiguration _config;

    public AuthController(JobApplyBotDbContext db, IConfiguration config)
    {
        _db    = db;
        _config = config;
    }

    /// <summary>Register a new user account.</summary>
    // POST /api/auth/register
    [HttpPost("register")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(FirstError()));

        var normalised = request.Email.ToLowerInvariant().Trim();
        bool exists = await _db.Users.AnyAsync(u => u.Email == normalised);
        if (exists)
            return Conflict(ApiResponse.Fail("An account with this email already exists."));

        var user = new User
        {
            FullName     = request.FullName.Trim(),
            Email        = normalised,
            PasswordHash = PasswordHelper.Hash(request.Password),
            CreatedAt    = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var token    = GenerateToken(user);
        var response = BuildAuthResponse(user, token);
        return CreatedAtAction(nameof(Register), ApiResponse<AuthResponse>.Ok(response, "Account created successfully."));
    }

    /// <summary>Authenticate and receive a JWT token.</summary>
    // POST /api/auth/login
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(FirstError()));

        var normalised = request.Email.ToLowerInvariant().Trim();
        var user       = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalised);

        if (user == null || !PasswordHelper.Verify(request.Password, user.PasswordHash))
            return Unauthorized(ApiResponse.Fail("Invalid email or password."));

        var token = GenerateToken(user);
        return Ok(ApiResponse<AuthResponse>.Ok(BuildAuthResponse(user, token), "Login successful."));
    }

    // ── Private helpers ───────────────────────────────────────────────────
    private string GenerateToken(User user)
    {
        var key     = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds   = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var hours   = int.Parse(_config["Jwt:ExpiryHours"] ?? "24");
        var expires = DateTime.UtcNow.AddHours(hours);

        // Use ClaimTypes.NameIdentifier so all controllers can read it uniformly
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Sub,   user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Name,  user.FullName),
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

    private static AuthResponse BuildAuthResponse(User user, string token)
    {
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        return new AuthResponse
        {
            Token     = token,
            FullName  = user.FullName,
            Email     = user.Email,
            ExpiresAt = jwt.ValidTo
        };
    }

    private string FirstError()
        => ModelState.Values
            .SelectMany(v => v.Errors)
            .FirstOrDefault()?.ErrorMessage ?? "Invalid request.";
}
