using Gms.Data;
using Gms.Infrastructure;
using Gms.Models.Dto;

namespace Gms.Services;

// The signed-in client's calorie and protein targets, from the profile and the latest weight.
public class ClientTargetsService(ClientRepository clients, ClientTrackingRepository tracking)
{
    public async Task<(DietTargetsResponse? Targets, string? Error)> GetAsync()
    {
        var profile = await clients.GetAsync();
        if (profile is not { Onboarded: true, Gender: not null, BirthDate: not null, HeightCm: not null, Goal: not null, DaysPerWeek: not null })
            return (null, "Please complete your profile first.");
        if (await tracking.LatestWeightAsync() is not decimal weight)
            return (null, "Please add your weight first.");

        var age = DietCalculator.AgeOn(profile.BirthDate.Value, ClientClock.Today());
        var t = DietCalculator.Calculate(profile.Gender, age, weight, profile.HeightCm.Value, profile.Goal, profile.DaysPerWeek.Value);
        return (new DietTargetsResponse
        {
            Bmr = t.Bmr, Tdee = t.Tdee, Kcal = t.Kcal, ProteinG = t.ProteinG, CarbsG = t.CarbsG, FatG = t.FatG,
            WeightKg = weight, Note = DietCalculator.Note
        }, null);
    }
}
