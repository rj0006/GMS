using System.Security.Claims;

namespace Gms.Infrastructure.Auth;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    long UserId { get; }
    long TenantId { get; }
    long RoleId { get; }
    string DisplayName { get; }
    string Role { get; }
    string Culture { get; }
    string TimeZone { get; }
    string? IpAddress { get; }
}

// Reads the authenticated user's claims.
public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public long UserId => ReadLong(AppClaims.UserId);
    public long TenantId => ReadLong(AppClaims.TenantId);
    public long RoleId => ReadLong(AppClaims.RoleId);
    public string DisplayName => Principal?.FindFirstValue(AppClaims.DisplayName) ?? "";
    public string Role => Principal?.FindFirstValue(AppClaims.Role) ?? "";
    public string Culture => Principal?.FindFirstValue(AppClaims.Culture) ?? "en-IN";
    public string TimeZone => Principal?.FindFirstValue(AppClaims.TimeZone) ?? "Asia/Kolkata";
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    private long ReadLong(string type)
    {
        if (!IsAuthenticated || !long.TryParse(Principal!.FindFirstValue(type), out var value))
            throw new InvalidOperationException($"No authenticated user (claim '{type}' missing).");
        return value;
    }
}
