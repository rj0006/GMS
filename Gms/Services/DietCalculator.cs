namespace Gms.Services;

public record DietTargets(int Bmr, int Tdee, int Kcal, int ProteinG, int CarbsG, int FatG);

// Mifflin-St Jeor, an activity factor from training days, then a goal adjustment. General guidance only.
public static class DietCalculator
{
    public const string Note = "These numbers are general guidance. If you have a health condition, ask a doctor or dietitian first.";

    public static DietTargets Calculate(string gender, int age, decimal weightKg, decimal heightCm, string goal, int daysPerWeek)
    {
        var w = (double)weightKg;
        var bmr = 10 * w + 6.25 * (double)heightCm - 5 * age + gender switch { "M" => 5, "F" => -161, _ => -78 };
        var factor = daysPerWeek switch { <= 2 => 1.375, <= 4 => 1.55, _ => 1.725 };
        var tdee = bmr * factor;

        var floor = gender switch { "F" => 1200, "O" => 1350, _ => 1500 };
        var kcal = goal switch
        {
            "FAT_LOSS" => Math.Max(tdee - 400, floor),
            "MUSCLE_GAIN" => tdee + 250,
            _ => tdee
        };
        kcal = Math.Round(kcal / 10) * 10;

        var perKg = goal switch { "FAT_LOSS" => 2.0, "MUSCLE_GAIN" => 1.8, "STRENGTH" => 1.8, _ => 1.6 };
        var protein = Math.Min(perKg * w, kcal * 0.4 / 4);
        protein = Math.Round(protein / 5) * 5;

        var fat = Math.Max(kcal * 0.25 / 9, 0.6 * w);
        var carbs = Math.Max((kcal - protein * 4 - fat * 9) / 4, 0);

        return new DietTargets((int)Math.Round(bmr), (int)Math.Round(tdee), (int)kcal, (int)protein, (int)Math.Round(carbs), (int)Math.Round(fat));
    }

    public static int AgeOn(DateOnly birth, DateOnly today)
    {
        var age = today.Year - birth.Year;
        return birth.AddYears(age) > today ? age - 1 : age;
    }
}
