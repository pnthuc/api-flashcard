using System.Security.Claims;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Services;
using AiFlashcard.Api.Validators;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AiFlashcard.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/auth")
            .WithTags("Authentication")
            .RequireRateLimiting("auth");

        group.MapPost("/register", async (
            RegisterRequest req,
            UserManager<IdentityUser> userManager,
            ITokenService tokenService,
            CancellationToken ct) =>
        {
            var email = req.Email.Trim();
            var user = new IdentityUser { UserName = email, Email = email };
            var result = await userManager.CreateAsync(user, req.Password);

            if (!result.Succeeded)
            {
                var errors = result.Errors
                    .GroupBy(e => e.Code)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.Description).ToArray());

                return Results.ValidationProblem(errors);
            }

            var authResponse = await tokenService.IssueTokensAsync(user, ct);
            return Results.Ok(authResponse);
        })
        .WithValidation<RegisterRequest>()
        .WithSummary("Register a new account and immediately receive JWT + refresh token.");

        group.MapPost("/login", async (
            LoginRequest req,
            UserManager<IdentityUser> userManager,
            ITokenService tokenService,
            CancellationToken ct) =>
        {
            var user = await userManager.FindByEmailAsync(req.Email.Trim());
            if (user is null || !await userManager.CheckPasswordAsync(user, req.Password))
            {
                return Results.Problem(
                    title: "Invalid credentials",
                    detail: "Email hoặc mật khẩu không chính xác.",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var authResponse = await tokenService.IssueTokensAsync(user, ct);
            return Results.Ok(authResponse);
        })
        .WithValidation<LoginRequest>()
        .WithSummary("Sign in with email & password to receive JWT + refresh token.");

        group.MapPost("/refresh", async (
            RefreshTokenRequest req,
            ITokenService tokenService,
            CancellationToken ct) =>
        {
            var refreshed = await tokenService.RefreshTokensAsync(req.RefreshToken, ct);
            return refreshed is null
                ? Results.Problem(
                    title: "Invalid refresh token",
                    detail: "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.",
                    statusCode: StatusCodes.Status401Unauthorized)
                : Results.Ok(refreshed);
        })
        .WithValidation<RefreshTokenRequest>()
        .WithSummary("Rotate refresh token and issue a fresh JWT access token.");

        group.MapPost("/logout", async (
            RefreshTokenRequest req,
            ITokenService tokenService,
            CancellationToken ct) =>
        {
            await tokenService.RevokeTokenAsync(req.RefreshToken, ct);
            return Results.Ok(new { message = "Logged out." });
        })
        .WithValidation<RefreshTokenRequest>()
        .WithSummary("Revoke an active refresh token.");

        group.MapGet("/me", async (
            ClaimsPrincipal principal,
            UserManager<IdentityUser> userManager,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            var user = await userManager.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();

            var totalCollections = await db.Collections.CountAsync(c => c.UserId == userId, ct);
            var totalCards = await db.Flashcards.CountAsync(f => f.Collection!.UserId == userId, ct);

            return Results.Ok(new UserProfileResponse(
                user.Id,
                user.Email ?? user.UserName ?? string.Empty,
                totalCollections,
                totalCards));
        })
        .RequireAuthorization()
        .WithSummary("Get current authenticated user profile.");
    }
}
