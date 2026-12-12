using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public static class PayModes
{
    public const string Pattern = "^(CASH|UPI|CARD|BANK)$";
}

public class PlanSaveRequest
{
    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [Range(1, 3660, ErrorMessage = "Days must be between 1 and 3660.")]
    public int DurationDays { get; set; }

    [Range(0, 10000000)]
    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;
}

public class PlanRow
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public int DurationDays { get; init; }
    public decimal Price { get; init; }
    public bool IsActive { get; init; }
}

public class MemberSaveRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, RegularExpression("^[0-9]{10}$", ErrorMessage = "Enter a 10-digit mobile number.")]
    public string Mobile { get; set; } = "";

    [RegularExpression("^[MFO]$", ErrorMessage = "Select the gender.")]
    public string? Gender { get; set; }

    public DateOnly? BirthDate { get; set; }

    [EmailAddress, StringLength(200)]
    public string? Email { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public long? TrainerId { get; set; }

    [RegularExpression("^(FAT_LOSS|MUSCLE_GAIN|STRENGTH|GENERAL_FITNESS)$", ErrorMessage = "Select the goal.")]
    public string? Goal { get; set; }

    public bool IsActive { get; set; } = true;
}

// Add member and, in the same save, the first plan and payment.
public class MemberJoinRequest : MemberSaveRequest
{
    public long? PlanId { get; set; }
    public DateOnly? StartDate { get; set; }

    [Range(0, 10000000)]
    public decimal Discount { get; set; }

    [Range(0, 10000000)]
    public decimal AmountPaid { get; set; }

    [RegularExpression(PayModes.Pattern)]
    public string Mode { get; set; } = "CASH";

    [StringLength(100)]
    public string? ReferenceNo { get; set; }
}

public class RenewRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Select a plan.")]
    public long PlanId { get; set; }

    public DateOnly? StartDate { get; set; }

    [Range(0, 10000000)]
    public decimal Discount { get; set; }

    [Range(0, 10000000)]
    public decimal AmountPaid { get; set; }

    [RegularExpression(PayModes.Pattern)]
    public string Mode { get; set; } = "CASH";

    [StringLength(100)]
    public string? ReferenceNo { get; set; }
}

public class PayRequest
{
    [Range(0.01, 10000000)]
    public decimal Amount { get; set; }

    [RegularExpression(PayModes.Pattern)]
    public string Mode { get; set; } = "CASH";

    [StringLength(100)]
    public string? ReferenceNo { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }
}

public class MemberListItem
{
    public long Id { get; init; }
    public long MemberNo { get; init; }
    public string Name { get; init; } = "";
    public string Mobile { get; init; } = "";
    public bool IsActive { get; init; }
    public string? PlanName { get; init; }
    public DateOnly? EndDate { get; init; }
    public string Status { get; init; } = "NONE";
    public decimal Due { get; init; }
    public string? TrainerName { get; init; }
}

public class MemberDetail
{
    public long Id { get; init; }
    public long MemberNo { get; init; }
    public string Name { get; init; } = "";
    public string Mobile { get; init; } = "";
    public string? Gender { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? Email { get; init; }
    public string? Notes { get; init; }
    public DateOnly JoinDate { get; init; }
    public bool IsActive { get; init; }
    public long? TrainerId { get; init; }
    public string? Goal { get; init; }
}

public class MembershipRow
{
    public long Id { get; init; }
    public string PlanName { get; init; } = "";
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public decimal Price { get; init; }
    public decimal Discount { get; init; }
}

public class PaymentRow
{
    public long Id { get; init; }
    public long ReceiptNo { get; init; }
    public DateOnly PaidOn { get; init; }
    public long MemberId { get; init; }
    public string MemberName { get; init; } = "";
    public string Mobile { get; init; } = "";
    public decimal Amount { get; init; }
    public string Mode { get; init; } = "";
    public string? ReferenceNo { get; init; }
    public bool IsCancelled { get; init; }
}

public class AttendanceRow
{
    public long Id { get; init; }
    public long MemberId { get; init; }
    public long MemberNo { get; init; }
    public string MemberName { get; init; } = "";
    public string Mobile { get; init; } = "";
    public DateTime CheckIn { get; init; }
}

public class StaffTodaySummary
{
    public int Total { get; init; }
    public int Present { get; init; }
    public int Late { get; init; }
}

public class LeadsDueSummary
{
    public int Due { get; init; }
    public int Open { get; init; }
}

public class AbsentRow
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string Mobile { get; init; } = "";
    public DateOnly? LastVisit { get; init; }
    public int Total { get; init; }
}

public class CheckInRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Select a member.")]
    public long MemberId { get; set; }
}

public class SearchItem
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string? Meta { get; init; }
}
