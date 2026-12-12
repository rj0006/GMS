using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Controllers.Api.Client;

[Authorize(Policy = AppClaims.ClientPolicy)]
public abstract class ClientApiControllerBase : ApiControllerBase;

[Route("api/client/me")]
public class ClientMeController(ClientRepository clients, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var me = await clients.GetAsync();
        return me == null ? NotFoundReply("Account not found.") : Ok(ApiResponse.Ok(me));
    }

    [HttpPut]
    public async Task<IActionResult> Update(ClientProfileRequest req)
    {
        await clients.UpdateAsync(req);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(await clients.GetAsync(), "Profile saved."));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete()
    {
        await clients.DeleteAsync();
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Your account and personal data have been deleted."));
    }
}

[Route("api/client/gyms")]
public class ClientGymsController(ClientGymRepository gyms, IClientDbSession db) : ClientApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(ApiResponse.Ok(await gyms.ListAsync()));

    [HttpPost("check-in")]
    public async Task<IActionResult> CheckIn(ClientCodeRequest req)
    {
        var result = await gyms.CheckInAsync(req.Code);
        if (result.Status != "OK")
            return BadRequest(ApiResponse.Fail(result.Message ?? "Check-in failed."));
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new { gymName = result.GymName }, result.Message));
    }

    [HttpPost("enquire")]
    public async Task<IActionResult> Enquire(ClientCodeRequest req)
    {
        var result = await gyms.EnquireAsync(req.Code);
        switch (result.Status)
        {
            case "INVALID":
                return BadRequest(ApiResponse.Fail("This QR code is not valid."));
            case "MEMBER":
                return BadRequest(ApiResponse.Fail($"You are already a member of {result.GymName}."));
            case "OPEN":
                return Ok(ApiResponse.Ok(new { gymName = result.GymName }, $"{result.GymName} already has your request. They will contact you."));
        }
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(new { gymName = result.GymName }, $"Your request was sent to {result.GymName}. They will contact you."));
    }

    [HttpPut("{tenantId:long}/consent")]
    public async Task<IActionResult> Consent(long tenantId, ClientConsentRequest req)
    {
        if (!await gyms.SetConsentAsync(tenantId, req.ShareData))
            return NotFoundReply("Gym not found.");
        await db.CommitAsync();
        return Ok(ApiResponse.Ok(req.ShareData ? "This gym can now see your progress." : "This gym can no longer see your progress."));
    }
}
