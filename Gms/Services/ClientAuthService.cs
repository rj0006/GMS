using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models.Dto;

namespace Gms.Services;

public class ClientAuthService(
    ClientAuthRepository repo, JwtTokenService jwt, MailSender mail, IOptions<AuthSettings> options,
    IConfiguration config, ILogger<ClientAuthService> log)
{
    private readonly AuthSettings _settings = options.Value;

    private byte[] CodeHash(string mobile, string code) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(_settings.JwtSigningKey), Encoding.UTF8.GetBytes($"{mobile}:{code}"));

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    // The reply never says whether the number is known.
    public async Task<ApiResponse<object?>> SendOtpAsync(string mobile)
    {
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        switch (await repo.CreateOtpAsync(mobile, CodeHash(mobile, code)))
        {
            case "TOO_SOON":
                return ApiResponse.Fail("Please wait 30 seconds before asking for a new code.");
            case "LIMIT":
                return ApiResponse.Fail("Too many codes were requested. Please try again after 15 minutes.");
        }

        await DeliverAsync(mobile, code);
        return ApiResponse.Ok("If this number can receive a code, it has been sent.");
    }

    // Provider "Email": the code goes to an email address the gym holds for this number. "Log": written to the server log (development).
    private async Task DeliverAsync(string mobile, string code)
    {
        if (config["Otp:Provider"] == "Log")
        {
            log.LogWarning("Client sign-in code for {Mobile}: {Code}", mobile, code);
            return;
        }

        var email = await repo.ContactEmailAsync(mobile);
        if (email == null)
            return;
        await mail.SendAsync(email, "Gym app", "Your sign-in code", $"Your sign-in code is {code}. It is valid for 5 minutes. Do not share it with anyone.");
    }

    public async Task<ApiResponse<ClientTokenResponse>> VerifyOtpAsync(string mobile, string code, string? ip, string? agent)
    {
        var result = await repo.VerifyOtpAsync(mobile, CodeHash(mobile, code));
        if (result.Status != "OK" || result.ClientId == null)
            return ApiResponse.Fail<ClientTokenResponse>("The code is wrong or has expired.");

        return ApiResponse.Ok(await IssueAsync(result.ClientId.Value, result.IsNew, ip, agent));
    }

    public async Task<ApiResponse<ClientTokenResponse>> RefreshAsync(string refreshToken, string? ip, string? agent)
    {
        var newToken = NewRefreshToken();
        var expires = DateTime.UtcNow.AddDays(_settings.ClientRefreshDays);
        var clientId = await repo.RotateRefreshAsync(Hash(refreshToken), Hash(newToken), expires, ip, agent);
        if (clientId == null)
            return ApiResponse.Fail<ClientTokenResponse>("Please sign in again.");

        return ApiResponse.Ok(BuildResponse(clientId.Value, false, newToken, expires));
    }

    public Task LogoutAsync(string refreshToken) => repo.RevokeRefreshAsync(Hash(refreshToken));

    private async Task<ClientTokenResponse> IssueAsync(long clientId, bool isNew, string? ip, string? agent)
    {
        var token = NewRefreshToken();
        var expires = DateTime.UtcNow.AddDays(_settings.ClientRefreshDays);
        await repo.CreateRefreshAsync(clientId, Hash(token), expires, ip, agent);
        return BuildResponse(clientId, isNew, token, expires);
    }

    private ClientTokenResponse BuildResponse(long clientId, bool isNew, string refreshToken, DateTime refreshExpires)
    {
        var (access, accessExpires) = jwt.CreateAccessToken(
        [
            new Claim(AppClaims.ClientId, clientId.ToString()),
            new Claim(AppClaims.Actor, AppClaims.ActorClient),
            new Claim(AppClaims.DisplayName, "Client")
        ]);
        return new ClientTokenResponse
        {
            AccessToken = access, AccessTokenExpiresAt = accessExpires,
            RefreshToken = refreshToken, RefreshTokenExpiresAt = refreshExpires, IsNew = isNew
        };
    }

    private static string NewRefreshToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
