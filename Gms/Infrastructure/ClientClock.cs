namespace Gms.Infrastructure;

// Clients have no gym time zone; the app is for India.
public static class ClientClock
{
    public static DateOnly Today() => TenantClock.Today("Asia/Kolkata");

    // A date sent by the app: today or earlier, and not older than a year.
    public static bool IsValidDay(DateOnly day) => day <= Today() && day >= Today().AddYears(-1);
}
