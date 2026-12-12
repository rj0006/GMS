using System.Security.Claims;

namespace Gms.Infrastructure.Auth;

public interface ICurrentClient
{
    long ClientId { get; }
    string? IpAddress { get; }
}

public class CurrentClient(IHttpContextAccessor accessor) : ICurrentClient
{
    public long ClientId
    {
        get
        {
            var principal = accessor.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true || !principal.HasClaim(AppClaims.Actor, AppClaims.ActorClient)
                || !long.TryParse(principal.FindFirstValue(AppClaims.ClientId), out var id))
                throw new InvalidOperationException("No signed-in client.");
            return id;
        }
    }

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
