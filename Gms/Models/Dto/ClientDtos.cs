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
