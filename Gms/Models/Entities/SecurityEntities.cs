using System.Text.Json.Serialization;

namespace Gms.Models.Entities;

// Row models for the security tables (008_security.sql).

public class Role
{
    public long Id { get; set; }
    public long TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

public class AppUser
{
    public long Id { get; set; }
    public long TenantId { get; set; }
    public string Login { get; set; } = "";
    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public string DisplayName { get; set; } = "";
    [JsonIgnore] public string PasswordHash { get; set; } = "";
    public long RoleId { get; set; }
    public string Culture { get; set; } = "en-IN";
    public bool IsActive { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public DateTime? LastLoginAt { get; set; }
    [JsonIgnore] public Guid SecurityStamp { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RolePermission
{
    public int ModuleId { get; set; }
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
    public bool CanPrint { get; set; }
}

// Per-user override; null = inherit from the role.
public class UserPermission
{
    public int ModuleId { get; set; }
    public bool? CanView { get; set; }
    public bool? CanAdd { get; set; }
    public bool? CanEdit { get; set; }
    public bool? CanDelete { get; set; }
    public bool? CanExport { get; set; }
    public bool? CanPrint { get; set; }
}

public class RefreshToken
{
    public long Id { get; set; }
    public long TenantId { get; set; }
    public long UserId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
