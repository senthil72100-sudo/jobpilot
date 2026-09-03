using System;

namespace IdentityService.Application;

public record RegisterRequest(string Email, string Password, string FirstName, string LastName);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string AccessToken, string RefreshToken, Guid UserId, string Email, string FirstName, string LastName);
public record RefreshTokenRequest(string RefreshToken);
