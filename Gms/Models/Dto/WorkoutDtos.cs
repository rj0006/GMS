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
