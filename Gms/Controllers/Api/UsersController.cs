using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Models.Entities;
using Gms.Services;

namespace Gms.Controllers.Api;

[Route("api/users")]
public class UsersController(
    UserRepository users, RoleRepository roles, PermissionRepository permissions, LookupRepository lookups,
    UserService userService, ICurrentUser me) : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Users, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await users.ListAsync(me.TenantId, req)));

    // The branch access fields are kept so the shared Users screen works unchanged; a gym has one location.
    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Users, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var user = await users.GetAsync(me.TenantId, id);
        if (user == null)
            return NotFoundReply("User not found.");
        return Ok(ApiResponse.Ok(new { user, access = new { allBranches = true, branchIds = Array.Empty<long>(), defaultBranchId = (long?)null } }));
    }

    [HttpGet("role-options")]
    [CheckPermission(Modules.Users, PermissionAction.View)]
    public async Task<IActionResult> RoleOptions() =>
        Ok(ApiResponse.Ok(await roles.ListActiveAsync(me.TenantId)));

    [HttpGet("branch-options")]
    [CheckPermission(Modules.Users, PermissionAction.View)]
    public IActionResult BranchOptions() => Ok(ApiResponse.Ok(Array.Empty<object>()));

    [HttpPost]
    [CheckPermission(Modules.Users, PermissionAction.Add)]
    public async Task<IActionResult> Add(UserSaveRequest req)
    {
        req.Normalize();
        return Reply(await userService.AddAsync(req));
    }

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Users, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, UserSaveRequest req)
    {
        req.Normalize();
        return Reply(await userService.UpdateAsync(id, req));
    }

    [HttpPost("{id:long}/reset-password")]
    [CheckPermission(Modules.Users, PermissionAction.Edit)]
    public async Task<IActionResult> ResetPassword(long id, ResetPasswordRequest req) =>
        Reply(await userService.ResetPasswordAsync(id, req.NewPassword));

    // Modules, the user's role grid and the user's overrides, for the permission screen.
    [HttpGet("{id:long}/permissions")]
    [CheckPermission(Modules.Users, PermissionAction.View)]
    public async Task<IActionResult> GetPermissions(long id)
    {
        var user = await users.GetAsync(me.TenantId, id);
        if (user == null)
            return NotFoundReply("User not found.");

        var role = await roles.GetAsync(me.TenantId, user.RoleId);
        return Ok(ApiResponse.Ok(new
        {
            user.DisplayName,
            RoleName = role?.Name,
            IsAdminRole = role?.IsSystem == true,
            Modules = await lookups.ListModulesAsync(),
            RolePermissions = await permissions.GetRolePermissionsAsync(me.TenantId, user.RoleId),
            Overrides = await permissions.GetUserOverridesAsync(me.TenantId, id)
        }));
    }

    [HttpPut("{id:long}/permissions")]
    [CheckPermission(Modules.Users, PermissionAction.Edit)]
    public async Task<IActionResult> SavePermissions(long id, List<UserPermission> overrides) =>
        Reply(await userService.SavePermissionsAsync(id, overrides));
}
