using Dapper;
using Gms.Models.Entities;

namespace Gms.Data;

public class PermissionRepository(IDbSession db)
{
    public async Task<Role?> GetRoleFlagsAsync(long tenantId, long roleId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<Role>(
            "SELECT id, is_system, is_active FROM role WHERE tenant_id = @TenantId AND id = @RoleId",
            new { TenantId = tenantId, RoleId = roleId }, db.Transaction);
    }

    public async Task<IEnumerable<RolePermission>> GetRolePermissionsAsync(long tenantId, long roleId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<RolePermission>(
            """
            SELECT module_id, can_view, can_add, can_edit, can_delete, can_export, can_print
            FROM role_permission
            WHERE tenant_id = @TenantId AND role_id = @RoleId
            """,
            new { TenantId = tenantId, RoleId = roleId }, db.Transaction);
    }

    public async Task<IEnumerable<UserPermission>> GetUserOverridesAsync(long tenantId, long userId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<UserPermission>(
            """
            SELECT module_id, can_view, can_add, can_edit, can_delete, can_export, can_print
            FROM user_permission
            WHERE tenant_id = @TenantId AND user_id = @UserId
            """,
            new { TenantId = tenantId, UserId = userId }, db.Transaction);
    }

    // Replaces the role's permission grid (upsert; modules absent from the list get no rights).
    public async Task SaveRolePermissionsAsync(long tenantId, long roleId, IEnumerable<RolePermission> permissions, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        var list = permissions.ToList();

        await cn.ExecuteAsync(
            """
            DELETE FROM role_permission
            WHERE tenant_id = @TenantId AND role_id = @RoleId AND NOT (module_id = ANY(@ModuleIds))
            """,
            new { TenantId = tenantId, RoleId = roleId, ModuleIds = list.Select(p => p.ModuleId).ToArray() },
            db.Transaction);

        await cn.ExecuteAsync(
            """
            INSERT INTO role_permission (tenant_id, role_id, module_id, can_view, can_add, can_edit,
                                         can_delete, can_export, can_print, created_by)
            SELECT @TenantId, @RoleId, m.id, @CanView, @CanAdd, @CanEdit, @CanDelete, @CanExport, @CanPrint, @ByUserId
            FROM module m WHERE m.id = @ModuleId
            ON CONFLICT (role_id, module_id) DO UPDATE
               SET can_view = EXCLUDED.can_view, can_add = EXCLUDED.can_add, can_edit = EXCLUDED.can_edit,
                   can_delete = EXCLUDED.can_delete, can_export = EXCLUDED.can_export,
                   can_print = EXCLUDED.can_print, modified_by = @ByUserId, modified_at = now()
            """,
            list.Select(p => new
            {
                TenantId = tenantId, RoleId = roleId, p.ModuleId, p.CanView, p.CanAdd, p.CanEdit,
                p.CanDelete, p.CanExport, p.CanPrint, ByUserId = byUserId
            }),
            db.Transaction);
    }

    // Replaces the user's overrides. Rows where every flag is null (inherit) are removed.
    public async Task SaveUserOverridesAsync(long tenantId, long userId, IEnumerable<UserPermission> overrides, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        var list = overrides
            .Where(o => o.CanView != null || o.CanAdd != null || o.CanEdit != null ||
                        o.CanDelete != null || o.CanExport != null || o.CanPrint != null)
            .ToList();

        await cn.ExecuteAsync(
            """
            DELETE FROM user_permission
            WHERE tenant_id = @TenantId AND user_id = @UserId AND NOT (module_id = ANY(@ModuleIds))
            """,
            new { TenantId = tenantId, UserId = userId, ModuleIds = list.Select(p => p.ModuleId).ToArray() },
            db.Transaction);

        await cn.ExecuteAsync(
            """
            INSERT INTO user_permission (tenant_id, user_id, module_id, can_view, can_add, can_edit,
                                         can_delete, can_export, can_print, created_by)
            SELECT @TenantId, @UserId, m.id, @CanView, @CanAdd, @CanEdit, @CanDelete, @CanExport, @CanPrint, @ByUserId
            FROM module m WHERE m.id = @ModuleId
            ON CONFLICT (user_id, module_id) DO UPDATE
               SET can_view = EXCLUDED.can_view, can_add = EXCLUDED.can_add, can_edit = EXCLUDED.can_edit,
                   can_delete = EXCLUDED.can_delete, can_export = EXCLUDED.can_export,
                   can_print = EXCLUDED.can_print, modified_by = @ByUserId, modified_at = now()
            """,
            list.Select(p => new
            {
                TenantId = tenantId, UserId = userId, p.ModuleId, p.CanView, p.CanAdd, p.CanEdit,
                p.CanDelete, p.CanExport, p.CanPrint, ByUserId = byUserId
            }),
            db.Transaction);
    }
}
