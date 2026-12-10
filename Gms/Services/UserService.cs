using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Models.Entities;

namespace Gms.Services;

// User management rules that touch users, roles, permissions and tokens together.
public class UserService(
    IDbSession db, UserRepository users, RoleRepository roles, PermissionRepository permissions,
    AuthRepository auth, PermissionService permissionService, ICurrentUser me)
{
    public async Task<ApiResponse<long>> AddAsync(UserSaveRequest req)
    {
        if (AuthService.ValidatePasswordStrength(req.Password) is { } pwError)
            return Fail<long>(pwError);
        if (await CheckRoleAsync(req.RoleId) is { } roleError)
            return Fail<long>(roleError);

        var id = await users.InsertAsync(me.TenantId, req, AuthService.HashPassword(req.Password!), me.UserId);
        if (id == null)
            return Fail<long>("This login is already in use. Please choose another.");

        await db.CommitAsync();
        return ApiResponse.Ok(id.Value, "User added.");
    }

    public async Task<ApiResponse<object?>> UpdateAsync(long id, UserSaveRequest req)
    {
        var existing = await users.GetAsync(me.TenantId, id);
        if (existing == null)
            return ApiResponse.Fail("User not found.");
        if (await CheckRoleAsync(req.RoleId) is { } roleError)
            return ApiResponse.Fail(roleError);

        if (id == me.UserId && (!req.IsActive || req.RoleId != existing.RoleId))
            return ApiResponse.Fail("You cannot deactivate yourself or change your own role.");

        var wasAdmin = (await roles.GetAsync(me.TenantId, existing.RoleId))?.IsSystem == true && existing.IsActive;
        var staysAdmin = (await roles.GetAsync(me.TenantId, req.RoleId))?.IsSystem == true && req.IsActive;
        if (wasAdmin && !staysAdmin && await users.CountActiveAdminsAsync(me.TenantId, id) == 0)
            return ApiResponse.Fail("At least one active Admin user is required.");

        await users.UpdateAsync(me.TenantId, id, req, me.UserId); // rotates the stamp on role/active change
        if (req.RoleId != existing.RoleId || req.IsActive != existing.IsActive)
            await auth.RevokeAllRefreshTokensAsync(me.TenantId, id);

        await db.CommitAsync();
        permissionService.InvalidateUser(me.TenantId, id);
        return ApiResponse.Ok("User saved.");
    }

    public async Task<ApiResponse<object?>> ResetPasswordAsync(long id, string newPassword)
    {
        if (AuthService.ValidatePasswordStrength(newPassword) is { } pwError)
            return ApiResponse.Fail(pwError);
        if (await users.GetAsync(me.TenantId, id) == null)
            return ApiResponse.Fail("User not found.");

        await users.SetPasswordAsync(me.TenantId, id, AuthService.HashPassword(newPassword), me.UserId);
        await auth.RevokeAllRefreshTokensAsync(me.TenantId, id);
        await db.CommitAsync();
        return ApiResponse.Ok("Password changed. The user has been signed out of all devices.");
    }

    public async Task<ApiResponse<object?>> SavePermissionsAsync(long id, List<UserPermission> overrides)
    {
        if (await users.GetAsync(me.TenantId, id) == null)
            return ApiResponse.Fail("User not found.");

        await permissions.SaveUserOverridesAsync(me.TenantId, id, overrides, me.UserId);
        await db.CommitAsync();
        permissionService.InvalidateUser(me.TenantId, id);
        return ApiResponse.Ok("Permissions saved.");
    }

    private async Task<string?> CheckRoleAsync(long roleId)
    {
        var role = await roles.GetAsync(me.TenantId, roleId);
        return role is { IsActive: true } ? null : "Please select an active role.";
    }

    private static ApiResponse<T> Fail<T>(string message) => new() { Success = false, Message = message };
}
