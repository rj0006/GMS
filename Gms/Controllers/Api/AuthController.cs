using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api;

[Route("api/auth")]
public class AuthController(AuthService auth, PermissionService permissions, ICurrentUser me, IOptions<AuthSettings> options)
    : ApiControllerBase
{
    // Mobile / API login: returns a JWT access token and a refresh token.
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var (user, error) = await auth.ValidateCredentialsAsync(req.Login, req.Password);
        if (user == null)
            return Unauthorized(ApiResponse.Fail(error!));

        return Ok(ApiResponse.Ok(await auth.IssueTokensAsync(user, ClientIp, UserAgent)));
    }

    // Browser login: signs in with the auth cookie.
    [HttpPost("web-login")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> WebLogin(LoginRequest req, [FromQuery] string? returnUrl)
    {
        var (user, error) = await auth.ValidateCredentialsAsync(req.Login, req.Password);
        if (user == null)
            return Unauthorized(ApiResponse.Fail(error!));

        await SignInCookieAsync(user, req.RememberMe);
        return Ok(ApiResponse.Ok(new { redirectUrl = RedirectTarget(returnUrl) }));
    }

    // Registers a new gym with its first admin user, then signs in.
    [HttpPost("signup")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("signup")]
    public async Task<IActionResult> Signup(SignupRequest req, [FromServices] AuthRepository authRepo)
    {
        if (AuthService.ValidatePasswordStrength(req.Password) is { } weak)
            return BadRequest(ApiResponse.Fail(weak));

        var email = req.Email.Trim().ToLowerInvariant();
        await authRepo.SignupAsync(req.GymName.Trim(), req.ContactName.Trim(), req.Mobile, email, AuthService.HashPassword(req.Password));

        var (user, error) = await auth.ValidateCredentialsAsync(email, req.Password);
        if (user == null)
            return BadRequest(ApiResponse.Fail(error ?? "Your account is ready. Please sign in."));
        await SignInCookieAsync(user, false);
        return Ok(ApiResponse.Ok(new { redirectUrl = Url.Content("~/Dashboard") }, "Your account is ready."));
    }

    // The signed-in user changes their own password; other devices are signed out, this browser stays signed in.
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req, [FromServices] UserRepository users,
        [FromServices] AuthRepository authRepo, [FromServices] IDbSession db)
    {
        if (AuthService.ValidatePasswordStrength(req.NewPassword) is { } weak)
            return BadRequest(ApiResponse.Fail(weak));

        await users.SetPasswordAsync(me.TenantId, me.UserId, AuthService.HashPassword(req.NewPassword), me.UserId);
        await authRepo.RevokeAllRefreshTokensAsync(me.TenantId, me.UserId);
        await db.CommitAsync();

        if (!IsBearer && await auth.GetUserAsync(me.TenantId, me.UserId) is { } fresh)
        {
            var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                CookiePrincipal(AuthService.BuildClaims(fresh)), current.Properties ?? new AuthenticationProperties());
        }
        return Ok(ApiResponse.Ok("Password changed. Other devices are signed out."));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Refresh(RefreshRequest req)
    {
        var tokens = await auth.RefreshAsync(req.RefreshToken, ClientIp, UserAgent);
        return tokens == null
            ? Unauthorized(ApiResponse.Fail("Your session has expired. Please sign in again."))
            : Ok(ApiResponse.Ok(tokens));
    }

    // Cookie: signs out. JWT: revokes the given refresh token.
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutRequest? req)
    {
        if (!string.IsNullOrEmpty(req?.RefreshToken))
            await auth.RevokeAsync(req.RefreshToken, me.TenantId, me.UserId);

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok(ApiResponse.Ok("Signed out."));
    }

    // Current user and effective permissions (used by the mobile app and page scripts).
    [HttpGet("me")]
    public async Task<IActionResult> Me() => Ok(ApiResponse.Ok(new CurrentUserDto
    {
        UserId = me.UserId,
        TenantId = me.TenantId,
        DisplayName = me.DisplayName,
        Role = me.Role,
        IsAdmin = await permissions.IsAdminAsync(),
        Culture = me.Culture,
        TimeZone = me.TimeZone,
        Permissions = await permissions.GetEffectiveAsync()
    }));

    private async Task SignInCookieAsync(AuthUser user, bool rememberMe)
    {
        var props = new AuthenticationProperties { IsPersistent = rememberMe, AllowRefresh = true };
        props.Items[AppCookieEvents.CheckedAtKey] = DateTime.UtcNow.ToString("O");
        props.ExpiresUtc = rememberMe
            ? DateTimeOffset.UtcNow.AddDays(options.Value.RememberMeDays)
            : DateTimeOffset.UtcNow.AddHours(options.Value.SessionHours);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            CookiePrincipal(AuthService.BuildClaims(user)), props);
    }

    private string RedirectTarget(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/Dashboard");

    private static ClaimsPrincipal CookiePrincipal(IEnumerable<Claim> claims) =>
        new(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, AppClaims.DisplayName, AppClaims.Role));

    private bool IsBearer => Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();
    private string? UserAgent => Request.Headers.UserAgent.ToString();
}
