using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Services;

// Role + permission grid saved together; the system Admin role is read-only.
public class RoleService(IDbSession db, RoleRepository roles, PermissionRepository permissions,
    PermissionService permissionService, ICurrentUser me)
{
    public async Task<ApiResponse<long>> SaveAsync(long? id, RoleSaveRequest req)
    {
        if (await roles.NameExistsAsync(me.TenantId, req.Name, id))
            return new() { Success = false, Message = "A role with this name already exists." };

        long roleId;
        if (id == null)
        {
            roleId = await roles.InsertAsync(me.TenantId, req, me.UserId);
        }
        else
        {
            var existing = await roles.GetAsync(me.TenantId, id.Value);
            if (existing == null)
                return new() { Success = false, Message = "Role not found." };
            if (existing.IsSystem)
                return new() { Success = false, Message = "The Admin role always has full access and cannot be changed." };
            if (!req.IsActive && await roles.CountUsersAsync(me.TenantId, id.Value) > 0)
                return new() { Success = false, Message = "This role is assigned to users. Move them to another role first." };

            roleId = id.Value;
            await roles.UpdateAsync(me.TenantId, roleId, req, me.UserId);
        }

        await permissions.SaveRolePermissionsAsync(me.TenantId, roleId, req.Permissions, me.UserId);
        await db.CommitAsync();
        permissionService.InvalidateRole(me.TenantId, roleId);
        return ApiResponse.Ok(roleId, "Role saved.");
    }

    public async Task<ApiResponse<object?>> DeleteAsync(long id)
    {
        var role = await roles.GetAsync(me.TenantId, id);
        if (role == null)
            return ApiResponse.Fail("Role not found.");
        if (role.IsSystem)
            return ApiResponse.Fail("The Admin role cannot be deleted.");

        var userCount = await roles.CountUsersAsync(me.TenantId, id);
        if (userCount > 0)
            return ApiResponse.Fail($"This role is assigned to {userCount} user(s). Move them to another role before deleting it.");

        await roles.DeleteAsync(me.TenantId, id);
        await db.CommitAsync();
        permissionService.InvalidateRole(me.TenantId, id);
        return ApiResponse.Ok("Role deleted.");
    }
}
