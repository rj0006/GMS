using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api.Client;

[Route("api/client/auth")]
[AllowAnonymous]
[EnableRateLimiting("clientauth")]
public class ClientAuthController(ClientAuthService auth) : ApiControllerBase
{
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();
    private string? Agent => Request.Headers.UserAgent.ToString() is { Length: > 0 } a ? a[..Math.Min(a.Length, 300)] : null;

    [HttpPost("otp/send")]
    public async Task<IActionResult> Send(ClientOtpSendRequest req) => Reply(await auth.SendOtpAsync(req.Mobile));

    [HttpPost("otp/verify")]
    public async Task<IActionResult> Verify(ClientOtpVerifyRequest req) =>
        Reply(await auth.VerifyOtpAsync(req.Mobile, req.Code, Ip, Agent));

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshRequest req) => Reply(await auth.RefreshAsync(req.RefreshToken, Ip, Agent));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest req)
    {
        await auth.LogoutAsync(req.RefreshToken);
        return Ok(ApiResponse.Ok("Signed out."));
    }
}
