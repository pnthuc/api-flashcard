namespace AiFlashcard.Api.Dtos;

public record RegisterRequest(string Email, string Password);

public record LoginRequest(string Email, string Password);

public record RefreshTokenRequest(string RefreshToken);

public record AuthResponse(
    string Token,
    string Email,
    string RefreshToken,
    DateTime ExpiresAt
);

public record UserProfileResponse(
    string Id,
    string Email,
    int TotalCollections,
    int TotalCards
);
