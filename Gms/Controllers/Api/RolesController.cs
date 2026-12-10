using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api;

[Route("api/roles")]
public class RolesController(RoleRepository roles, PermissionRepository permissions, RoleService roleService, ICurrentUser me)
    : ApiControllerBase
{
    [HttpGet]
    [CheckPermission(Modules.Roles, PermissionAction.View)]
    public async Task<IActionResult> List([FromQuery] PagedRequest req) =>
        Ok(ApiResponse.Ok(await roles.ListAsync(me.TenantId, req)));

    [HttpGet("{id:long}")]
    [CheckPermission(Modules.Roles, PermissionAction.View)]
    public async Task<IActionResult> Get(long id)
    {
        var role = await roles.GetAsync(me.TenantId, id);
        if (role == null)
            return NotFoundReply("Role not found.");

        return Ok(ApiResponse.Ok(new RoleDetail
        {
            Role = role,
            Permissions = await permissions.GetRolePermissionsAsync(me.TenantId, id)
        }));
    }

    [HttpPost]
    [CheckPermission(Modules.Roles, PermissionAction.Add)]
    public async Task<IActionResult> Add(RoleSaveRequest req) =>
        Reply(await roleService.SaveAsync(null, req));

    [HttpPut("{id:long}")]
    [CheckPermission(Modules.Roles, PermissionAction.Edit)]
    public async Task<IActionResult> Update(long id, RoleSaveRequest req) =>
        Reply(await roleService.SaveAsync(id, req));

    [HttpDelete("{id:long}")]
    [CheckPermission(Modules.Roles, PermissionAction.Delete)]
    public async Task<IActionResult> Delete(long id) =>
        Reply(await roleService.DeleteAsync(id));
}
