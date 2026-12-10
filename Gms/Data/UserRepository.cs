using Dapper;
using Gms.Models.Dto;
using Gms.Models.Entities;

namespace Gms.Data;

public class UserRepository(IDbSession db)
{
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["login"] = "u.login",
        ["displayName"] = "u.display_name",
        ["roleName"] = "r.name",
        ["isActive"] = "u.is_active",
        ["lastLoginAt"] = "u.last_login_at"
    };

    public Task<PagedResponse<UserListItem>> ListAsync(long tenantId, PagedRequest req) =>
        db.QueryPagedAsync<UserListItem>(
            select: """
                u.id, u.login, u.display_name, u.email, u.mobile, r.name AS role_name,
                u.is_active, u.last_login_at
                """,
            from: "app_user u JOIN role r ON r.tenant_id = u.tenant_id AND r.id = u.role_id",
            baseWhere: "u.tenant_id = @TenantId",
            searchWhere: """
                @Search::text IS NULL OR u.login ILIKE @Search OR u.display_name ILIKE @Search
                OR u.email ILIKE @Search OR u.mobile ILIKE @Search OR r.name ILIKE @Search
                """,
            orderBy: req.OrderBy(SortColumns, "u.display_name") + ", u.id",
            req, new { TenantId = tenantId });

    public async Task<AppUser?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<AppUser>(
            """
            SELECT id, tenant_id, login, email, mobile, display_name, role_id, culture, is_active,
                   lockout_end, last_login_at, created_at
            FROM app_user WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    // Returns the new id, or null when the login is already taken (in any tenant).
    public async Task<long?> InsertAsync(long tenantId, UserSaveRequest req, string passwordHash, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long?>(
            """
            INSERT INTO app_user (tenant_id, login, email, mobile, display_name, password_hash, role_id,
                                  is_active, created_by)
            VALUES (@TenantId, @Login, @Email, @Mobile, @DisplayName, @PasswordHash, @RoleId, @IsActive, @ByUserId)
            ON CONFLICT (login) DO NOTHING
            RETURNING id
            """,
            new
            {
                TenantId = tenantId, Login = req.Login.Trim(), req.Email, req.Mobile,
                DisplayName = req.DisplayName.Trim(), PasswordHash = passwordHash, req.RoleId, req.IsActive,
                ByUserId = byUserId
            },
            db.Transaction);
    }

    // Login is not changed here (it is the global sign-in identity).
    public async Task UpdateAsync(long tenantId, long id, UserSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE app_user
               SET email = @Email, mobile = @Mobile, display_name = @DisplayName,
                   security_stamp = CASE WHEN role_id <> @RoleId OR is_active <> @IsActive
                                         THEN gen_random_uuid() ELSE security_stamp END,
                   role_id = @RoleId, is_active = @IsActive,
                   modified_by = @ByUserId, modified_at = now()
             WHERE tenant_id = @TenantId AND id = @Id
            """,
            new
            {
                TenantId = tenantId, Id = id, req.Email, req.Mobile, DisplayName = req.DisplayName.Trim(),
                req.RoleId, req.IsActive, ByUserId = byUserId
            },
            db.Transaction);
    }

    // Ends every session of the user (cookie re-check and refresh fail).
    public async Task RotateSecurityStampAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            "UPDATE app_user SET security_stamp = gen_random_uuid() WHERE tenant_id = @TenantId AND id = @Id",
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    // Sets a new password, clears any lockout and logs the user out everywhere.
    public async Task SetPasswordAsync(long tenantId, long id, string passwordHash, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE app_user
               SET password_hash = @Hash, security_stamp = gen_random_uuid(),
                   failed_login_count = 0, lockout_end = NULL,
                   modified_by = @ByUserId, modified_at = now()
             WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id, Hash = passwordHash, ByUserId = byUserId }, db.Transaction);
    }

    // Active users on an active system (Admin) role, optionally ignoring one user.
    public async Task<int> CountActiveAdminsAsync(long tenantId, long? exceptUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<int>(
            """
            SELECT count(*)
            FROM app_user u JOIN role r ON r.tenant_id = u.tenant_id AND r.id = u.role_id
            WHERE u.tenant_id = @TenantId AND u.is_active AND r.is_system AND r.is_active
              AND u.id <> coalesce(@ExceptUserId, 0)
            """,
            new { TenantId = tenantId, ExceptUserId = exceptUserId }, db.Transaction);
    }
}
