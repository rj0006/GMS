using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public class ClientOtpSendRequest
{
    [Required, RegularExpression("^[6-9][0-9]{9}$", ErrorMessage = "Enter a 10-digit mobile number.")]
    public string Mobile { get; set; } = "";
}

public class ClientOtpVerifyRequest : ClientOtpSendRequest
{
    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Enter the 6-digit code.")]
    public string Code { get; set; } = "";
}

public class ClientTokenResponse
{
    public string AccessToken { get; init; } = "";
    public DateTime AccessTokenExpiresAt { get; init; }
    public string RefreshToken { get; init; } = "";
    public DateTime RefreshTokenExpiresAt { get; init; }
    public bool IsNew { get; init; }
}

public static class ClientRules
{
    public const string GoalPattern = "^(FAT_LOSS|MUSCLE_GAIN|STRENGTH|GENERAL_FITNESS)$";
}

public class ClientProfileRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, RegularExpression("^[MFO]$", ErrorMessage = "Select the gender.")]
    public string Gender { get; set; } = "";

    [Required]
    public DateOnly? BirthDate { get; set; }

    [Required, Range(80, 250, ErrorMessage = "Height must be between 80 and 250 cm.")]
    public decimal? HeightCm { get; set; }

    [Required, RegularExpression("^(VEG|EGG|NONVEG)$", ErrorMessage = "Select the food type.")]
    public string FoodType { get; set; } = "";

    [Required, RegularExpression(ClientRules.GoalPattern, ErrorMessage = "Select the goal.")]
    public string Goal { get; set; } = "";

    [Required, RegularExpression("^(BEGINNER|INTERMEDIATE|ADVANCED)$", ErrorMessage = "Select the level.")]
    public string Level { get; set; } = "";

    [Required, Range(1, 7, ErrorMessage = "Days per week must be between 1 and 7.")]
    public int? DaysPerWeek { get; set; }

    [StringLength(300)]
    public string? Dislikes { get; set; }

    [StringLength(500)]
    public string? HealthNotes { get; set; }
}

public class ClientProfile
{
    public long Id { get; set; }
    public string Mobile { get; set; } = "";
    public string? Name { get; set; }
    public string? Gender { get; set; }
    public DateOnly? BirthDate { get; set; }
    public decimal? HeightCm { get; set; }
    public string? FoodType { get; set; }
    public string? Goal { get; set; }
    public string? Level { get; set; }
    public int? DaysPerWeek { get; set; }
    public string? Dislikes { get; set; }
    public string? HealthNotes { get; set; }
    public bool Onboarded { get; set; }
}

public class ClientCodeRequest
{
    [Required, StringLength(64)]
    public string Code { get; set; } = "";
}

public class ClientConsentRequest
{
    public bool ShareData { get; set; }
}

public class ClientGymRow
{
    public long TenantId { get; set; }
    public string GymName { get; set; } = "";
    public string? LogoPath { get; set; }
    public string? Phone { get; set; }
    public string? City { get; set; }
    public long MemberId { get; set; }
    public long MemberNo { get; set; }
    public bool IsActive { get; set; }
    public string? PlanName { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Status { get; set; } = "NONE";
    public decimal Due { get; set; }
    public string? TrainerName { get; set; }
    public bool ShareData { get; set; }
}

public class ClientActionRow
{
    public string Status { get; set; } = "";
    public string? Message { get; set; }
    public string? GymName { get; set; }
}

public class MeasurementRequest
{
    public DateOnly? MeasuredOn { get; set; }

    [Range(20, 400)] public decimal? WeightKg { get; set; }
    [Range(20, 300)] public decimal? WaistCm { get; set; }
    [Range(20, 300)] public decimal? ChestCm { get; set; }
    [Range(20, 300)] public decimal? HipCm { get; set; }
    [Range(10, 100)] public decimal? ArmCm { get; set; }
    [Range(10, 150)] public decimal? ThighCm { get; set; }
    [Range(2, 70)] public decimal? BodyFatPct { get; set; }

