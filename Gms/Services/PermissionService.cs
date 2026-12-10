using Microsoft.Extensions.Caching.Memory;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Entities;

namespace Gms.Services;

// Effective permissions = role grid, overlaid by the user's overrides.
public class PermissionService(IMemoryCache cache, PermissionRepository repo, LookupRepository lookups, ICurrentUser user)
{
    private static readonly TimeSpan Expiry = TimeSpan.FromMinutes(5);

    private sealed record RoleEntry(bool IsSystem, bool IsActive, Dictionary<int, RolePermission> Grid);

    public async Task<bool> HasAsync(int moduleId, PermissionAction action)
    {
        if (!user.IsAuthenticated)
            return false;

        var role = await GetRoleAsync(user.TenantId, user.RoleId);
        if (!role.IsActive)
            return false;
        if (role.IsSystem)
            return true;

        var overrides = await GetOverridesAsync(user.TenantId, user.UserId);
        if (overrides.TryGetValue(moduleId, out var o) && Pick(o, action) is bool overridden)
            return overridden;

        return role.Grid.TryGetValue(moduleId, out var p) && Pick(p, action);
    }

    public async Task<bool> HasAnyAsync(IEnumerable<int> moduleIds, PermissionAction action)
    {
        foreach (var id in moduleIds)
            if (await HasAsync(id, action))
                return true;
        return false;
    }

    public async Task<bool> IsAdminAsync()
    {
        if (!user.IsAuthenticated)
            return false;
        var role = await GetRoleAsync(user.TenantId, user.RoleId);
        return role.IsSystem && role.IsActive;
    }

    // Module code → allowed action names, for the current user (used by /api/auth/me).
    public async Task<Dictionary<string, string[]>> GetEffectiveAsync()
    {
        var modules = await cache.GetOrCreateAsync("modules", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            return (await lookups.ListModulesAsync()).ToList();
        }) ?? [];

        var result = new Dictionary<string, string[]>();
        foreach (var module in modules)
        {
            var allowed = new List<string>();
            foreach (var action in Enum.GetValues<PermissionAction>())
                if (await HasAsync(module.Id, action))
                    allowed.Add(action.ToString());
            if (allowed.Count > 0)
                result[module.Code] = [.. allowed];
        }
        return result;
    }

    public void InvalidateRole(long tenantId, long roleId) => cache.Remove(RoleKey(tenantId, roleId));

    public void InvalidateUser(long tenantId, long userId) => cache.Remove(UserKey(tenantId, userId));

    private async Task<RoleEntry> GetRoleAsync(long tenantId, long roleId) =>
        (await cache.GetOrCreateAsync(RoleKey(tenantId, roleId), async e =>
        {
            e.AbsoluteExpirationRelativeToNow = Expiry;
            var role = await repo.GetRoleFlagsAsync(tenantId, roleId);
            if (role == null)
                return new RoleEntry(false, false, []);
            var grid = (await repo.GetRolePermissionsAsync(tenantId, roleId)).ToDictionary(p => p.ModuleId);
            return new RoleEntry(role.IsSystem, role.IsActive, grid);
        }))!;

    private async Task<Dictionary<int, UserPermission>> GetOverridesAsync(long tenantId, long userId) =>
        (await cache.GetOrCreateAsync(UserKey(tenantId, userId), async e =>
        {
            e.AbsoluteExpirationRelativeToNow = Expiry;
            return (await repo.GetUserOverridesAsync(tenantId, userId)).ToDictionary(p => p.ModuleId);
        }))!;

    private static string RoleKey(long tenantId, long roleId) => $"perm:role:{tenantId}:{roleId}";
    private static string UserKey(long tenantId, long userId) => $"perm:user:{tenantId}:{userId}";

    private static bool Pick(RolePermission p, PermissionAction a) => a switch
    {
        PermissionAction.View => p.CanView,
        PermissionAction.Add => p.CanAdd,
        PermissionAction.Edit => p.CanEdit,
        PermissionAction.Delete => p.CanDelete,
        PermissionAction.Export => p.CanExport,
        PermissionAction.Print => p.CanPrint,
        _ => false
    };

    private static bool? Pick(UserPermission p, PermissionAction a) => a switch
    {
        PermissionAction.View => p.CanView,
        PermissionAction.Add => p.CanAdd,
        PermissionAction.Edit => p.CanEdit,
        PermissionAction.Delete => p.CanDelete,
        PermissionAction.Export => p.CanExport,
        PermissionAction.Print => p.CanPrint,
        _ => null
    };
}
