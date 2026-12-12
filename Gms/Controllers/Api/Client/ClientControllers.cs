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
