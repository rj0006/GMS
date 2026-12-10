using Microsoft.AspNetCore.Mvc;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;
using Gms.Services;

namespace Gms.Controllers.Api;

[Route("api/company")]
public class CompanyController(CompanyRepository company, FileStorageService files, IDbSession db, ICurrentUser me) : ApiControllerBase
{
    private const long MaxLogoBytes = 1024 * 1024;

    [HttpGet]
    [CheckPermission(Modules.GymSetup, PermissionAction.View)]
    public async Task<IActionResult> Get() => Ok(ApiResponse.Ok(await company.GetAsync(me.TenantId)));

    [HttpPut]
    [CheckPermission(Modules.GymSetup, PermissionAction.Edit)]
    public async Task<IActionResult> Update(GymProfileRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.DisplayName))
            return BadRequest(ApiResponse.Fail("Gym name is required."));
        req.DisplayName = req.DisplayName.Trim();
        await company.UpdateAsync(me.TenantId, req, me.UserId);
        await db.CommitAsync();
        return Ok(ApiResponse.Ok("Gym details saved."));
    }

    [HttpPost("logo")]
    [CheckPermission(Modules.GymSetup, PermissionAction.Edit)]
    [RequestSizeLimit(MaxLogoBytes + 64 * 1024)]
    public async Task<IActionResult> UploadLogo(IFormFile? file)
    {
        var (webPath, error) = await files.SavePublicImageAsync(me.TenantId, "logo", file, MaxLogoBytes);
        if (webPath == null)
            return BadRequest(ApiResponse.Fail(error ?? "The logo could not be saved."));

        string? oldPath;
        try
        {
            oldPath = await company.UpdateLogoAsync(me.TenantId, webPath, me.UserId);
            await db.CommitAsync();
        }
        catch
        {
            files.DeletePublic(webPath);
            throw;
        }
        files.DeletePublic(oldPath);
        return Ok(ApiResponse.Ok(new { logoPath = webPath }, "Logo updated."));
    }

    [HttpDelete("logo")]
    [CheckPermission(Modules.GymSetup, PermissionAction.Edit)]
    public async Task<IActionResult> RemoveLogo()
    {
        var oldPath = await company.UpdateLogoAsync(me.TenantId, null, me.UserId);
        await db.CommitAsync();
        files.DeletePublic(oldPath);
        return Ok(ApiResponse.Ok("Logo removed."));
    }
}
