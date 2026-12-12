namespace Gms.Infrastructure.Auth;

// "Auth" section of appsettings. The JWT signing key comes from User Secrets / env vars.
public class AuthSettings
{
    public const string Section = "Auth";

    public string JwtIssuer { get; set; } = "Gms";
    public string JwtAudience { get; set; } = "Gms";
    public string JwtSigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
    public int RememberMeDays { get; set; } = 30;
    public int ClientRefreshDays { get; set; } = 90;
    public int SessionHours { get; set; } = 12;
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;

    // How often a cookie session re-checks that the user is still active and unchanged.
    public int CookieRevalidateMinutes { get; set; } = 5;
}
