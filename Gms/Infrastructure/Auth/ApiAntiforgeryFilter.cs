using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Gms.Models.Dto;

namespace Gms.Infrastructure.Auth;

// Global CSRF check. Any unsafe request (POST/PUT/PATCH/DELETE) that carries an auth cookie must send the antiforgery header (site.js adds it).
public class ApiAntiforgeryFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public const string AuthCookieName = "GMS.Auth";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;

        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) ||
            HttpMethods.IsOptions(request.Method) || HttpMethods.IsTrace(request.Method))
            return;

        if (request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return;

        if (!request.Cookies.ContainsKey(AuthCookieName))
            return;

        if (!await antiforgery.IsRequestValidAsync(context.HttpContext))
        {
            context.Result = new ObjectResult(ApiResponse.Fail("Your session token has expired. Please reload the page."))
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
        }
    }
}