    public bool IsEmpty => WeightKg == null && WaistCm == null && ChestCm == null && HipCm == null && ArmCm == null && ThighCm == null && BodyFatPct == null;
}

public class MeasurementRow
{
    public long Id { get; set; }
    public DateOnly MeasuredOn { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? WaistCm { get; set; }
    public decimal? ChestCm { get; set; }
    public decimal? HipCm { get; set; }
    public decimal? ArmCm { get; set; }
    public decimal? ThighCm { get; set; }
    public decimal? BodyFatPct { get; set; }
}

public class WaterAddRequest
{
    public DateOnly? Day { get; set; }

    [Range(-2000, 2000)]
    public int Ml { get; set; } = 250;
}

public class WaterDay
{
    public DateOnly Day { get; set; }
    public int Ml { get; set; }
    public int TargetMl { get; set; }
}

public class ReminderRequest
{
    [Required, RegularExpression("^(WATER|MEAL|SUPPLEMENT|WORKOUT|MEASUREMENT)$", ErrorMessage = "Select the reminder type.")]
    public string Kind { get; set; } = "";

    [StringLength(100)]
    public string? Label { get; set; }

    [Required, RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Enter the time as HH:MM.")]
    public string TimeOfDay { get; set; } = "";

    [Range(1, 127, ErrorMessage = "Choose at least one day.")]
    public int DaysMask { get; set; } = 127;

    public bool Enabled { get; set; } = true;
}

public class ClientReminderRow
{
    public long Id { get; set; }
    public string Kind { get; set; } = "";
    public string? Label { get; set; }
    public string TimeOfDay { get; set; } = "";
    public int DaysMask { get; set; }
    public bool Enabled { get; set; }
}

public class ExerciseRow
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string MuscleGroup { get; set; } = "";
    public string Slot { get; set; } = "";
    public string Level { get; set; } = "";
    public bool IsCompound { get; set; }
    public bool IsTimed { get; set; }
    public string? Cues { get; set; }
    public string? VideoUrl { get; set; }
    public string Equipment { get; set; } = "";
    public bool Available { get; set; }
}

public class WorkoutSetRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Select the exercise.")]
    public long ExerciseId { get; set; }

    [Range(1, 50)]
    public int SetNo { get; set; } = 1;

    [Range(1, 500)]
    public int? Reps { get; set; }

    [Range(0, 1000)]
    public decimal? WeightKg { get; set; }

    [Range(1, 14400)]
    public int? DurationSec { get; set; }
}

public class WorkoutLogRequest
{
    // Sent by the app so a retry after a weak network does not save the workout twice.
    public Guid? ClientRef { get; set; }

    public DateOnly? LoggedOn { get; set; }

    [StringLength(100)]
    public string? DayName { get; set; }

    public long? PlanId { get; set; }

