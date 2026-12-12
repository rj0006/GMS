using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public static class LeadRules
{
    public const string SourcePattern = "^(WALK_IN|PHONE|REFERRAL|SOCIAL|WEBSITE|OTHER)$";
    public static readonly string[] OpenStatuses = ["NEW", "CONTACTED", "TRIAL"];
}

public class LeadSaveRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, RegularExpression("^[0-9]{10}$", ErrorMessage = "Enter a 10-digit mobile number.")]
    public string Mobile { get; set; } = "";

    [EmailAddress, StringLength(200)]
    public string? Email { get; set; }

    [RegularExpression(LeadRules.SourcePattern)]
    public string Source { get; set; } = "WALK_IN";

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateOnly? FollowUpOn { get; set; }
    public long? AssignedTo { get; set; }
}

public class LeadFollowUpRequest
{
    [Required, StringLength(500)]
    public string Note { get; set; } = "";

    [Required, RegularExpression("^(CONTACTED|TRIAL|LOST)$", ErrorMessage = "Select the status.")]
    public string Status { get; set; } = "CONTACTED";

    public DateOnly? FollowUpOn { get; set; }
    public DateOnly? TrialOn { get; set; }
}

public class LeadConvertRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Select a plan.")]
    public long PlanId { get; set; }

    [Range(0, 10000000)]
    public decimal Discount { get; set; }

    [Range(0, 10000000)]
    public decimal AmountPaid { get; set; }

    [RegularExpression(PayModes.Pattern)]
    public string Mode { get; set; } = "CASH";

    [StringLength(100)]
    public string? ReferenceNo { get; set; }
}

public class LeadRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string? Email { get; set; }
    public string Source { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Notes { get; set; }
    public DateOnly? FollowUpOn { get; set; }
    public DateOnly? TrialOn { get; set; }
    public long? AssignedTo { get; set; }
    public string? AssignedName { get; set; }
    public long? ConvertedMemberId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class LeadActivityRow
{
    public string Status { get; set; } = "";
    public string Note { get; set; } = "";
    public DateOnly? FollowUpOn { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ByName { get; set; }
}

public class LeadSummaryRow
{
    public string Name { get; set; } = "";
    public int Total { get; set; }
    public int Won { get; set; }
    public int Lost { get; set; }
    public int Open { get; set; }
}
