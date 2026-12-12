using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public class PlanExerciseSave
{
    [Required]
    public long? ExerciseId { get; set; }

    [Range(1, 20)]
    public int Sets { get; set; } = 3;

    [Range(1, 100)]
    public int? RepMin { get; set; }

    [Range(1, 100)]
    public int? RepMax { get; set; }

    [Range(5, 7200)]
    public int? DurationSec { get; set; }

    [Range(0, 600)]
    public int? RestSec { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }
}

public class PlanDaySave
{
    [StringLength(100)]
    public string Name { get; set; } = "";

    public List<PlanExerciseSave> Exercises { get; set; } = [];
}

public class WorkoutPlanSaveRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, MinLength(1, ErrorMessage = "A plan needs at least one day."), MaxLength(7)]
    public List<PlanDaySave> Days { get; set; } = [];
}

public class PlanGenerateRequest
{
    public long? MemberId { get; set; }

    [StringLength(100)]
    public string? Name { get; set; }

    [RegularExpression(ClientRules.GoalPattern, ErrorMessage = "Select the goal.")]
    public string? Goal { get; set; }

    [Required, RegularExpression("^(BEGINNER|INTERMEDIATE|ADVANCED)$", ErrorMessage = "Select the level.")]
    public string Level { get; set; } = "BEGINNER";

    [Range(1, 7, ErrorMessage = "Days per week must be between 1 and 7.")]
    public int DaysPerWeek { get; set; } = 3;
}

public class PlanAssignRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Select a member.")]
    public long MemberId { get; set; }
}

public class ClientPlanGenerateRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Select a gym.")]
    public long TenantId { get; set; }
}

public class WorkoutPlanListRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Goal { get; set; }
    public string Level { get; set; } = "";
    public int DaysPerWeek { get; set; }
    public long? MemberId { get; set; }
    public string? MemberName { get; set; }
    public string Status { get; set; } = "";
    public DateOnly StartedOn { get; set; }
}

public class ClientWorkoutPlanRow
{
    public long PlanId { get; set; }
    public long TenantId { get; set; }
    public string GymName { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Goal { get; set; }
    public int DaysPerWeek { get; set; }
    public DateOnly StartedOn { get; set; }
}

public class PlanMealItemSave
{
    [Required]
    public long? FoodId { get; set; }

    [Range(0.5, 20)]
    public decimal Servings { get; set; } = 1;

    [StringLength(300)]
    public string? Note { get; set; }
}

public class PlanMealSave
{
    [StringLength(100)]
    public string Name { get; set; } = "";

    public List<PlanMealItemSave> Items { get; set; } = [];
}

public class DietPlanSaveRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, MinLength(1, ErrorMessage = "A diet plan needs at least one meal."), MaxLength(8)]
    public List<PlanMealSave> Meals { get; set; } = [];
}

public class DietGenerateRequest
{
    public long? MemberId { get; set; }

    [StringLength(100)]
    public string? Name { get; set; }

    [RegularExpression(ClientRules.GoalPattern, ErrorMessage = "Select the goal.")]
    public string? Goal { get; set; }

    [Required, RegularExpression("^(VEG|EGG|NONVEG)$", ErrorMessage = "Select the food type.")]
    public string FoodType { get; set; } = "VEG";

    [Range(1, 7)]
    public int DaysPerWeek { get; set; } = 3;

    [Range(20, 400, ErrorMessage = "Weight must be between 20 and 400 kg.")]
    public decimal? WeightKg { get; set; }

    [Range(80, 250, ErrorMessage = "Height must be between 80 and 250 cm.")]
    public decimal? HeightCm { get; set; }

    [Range(12, 90)]
    public int? Age { get; set; }

    [RegularExpression("^[MFO]$")]
    public string? Gender { get; set; }

    [StringLength(300)]
    public string? Dislikes { get; set; }
}

public class DietPlanListRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Goal { get; set; }
    public string FoodType { get; set; } = "";
    public int KcalTarget { get; set; }
    public int ProteinTargetG { get; set; }
    public long? MemberId { get; set; }
    public string? MemberName { get; set; }
    public string Status { get; set; } = "";
    public DateOnly StartedOn { get; set; }
}

public class ClientDietPlanRow
{
    public long PlanId { get; set; }
    public long TenantId { get; set; }
    public string GymName { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Goal { get; set; }
    public int KcalTarget { get; set; }
    public int ProteinTargetG { get; set; }
    public DateOnly StartedOn { get; set; }
}
