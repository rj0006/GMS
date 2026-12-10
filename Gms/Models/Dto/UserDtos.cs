using System.ComponentModel.DataAnnotations;
using Gms.Models.Entities;

namespace Gms.Models.Dto;

public class UserListItem
{
    public long Id { get; init; }
    public string Login { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string? Email { get; init; }
    public string? Mobile { get; init; }
    public string RoleName { get; init; } = "";
    public bool IsActive { get; init; }
    public DateTime? LastLoginAt { get; init; }
}

public class UserSaveRequest
{
    [Required, StringLength(100, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9._@\-]+$", ErrorMessage = "Login may contain letters, digits and . _ @ - only.")]
    public string Login { get; set; } = "";

    [Required, StringLength(100)]
    public string DisplayName { get; set; } = "";

    [EmailAddress, StringLength(200)]
    public string? Email { get; set; }

    [RegularExpression("^[0-9+ ]{10,15}$", ErrorMessage = "Mobile number is not valid.")]
    public string? Mobile { get; set; }

    [Range(1, long.MaxValue, ErrorMessage = "Select a role.")]
    public long RoleId { get; set; }

    public bool IsActive { get; set; } = true;

    // Required when adding a user; ignored on edit (use reset-password).
    [StringLength(200)]
    public string? Password { get; set; }

    public void Normalize()
    {
        Login = Login.Trim();
        DisplayName = DisplayName.Trim();
        Email = Clean(Email);
        Mobile = Clean(Mobile);
    }

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public class ResetPasswordRequest
{
    [Required, StringLength(200)]
    public string NewPassword { get; set; } = "";
}

public class RoleSaveRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public List<RolePermission> Permissions { get; set; } = [];
}

public class RoleListItem
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public bool IsSystem { get; init; }
    public bool IsActive { get; init; }
    public int UserCount { get; init; }
}

public class RoleDetail
{
    public Role Role { get; init; } = new();
    public IEnumerable<RolePermission> Permissions { get; init; } = [];
}
