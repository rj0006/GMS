using Dapper;
using Gms.Models.Dto;
using Gms.Models.Entities;

namespace Gms.Data;

public class RoleRepository(IDbSession db)
{
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "r.name",
        ["userCount"] = "user_count",
        ["isActive"] = "r.is_active"
    };

    public Task<PagedResponse<RoleListItem>> ListAsync(long tenantId, PagedRequest req) =>
        db.QueryPagedAsync<RoleListItem>(
            select: """
                r.id, r.name, r.description, r.is_system, r.is_active,
                (SELECT count(*) FROM app_user u WHERE u.tenant_id = r.tenant_id AND u.role_id = r.id)::int AS user_count
                """,
            from: "role r",
            baseWhere: "r.tenant_id = @TenantId",
            searchWhere: "@Search::text IS NULL OR r.name ILIKE @Search OR r.description ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "r.name") + ", r.id",
            req, new { TenantId = tenantId });

    public async Task<IEnumerable<Role>> ListActiveAsync(long tenantId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<Role>(
            "SELECT id, name, is_system, is_active FROM role WHERE tenant_id = @TenantId AND is_active ORDER BY name",
            new { TenantId = tenantId }, db.Transaction);
    }

    public async Task<Role?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<Role>(
            """
            SELECT id, tenant_id, name, description, is_system, is_active, created_at, modified_at
            FROM role WHERE tenant_id = @TenantId AND id = @Id
            """,
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    public async Task<bool> NameExistsAsync(long tenantId, string name, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS (SELECT 1 FROM role
                           WHERE tenant_id = @TenantId AND name = @Name::citext AND id <> coalesce(@ExceptId, 0))
            """,
            new { TenantId = tenantId, Name = name.Trim(), ExceptId = exceptId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, RoleSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO role (tenant_id, name, description, is_active, created_by)
            VALUES (@TenantId, @Name, @Description, @IsActive, @ByUserId)
            RETURNING id
            """,
            new { TenantId = tenantId, Name = req.Name.Trim(), req.Description, req.IsActive, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, RoleSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE role
               SET name = @Name, description = @Description, is_active = @IsActive,
                   modified_by = @ByUserId, modified_at = now()
             WHERE tenant_id = @TenantId AND id = @Id AND NOT is_system
            """,
            new { TenantId = tenantId, Id = id, Name = req.Name.Trim(), req.Description, req.IsActive, ByUserId = byUserId },
            db.Transaction);
    }

    public async Task<int> CountUsersAsync(long tenantId, long roleId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<int>(
            "SELECT count(*) FROM app_user WHERE tenant_id = @TenantId AND role_id = @RoleId",
            new { TenantId = tenantId, RoleId = roleId }, db.Transaction);
    }

    // Hard delete; only for unused, non-system roles (checked by the caller). Permissions cascade.
    public async Task DeleteAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            "DELETE FROM role WHERE tenant_id = @TenantId AND id = @Id AND NOT is_system",
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }
}
