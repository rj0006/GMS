namespace Gms.Infrastructure.Auth;

// Claim names issued by both the cookie and the JWT scheme.
public static class AppClaims
{
    public const string UserId = "UserId";
    public const string TenantId = "TenantId";
    public const string Role = "Role";
    public const string RoleId = "RoleId";
    public const string DisplayName = "DisplayName";
    public const string Culture = "Culture";
    public const string TimeZone = "TimeZone";
    public const string SecurityStamp = "SecurityStamp";
    public const string ClientId = "ClientId";
    public const string Actor = "Actor";
    public const string ActorClient = "client";
    public const string ClientPolicy = "Client";
}

// Module ids; must match the rows seeded in 004_lookups.sql.
public static class Modules
{
    public const int Dashboard = 1;
    public const int GymSetup = 2;
    public const int Users = 3;
    public const int Roles = 4;
    public const int Members = 10;
    public const int Plans = 11;
    public const int Payments = 12;
    public const int Attendance = 13;
    public const int Staff = 20;
    public const int StaffAttendance = 21;
    public const int Equipment = 22;
    public const int Leads = 23;
    public const int WorkoutPlans = 24;
    public const int DietPlans = 25;
}

public enum PermissionAction
{
    View,
    Add,
    Edit,
    Delete,
    Export,
    Print
}
