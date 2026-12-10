namespace Gms.Infrastructure;

public class AppSettings
{
    public const string Section = "App";

    public string Name { get; set; } = "Gym Management System";

    public string Initial => string.IsNullOrWhiteSpace(Name) ? "G" : Name.Trim()[..1].ToUpperInvariant();
}
