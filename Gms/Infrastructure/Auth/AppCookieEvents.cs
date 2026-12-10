using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using Gms.Data;
using Gms.Models.Dto;

namespace Gms.Infrastructure.Auth;

// /api/* gets 401/403 JSON instead of a redirect to the login page; the cookie session is re-checked against the database every few minutes.
public class AppCookieEvents(AuthRepository authRepository, IDbSession db, IOptions<AuthSettings> options)
    : CookieAuthenticationEvents
{
    public const string CheckedAtKey = "gms.checked";

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var interval = TimeSpan.FromMinutes(options.Value.CookieRevalidateMinutes);
        if (context.Properties.Items.TryGetValue(CheckedAtKey, out var raw) &&
            DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var checkedAt) &&
            DateTime.UtcNow - checkedAt < interval)
            return;

        var principal = context.Principal;
        if (!long.TryParse(principal?.FindFirstValue(AppClaims.TenantId), out var tenantId) ||
            !long.TryParse(principal?.FindFirstValue(AppClaims.UserId), out var userId))
        {
            await RejectAsync(context);
            return;
        }

        db.UseTenant(tenantId, userId);
        var user = await authRepository.GetUserAsync(tenantId, userId);
        if (user == null || !user.IsActive || !user.TenantIsActive ||
            user.SecurityStamp.ToString() != principal!.FindFirstValue(AppClaims.SecurityStamp))
        {
            await RejectAsync(context);
            return;
        }

        context.Properties.Items[CheckedAtKey] = DateTime.UtcNow.ToString("O");
        context.ShouldRenew = true;
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (IsApi(context.Request))
            return WriteJson(context.Response, StatusCodes.Status401Unauthorized, "Please sign in again.");

        context.RedirectUri = WithoutDefaultReturnUrl(context.RedirectUri);
        return base.RedirectToLogin(context);
    }

    private static readonly string[] DefaultReturnUrls = ["?ReturnUrl=%2F", "?ReturnUrl=%2FDashboard"];

    public static string WithoutDefaultReturnUrl(string redirectUri)
    {
        foreach (var suffix in DefaultReturnUrls)
            if (redirectUri.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return redirectUri[..^suffix.Length];
        return redirectUri;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context) =>
        IsApi(context.Request)
            ? WriteJson(context.Response, StatusCodes.Status403Forbidden, "You do not have permission for this action.")
            : base.RedirectToAccessDenied(context);

    public static bool IsApi(HttpRequest request) =>
        request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);

    public static Task WriteJson(HttpResponse response, int status, string message)
    {
        response.StatusCode = status;
        return response.WriteAsJsonAsync(ApiResponse.Fail(message));
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