    [Range(1, 600)]
    public int? DurationMin { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    [Required, MinLength(1, ErrorMessage = "Add at least one set."), MaxLength(300)]
    public List<WorkoutSetRequest> Sets { get; set; } = [];
}

public class WorkoutLogRow
{
    public long Id { get; set; }
    public DateOnly LoggedOn { get; set; }
    public string? DayName { get; set; }
    public int? DurationMin { get; set; }
    public int SetCount { get; set; }
    public decimal VolumeKg { get; set; }
}

public class WorkoutSetRow
{
    public long ExerciseId { get; set; }
    public string ExerciseName { get; set; } = "";
    public int SetNo { get; set; }
    public int? Reps { get; set; }
    public decimal? WeightKg { get; set; }
    public int? DurationSec { get; set; }
}

public class WorkoutLogDetail
{
    public long Id { get; set; }
    public DateOnly LoggedOn { get; set; }
    public string? DayName { get; set; }
    public int? DurationMin { get; set; }
    public string? Notes { get; set; }
    public List<WorkoutSetRow> Sets { get; set; } = [];
}

public class ExerciseHistoryRow
{
    public long WorkoutId { get; set; }
    public DateOnly LoggedOn { get; set; }
    public int SetNo { get; set; }
    public int? Reps { get; set; }
    public decimal? WeightKg { get; set; }
    public int? DurationSec { get; set; }
}

public class PersonalRecordRow
{
    public long ExerciseId { get; set; }
    public string ExerciseName { get; set; } = "";
    public decimal BestWeightKg { get; set; }
    public int BestWeightReps { get; set; }
    public decimal BestEstimatedOneRepMax { get; set; }
    public DateOnly AchievedOn { get; set; }
}

public class WeeklyVolumeRow
{
    public DateOnly WeekStart { get; set; }
    public int Workouts { get; set; }
    public int Sets { get; set; }
    public decimal VolumeKg { get; set; }
}

public class FoodRow
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Diet { get; set; } = "";
    public string Serving { get; set; } = "";
    public decimal ServingG { get; set; }
    public decimal Kcal { get; set; }
    public decimal ProteinG { get; set; }
    public decimal CarbsG { get; set; }
    public decimal FatG { get; set; }
}

public class DietTargetsResponse
{
    public int Bmr { get; set; }
    public int Tdee { get; set; }
    public int Kcal { get; set; }
    public int ProteinG { get; set; }
    public int CarbsG { get; set; }
    public int FatG { get; set; }
    public decimal WeightKg { get; set; }
    public string Note { get; set; } = "";
}

public class MealItemRequest
{
    public long? FoodId { get; set; }

    [StringLength(100)]
    public string? Name { get; set; }

    [Range(0.1, 50)]
    public decimal Servings { get; set; } = 1;

    [Range(0, 5000)] public decimal? Kcal { get; set; }
    [Range(0, 500)] public decimal? ProteinG { get; set; }
    [Range(0, 1000)] public decimal? CarbsG { get; set; }
    [Range(0, 500)] public decimal? FatG { get; set; }
}

public class MealLogRequest
{
    public Guid? ClientRef { get; set; }
    public DateOnly? LoggedOn { get; set; }

    [Required, StringLength(100)]
    public string MealName { get; set; } = "";

    // Ate as planned: the meal of the client's own diet plan is copied.
    public long? PlanId { get; set; }
    public long? PlannedMealId { get; set; }

    [MaxLength(40)]
    public List<MealItemRequest> Items { get; set; } = [];
}

public class MealItemRow
{
    public string Name { get; set; } = "";
    public decimal Servings { get; set; }
    public decimal Kcal { get; set; }
    public decimal ProteinG { get; set; }
    public decimal CarbsG { get; set; }
    public decimal FatG { get; set; }
}

public class MealLogRow
{
    public long Id { get; set; }
    public string MealName { get; set; } = "";
    public List<MealItemRow> Items { get; set; } = [];
}

public class NutrientTotals
{
    public decimal Kcal { get; set; }
    public decimal ProteinG { get; set; }
    public decimal CarbsG { get; set; }
    public decimal FatG { get; set; }
}

public class DailyNutritionRow : NutrientTotals
{
    public DateOnly Day { get; set; }
}

public class MealDayResponse
{
    public DateOnly Day { get; set; }
    public List<MealLogRow> Meals { get; set; } = [];
    public NutrientTotals Totals { get; set; } = new();
    public DietTargetsResponse? Targets { get; set; }
}

public class TrendValue
{
    public decimal? Latest { get; set; }
    public DateOnly? LatestOn { get; set; }
    public decimal? WeekAgo { get; set; }
    public decimal? MonthAgo { get; set; }
    public decimal? ChangeWeek => Latest - WeekAgo;
    public decimal? ChangeMonth => Latest - MonthAgo;
}

public class WeeklySummary
{
    public DateOnly WeekStart { get; set; }
    public int WorkoutsDone { get; set; }
    public int? WorkoutsPlanned { get; set; }
    public int DaysLogged { get; set; }
    public decimal AvgKcal { get; set; }
    public decimal AvgProteinG { get; set; }
    public decimal AvgWaterMl { get; set; }
    public TrendValue Weight { get; set; } = new();
    public TrendValue Waist { get; set; } = new();
}
