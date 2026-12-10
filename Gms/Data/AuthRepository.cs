using Dapper;
using Npgsql;
using Gms.Models.Entities;

namespace Gms.Data;

// Row returned by auth_find_user() and by the refresh-flow user lookup.
public class AuthUser
{
    public long UserId { get; set; }
    public long TenantId { get; set; }
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public long RoleId { get; set; }
    public string RoleName { get; set; } = "";
    public string Culture { get; set; } = "en-IN";
    public string TimeZone { get; set; } = "Asia/Kolkata";
    public Guid SecurityStamp { get; set; }
    public bool IsActive { get; set; }
    public bool TenantIsActive { get; set; }
    public DateTime? LockoutEnd { get; set; }
}

// Methods marked "pre-tenant" use a plain connection and SECURITY DEFINER functions (the tenant is not known yet).
public class AuthRepository(NpgsqlDataSource dataSource, IDbSession db)
{
    // ---- pre-tenant ----

    public async Task<AuthUser?> FindUserAsync(string login)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<AuthUser>(
            "SELECT * FROM auth_find_user(@Login)", new { Login = login.Trim() });
    }

    // Returns the lockout end when this failure locked the account.
    public async Task<DateTime?> RecordLoginResultAsync(long userId, bool success, int maxAttempts, int lockoutMinutes)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.ExecuteScalarAsync<DateTime?>(
            "SELECT auth_record_login_result(@UserId, @Success, @MaxAttempts, @LockoutMinutes)",
            new { UserId = userId, Success = success, MaxAttempts = maxAttempts, LockoutMinutes = lockoutMinutes });
    }

    public async Task<RefreshToken?> FindRefreshTokenAsync(byte[] tokenHash)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<RefreshToken>(
            "SELECT token_id AS id, tenant_id, user_id, expires_at, revoked_at FROM auth_find_refresh_token(@Hash)",
            new { Hash = tokenHash });
    }

    // Registration: creates the gym, its Admin role and the first user. Business errors come from SQL as P0001.
    public async Task SignupAsync(string gymName, string contactName, string mobile, string email, string passwordHash)
    {
        await using var cn = await dataSource.OpenConnectionAsync();
        await cn.ExecuteAsync(
            "SELECT signup_create_tenant(@GymName, @ContactName, @Mobile, @Email, @PasswordHash)",
            new { GymName = gymName, ContactName = contactName, Mobile = mobile, Email = email, PasswordHash = passwordHash });
    }

    // ---- tenant session ----

    public async Task<AuthUser?> GetUserAsync(long tenantId, long userId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<AuthUser>(
            """
            SELECT u.id AS user_id, u.tenant_id, u.display_name, u.password_hash, u.role_id,
                   r.name AS role_name, u.culture, coalesce(cp.time_zone, 'Asia/Kolkata') AS time_zone,
                   u.security_stamp, (u.is_active AND r.is_active) AS is_active,
                   t.is_active AS tenant_is_active, u.lockout_end
            FROM app_user u
            JOIN tenant t ON t.id = u.tenant_id
            JOIN role r ON r.tenant_id = u.tenant_id AND r.id = u.role_id
            LEFT JOIN company_profile cp ON cp.tenant_id = u.tenant_id
            WHERE u.tenant_id = @TenantId AND u.id = @UserId
            """,
            new { TenantId = tenantId, UserId = userId }, db.Transaction);
    }

    public async Task UpdatePasswordHashAsync(long tenantId, long userId, string hash)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            "UPDATE app_user SET password_hash = @Hash WHERE tenant_id = @TenantId AND id = @UserId",
            new { Hash = hash, TenantId = tenantId, UserId = userId }, db.Transaction);
    }

    public async Task<long> InsertRefreshTokenAsync(long tenantId, long userId, byte[] tokenHash,
        DateTime expiresAt, string? ip, string? userAgent)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO refresh_token (tenant_id, user_id, token_hash, expires_at, created_ip, user_agent, created_by)
            VALUES (@TenantId, @UserId, @Hash, @ExpiresAt, NULLIF(@Ip, '')::inet, @UserAgent, @UserId)
            RETURNING id
            """,
            new { TenantId = tenantId, UserId = userId, Hash = tokenHash, ExpiresAt = expiresAt, Ip = ip ?? "", UserAgent = userAgent },
            db.Transaction);
    }

    // Locks the token row so two concurrent refreshes cannot both rotate it.
    public async Task<RefreshToken?> LockRefreshTokenAsync(long tenantId, long tokenId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<RefreshToken>(
            """
            SELECT id, tenant_id, user_id, expires_at, revoked_at
            FROM refresh_token
            WHERE tenant_id = @TenantId AND id = @Id
            FOR UPDATE
            """,
            new { TenantId = tenantId, Id = tokenId }, db.Transaction);
    }

    public async Task RevokeRefreshTokenAsync(long tenantId, long tokenId, long? replacedById)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE refresh_token
               SET revoked_at = now(), replaced_by_id = @ReplacedById, modified_at = now()
             WHERE tenant_id = @TenantId AND id = @Id AND revoked_at IS NULL
            """,
            new { TenantId = tenantId, Id = tokenId, ReplacedById = replacedById }, db.Transaction);
    }

    public async Task RevokeAllRefreshTokensAsync(long tenantId, long userId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE refresh_token
               SET revoked_at = now(), modified_at = now()
             WHERE tenant_id = @TenantId AND user_id = @UserId AND revoked_at IS NULL
            """,
            new { TenantId = tenantId, UserId = userId }, db.Transaction);
    }
}
