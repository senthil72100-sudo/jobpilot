using System;
using System.Threading;
using System.Threading.Tasks;
using IdentityService.Domain;
using Microsoft.EntityFrameworkCore;

namespace IdentityService.Application;

public class AuthService : IAuthService
{
    private readonly IIdentityDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;

    public AuthService(IIdentityDbContext db, IPasswordHasher hasher, IJwtTokenGenerator jwt)
    {
        _db = db;
        _hasher = hasher;
        _jwt = jwt;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var existing = await _db.Users.AnyAsync(u => u.Email == request.Email.ToLowerInvariant().Trim(), ct);
        if (existing)
        {
            throw new InvalidOperationException("User with this email already exists.");
        }

        var hash = _hasher.HashPassword(request.Password);
        var user = User.Create(request.Email, hash, request.FirstName, request.LastName);

        _db.Users.Add(user);

        var refreshTokenStr = _jwt.GenerateRefreshToken();
        var refreshToken = RefreshToken.Create(user.Id, refreshTokenStr, TimeSpan.FromDays(7));
        _db.RefreshTokens.Add(refreshToken);

        await _db.SaveChangesAsync(ct);

        var accessToken = _jwt.GenerateAccessToken(user);

        return new AuthResponse(
            accessToken,
            refreshTokenStr,
            user.Id,
            user.Email,
            user.FirstName,
            user.LastName
        );
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var email = request.Email.ToLowerInvariant().Trim();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user == null || !_hasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        var refreshTokenStr = _jwt.GenerateRefreshToken();
        var refreshToken = RefreshToken.Create(user.Id, refreshTokenStr, TimeSpan.FromDays(7));
        _db.RefreshTokens.Add(refreshToken);

        await _db.SaveChangesAsync(ct);

        var accessToken = _jwt.GenerateAccessToken(user);

        return new AuthResponse(
            accessToken,
            refreshTokenStr,
            user.Id,
            user.Email,
            user.FirstName,
            user.LastName
        );
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var storedToken = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.Token == request.RefreshToken, ct);
        if (storedToken == null || !storedToken.IsActive)
        {
            throw new UnauthorizedAccessException("Invalid or expired refresh token.");
        }

        var user = await _db.Users.FindAsync(new object[] { storedToken.UserId }, ct);
        if (user == null)
        {
            throw new UnauthorizedAccessException("User not found.");
        }

        storedToken.Revoke();

        var newRefreshTokenStr = _jwt.GenerateRefreshToken();
        var newRefreshToken = RefreshToken.Create(user.Id, newRefreshTokenStr, TimeSpan.FromDays(7));
        _db.RefreshTokens.Add(newRefreshToken);

        await _db.SaveChangesAsync(ct);

        var newAccessToken = _jwt.GenerateAccessToken(user);

        return new AuthResponse(
            newAccessToken,
            newRefreshTokenStr,
            user.Id,
            user.Email,
            user.FirstName,
            user.LastName
        );
    }
}
