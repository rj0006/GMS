using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Gms.Services;

namespace Gms.Infrastructure.Auth;

// [CheckPermission(Modules.Users, PermissionAction.Edit)] on a page or API action.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class CheckPermissionAttribute(int moduleId, PermissionAction action) : Attribute, IAsyncAuthorizationFilter
{
    public int ModuleId { get; } = moduleId;
    public PermissionAction Action { get; } = action;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        var permissions = context.HttpContext.RequestServices.GetRequiredService<PermissionService>();
        if (!await permissions.HasAsync(ModuleId, Action))
            context.Result = new ForbidResult();
    }
}
