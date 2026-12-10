using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Models.Entities;

namespace Gms.Services;

// Credential checks, lockout, JWT + refresh-token issue and rotation.
public class AuthService(AuthRepository repo, IDbSession db, JwtTokenService jwt, IOptions<AuthSettings> options)
{
    private const string InvalidCredentials = "Invalid login or password.";
    private static readonly PasswordHasher<AppUser> Hasher = new();
    private static readonly Lazy<string> DummyHash = new(() => Hasher.HashPassword(new AppUser(), Guid.NewGuid().ToString()));

    private readonly AuthSettings _settings = options.Value;

    public static string HashPassword(string password) => Hasher.HashPassword(new AppUser(), password);

    public static PasswordVerificationResult VerifyPassword(string? hash, string password)
    {
        var result = Hasher.VerifyHashedPassword(new AppUser(), hash ?? DummyHash.Value, password);
        return hash == null ? PasswordVerificationResult.Failed : result;
    }

    public static string? ValidatePasswordStrength(string? password) =>
        password == null || password.Length < 8 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit)
            ? "Password must be at least 8 characters and contain a letter and a digit."
            : null;

    public async Task<(AuthUser? User, string? Error)> ValidateCredentialsAsync(string login, string password)
    {
        var user = await repo.FindUserAsync(login);
        if (user == null)
        {
            VerifyPassword(null, password); // same timing as a real check
            return (null, InvalidCredentials);
        }

        if (user.LockoutEnd > DateTime.UtcNow)
            return (null, LockedMessage(user.LockoutEnd.Value));

        var result = VerifyPassword(user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            var lockedUntil = await repo.RecordLoginResultAsync(user.UserId, false,
                _settings.MaxFailedAttempts, _settings.LockoutMinutes);
            return (null, lockedUntil != null ? LockedMessage(lockedUntil.Value) : InvalidCredentials);
        }

        if (!user.TenantIsActive)
            return (null, "Your gym account is inactive. Please contact support.");
        if (!user.IsActive)
            return (null, "Your user account is inactive. Please contact your administrator.");

        await repo.RecordLoginResultAsync(user.UserId, true, _settings.MaxFailedAttempts, _settings.LockoutMinutes);

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            db.UseTenant(user.TenantId, user.UserId);
            await repo.UpdatePasswordHashAsync(user.TenantId, user.UserId, HashPassword(password));
            await db.CommitAsync();
        }

        return (user, null);
    }

    public static List<Claim> BuildClaims(AuthUser user) =>
    [
        new(AppClaims.UserId, user.UserId.ToString()),
        new(AppClaims.TenantId, user.TenantId.ToString()),
        new(AppClaims.Role, user.RoleName),
        new(AppClaims.RoleId, user.RoleId.ToString()),
        new(AppClaims.DisplayName, user.DisplayName),
        new(AppClaims.Culture, user.Culture),
        new(AppClaims.TimeZone, user.TimeZone),
        new(AppClaims.SecurityStamp, user.SecurityStamp.ToString())
    ];

    public async Task<TokenResponse> IssueTokensAsync(AuthUser user, string? ip, string? userAgent)
    {
        db.UseTenant(user.TenantId, user.UserId);
        var (refreshToken, refreshExpires, _) = await CreateRefreshTokenAsync(user, ip, userAgent);
        await db.CommitAsync();
        return BuildTokenResponse(user, refreshToken, refreshExpires);
    }

    // Rotates a refresh token.
    public async Task<TokenResponse?> RefreshAsync(string refreshToken, string? ip, string? userAgent)
    {
        var found = await repo.FindRefreshTokenAsync(Hash(refreshToken));
        if (found == null)
            return null;

        db.UseTenant(found.TenantId, found.UserId);
        var token = await repo.LockRefreshTokenAsync(found.TenantId, found.Id);
        if (token == null)
            return null;

        if (token.RevokedAt != null)
        {
            // An already-used token came back: assume it was stolen and end every session of this user.
            await repo.RevokeAllRefreshTokensAsync(token.TenantId, token.UserId);
            await db.CommitAsync();
            return null;
        }

        if (token.ExpiresAt <= DateTime.UtcNow)
            return null;

        var user = await repo.GetUserAsync(token.TenantId, token.UserId);
        if (user is not { IsActive: true, TenantIsActive: true })
        {
            await repo.RevokeAllRefreshTokensAsync(token.TenantId, token.UserId);
            await db.CommitAsync();
            return null;
        }

        var (newToken, newExpires, newId) = await CreateRefreshTokenAsync(user, ip, userAgent);
        await repo.RevokeRefreshTokenAsync(token.TenantId, token.Id, newId);
        await db.CommitAsync();
        return BuildTokenResponse(user, newToken, newExpires);
    }

    // Revokes one refresh token, only if it belongs to the signed-in user.
    public async Task RevokeAsync(string refreshToken, long tenantId, long userId)
    {
        var found = await repo.FindRefreshTokenAsync(Hash(refreshToken));
        if (found == null || found.TenantId != tenantId || found.UserId != userId)
            return;
        await repo.RevokeRefreshTokenAsync(tenantId, found.Id, null);
        await db.CommitAsync();
    }

    public Task<AuthUser?> GetUserAsync(long tenantId, long userId) => repo.GetUserAsync(tenantId, userId);

    private async Task<(string Token, DateTime ExpiresAt, long Id)> CreateRefreshTokenAsync(
        AuthUser user, string? ip, string? userAgent)
    {
        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var expires = DateTime.UtcNow.AddDays(_settings.RefreshTokenDays);
        var id = await repo.InsertRefreshTokenAsync(user.TenantId, user.UserId, Hash(token), expires, ip,
            userAgent is { Length: > 500 } ? userAgent[..500] : userAgent);
        return (token, expires, id);
    }

    private TokenResponse BuildTokenResponse(AuthUser user, string refreshToken, DateTime refreshExpires)
    {
        var (access, accessExpires) = jwt.CreateAccessToken(BuildClaims(user));
        return new TokenResponse
        {
            AccessToken = access,
            AccessTokenExpiresAt = accessExpires,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = refreshExpires,
            User = new CurrentUserDto
            {
                UserId = user.UserId,
                TenantId = user.TenantId,
                DisplayName = user.DisplayName,
                Role = user.RoleName,
                Culture = user.Culture,
                TimeZone = user.TimeZone
            }
        };
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string LockedMessage(DateTime until)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
        return $"Too many failed attempts. Try again in {minutes} minute(s).";
    }
}
