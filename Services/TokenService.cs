using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace AiFlashcard.Api.Services;

public interface ITokenService
{
    Task<AuthResponse> IssueTokensAsync(IdentityUser user, CancellationToken ct = default);
    Task<AuthResponse?> RefreshTokensAsync(string rawRefreshToken, CancellationToken ct = default);
    Task<bool> RevokeTokenAsync(string rawRefreshToken, CancellationToken ct = default);
}

public sealed class TokenService(
    AppDbContext db,
    UserManager<IdentityUser> userManager,
    IConfiguration config) : ITokenService
{
    public async Task<AuthResponse> IssueTokensAsync(IdentityUser user, CancellationToken ct = default)
    {
        var (accessToken, expiresAt) = CreateJwtAccessToken(user);
        var (rawRefresh, refreshEntity) = CreateRefreshTokenEntity(user.Id);

        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(ct);

        return new AuthResponse(accessToken, user.Email ?? user.UserName ?? string.Empty, rawRefresh, expiresAt);
    }

    public async Task<AuthResponse?> RefreshTokensAsync(string rawRefreshToken, CancellationToken ct = default)
    {
        var tokenHash = HashToken(rawRefreshToken);
        var existing = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (existing is null || !existing.IsActive)
        {
            return null;
        }

        var user = await userManager.FindByIdAsync(existing.UserId);
        if (user is null)
        {
            return null;
        }

        var (rawNewRefresh, newRefreshEntity) = CreateRefreshTokenEntity(user.Id);
        existing.RevokedAt = DateTime.UtcNow;
        existing.ReplacedByTokenHash = newRefreshEntity.TokenHash;

        db.RefreshTokens.Add(newRefreshEntity);
        await db.SaveChangesAsync(ct);

        var (accessToken, expiresAt) = CreateJwtAccessToken(user);
        return new AuthResponse(accessToken, user.Email ?? user.UserName ?? string.Empty, rawNewRefresh, expiresAt);
    }

    public async Task<bool> RevokeTokenAsync(string rawRefreshToken, CancellationToken ct = default)
    {
        var tokenHash = HashToken(rawRefreshToken);
        var existing = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (existing is null || !existing.IsActive)
        {
            return false;
        }

        existing.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private (string Token, DateTime ExpiresAt) CreateJwtAccessToken(IdentityUser user)
    {
        var keyString = GetSigningKey(config);
        var accessMinutes = config.GetValue("Jwt:AccessTokenMinutes", 180);
        var expiresAt = DateTime.UtcNow.AddMinutes(accessMinutes);

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Email ?? user.UserName ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"] ?? "AiFlashcardApi",
            audience: config["Jwt:Audience"] ?? "AiFlashcardUser",
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    private (string RawToken, RefreshToken Entity) CreateRefreshTokenEntity(string userId)
    {
        var refreshDays = config.GetValue("Jwt:RefreshTokenDays", 14);
        var bytes = RandomNumberGenerator.GetBytes(64);
        var rawToken = Base64UrlEncoder.Encode(bytes);
        var entity = new RefreshToken
        {
            TokenHash = HashToken(rawToken),
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshDays)
        };
        return (rawToken, entity);
    }

    public static string GetSigningKey(IConfiguration config)
    {
        var configured = config["Jwt:Key"];
        if (!string.IsNullOrWhiteSpace(configured) && Encoding.UTF8.GetByteCount(configured) >= 32)
        {
            return configured;
        }

        // Safe fallback when appsettings has a short placeholder (<32 bytes) in dev
        return "AiFlashcard_Dev_Fallback_Secret_Key_2026_ChangeInProduction!";
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
