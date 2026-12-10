using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Gms.Infrastructure.Auth;

namespace Gms.Services;

public class JwtTokenService(IOptions<AuthSettings> options)
{
    private readonly AuthSettings _settings = options.Value;

    public static SymmetricSecurityKey CreateKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));

    public (string Token, DateTime ExpiresAt) CreateAccessToken(IEnumerable<Claim> claims)
    {
        var expires = DateTime.UtcNow.AddMinutes(_settings.AccessTokenMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _settings.JwtIssuer,
            Audience = _settings.JwtAudience,
            Subject = new ClaimsIdentity(claims),
            Expires = expires,
            SigningCredentials = new SigningCredentials(CreateKey(_settings.JwtSigningKey), SecurityAlgorithms.HmacSha256)
        });
        return (token, expires);
    }
}
