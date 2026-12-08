using System.Text;
using JobApplyBot.Data;
using JobApplyBot.Helpers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ── Database ──────────────────────────────────────────────────────────────
builder.Services.AddDbContext<JobApplyBotDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── JWT Authentication ────────────────────────────────────────────────────
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT Key is not configured. Set Jwt:Key in appsettings.json.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = builder.Configuration["Jwt:Issuer"],
            ValidAudience            = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew                = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode  = 401;
                ctx.Response.ContentType = "application/json";
                return ctx.Response.WriteAsync(
                    """{"success":false,"message":"Unauthorised. Provide a valid Bearer token."}""");
            },
            OnForbidden = ctx =>
            {
                ctx.Response.StatusCode  = 403;
                ctx.Response.ContentType = "application/json";
                return ctx.Response.WriteAsync(
                    """{"success":false,"message":"Forbidden. You do not have access to this resource."}""");
            }
        };
    });

builder.Services.AddAuthorization();

// ── CORS ──────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:3000",
                "http://localhost:5173",
                "http://localhost:5500",
                "http://127.0.0.1:5500",
                "http://localhost:8765",
                "http://127.0.0.1:8765")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// ── Background email sender ───────────────────────────────────────────────
// Registered as singleton so ApplicationController can call Start()/Stop()
builder.Services.AddSingleton<EmailSenderService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<EmailSenderService>());

// ── Controllers ───────────────────────────────────────────────────────────
builder.Services.AddControllers();

// ── Swagger / OpenAPI ─────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "JobApplyBot API",
        Version     = "v1",
        Description = """
            Personal job application automation system.

            **Authentication:** Click 'Authorize' and enter:  Bearer {your_jwt_token}

            **Workflow:**
            1. POST /api/auth/register → get token
            2. POST /api/resume/upload → upload resume
            3. POST /api/resume/{id}/analyze → extract candidate profile
            4. POST /api/recruiter or /import → add recruiters
            5. POST /api/emailtemplate → write your email message
            6. POST /api/application/prepare → create pending applications
            7. POST /api/application/start → send all pending emails
            """
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.Http,
        Scheme       = "Bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header,
        Description  = "Enter: Bearer {your_token}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id   = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ── Middleware pipeline ───────────────────────────────────────────────────
// Swagger available in all environments (password-protect in production later)
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "JobApplyBot API v1");
    c.RoutePrefix = string.Empty;   // Swagger at root https://localhost:{port}/
    c.DocumentTitle = "JobApplyBot API";
});

app.UseHttpsRedirection();

// Resume uploads are private user data; keep them accessible only to backend code.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});

// Static files for wwwroot — resume files are stored here but not publicly listed
app.UseStaticFiles(new StaticFileOptions
{
    // Disable directory browsing — files are only accessible via exact known paths
    ServeUnknownFileTypes = false
});

// CORS must be before Auth
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Ensure upload root exists at startup
var webRoot    = app.Environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
var uploadPath = Path.Combine(webRoot, "uploads");
Directory.CreateDirectory(uploadPath);

app.Run();

// Make Program class accessible to test project
public partial class Program { }
