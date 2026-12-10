using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public class LoginRequest
{
    [Required, StringLength(100)]
    public string Login { get; set; } = "";

    [Required, StringLength(200)]
    public string Password { get; set; } = "";

    // Web (cookie) login only: keep me signed in.
    public bool RememberMe { get; set; }
}

public class RefreshRequest
{
    [Required]
    public string RefreshToken { get; set; } = "";
}

public class LogoutRequest
{
    // JWT clients: the refresh token to revoke. Ignored for cookie logout.
    public string? RefreshToken { get; set; }
}

public class ChangePasswordRequest
{
    [Required, StringLength(200)]
    public string NewPassword { get; set; } = "";
}

public class TokenResponse
{
    public string AccessToken { get; init; } = "";
    public DateTime AccessTokenExpiresAt { get; init; }
    public string RefreshToken { get; init; } = "";
    public DateTime RefreshTokenExpiresAt { get; init; }
    public CurrentUserDto User { get; init; } = new();
}

public class CurrentUserDto
{
    public long UserId { get; init; }
    public long TenantId { get; init; }
    public string DisplayName { get; init; } = "";
    public string Role { get; init; } = "";
    public bool IsAdmin { get; init; }
    public string Culture { get; init; } = "";
    public string TimeZone { get; init; } = "";

    // Effective permissions: module code → allowed actions.
    public Dictionary<string, string[]> Permissions { get; init; } = [];
}

public class SignupRequest
{
    [Required, StringLength(150)] public string GymName { get; set; } = "";
    [Required, StringLength(100)] public string ContactName { get; set; } = "";

    [Required, RegularExpression("^[6-9][0-9]{9}$", ErrorMessage = "Enter a 10-digit mobile number.")]
    public string Mobile { get; set; } = "";

    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, StringLength(200)] public string Password { get; set; } = "";
}
