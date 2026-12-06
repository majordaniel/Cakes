namespace CakeShop.Application.Auth;

public sealed record StaffLoginRequest(string Email, string Password);
public sealed record RefreshTokenRequest(string RefreshToken);
public sealed record LogoutRequest(string RefreshToken);
public sealed record StaffAuthResponse(string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAt);
