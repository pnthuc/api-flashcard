using System.Text;
using System.Threading.RateLimiting;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Endpoints;
using AiFlashcard.Api.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=aiflashcard.dev.db";
var useSqlite = connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase)
                || connectionString.EndsWith(".db", StringComparison.OrdinalIgnoreCase);

if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDbContext<AppDbContext>(options =>
    {
        if (useSqlite)
            options.UseSqlite(connectionString);
        else
            options.UseNpgsql(connectionString);
    });
}

builder.Services.AddProblemDetails();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddSingleton<ISrsService, SrsService>();
builder.Services.AddScoped<IAiFlashcardService, GeminiFlashcardService>();
builder.Services.AddSingleton<ICardImportExportService, CardImportExportService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (origins is { Length: > 0 })
        {
            policy.WithOrigins(origins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else
        {
            policy.AllowAnyOrigin()
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

var signingKey = TokenService.GetSigningKey(builder.Configuration);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "AiFlashcardApi",
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "AiFlashcardUser",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
    };
});

builder.Services.AddAuthorization();

builder.Services.AddIdentityCore<IdentityUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
})
.AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    bool isTesting = builder.Environment.IsEnvironment("Testing");

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "local",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTesting ? 1000 : 25,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("ai", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.Identity?.Name
                          ?? httpContext.Connection.RemoteIpAddress?.ToString()
                          ?? "local",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTesting ? 1000 : 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Configuration.GetValue("Database:AutoMigrate", false) && !app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (useSqlite)
    {
        await db.Database.EnsureCreatedAsync();
    }
    else if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }
}

app.UseExceptionHandler(exceptionHandlerApp =>
{
    exceptionHandlerApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(new
        {
            title = "Server Error",
            detail = "Đã xảy ra lỗi hệ thống, vui lòng thử lại sau.",
            status = StatusCodes.Status500InternalServerError
        });
    });
});

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.WithTitle("AI Flashcard API v2");
});

app.MapGet("/health", (IAiFlashcardService ai) => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTime.UtcNow,
    aiConfigured = ai.IsConfigured,
    aiModel = ai.ActiveModel
})).WithTags("System");

app.MapAuthEndpoints();
app.MapCollectionEndpoints();
app.MapFlashcardEndpoints();
app.MapStudyEndpoints();
app.MapAiEndpoints();

app.Run();

public partial class Program;
