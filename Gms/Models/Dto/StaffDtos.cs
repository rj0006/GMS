using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public class StaffSaveRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, RegularExpression("^[0-9]{10}$", ErrorMessage = "Enter a 10-digit mobile number.")]
    public string Mobile { get; set; } = "";

    [Required, StringLength(30)]
    public string Designation { get; set; } = "";

    [RegularExpression("^(MONTHLY|DAILY|HOURLY)$")]
    public string? SalaryType { get; set; }

    [Range(0, 10000000)]
    public decimal? SalaryAmount { get; set; }

    [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Enter the time as HH:MM.")]
    public string? ShiftStart { get; set; }

    [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Enter the time as HH:MM.")]
    public string? ShiftEnd { get; set; }

    public DateOnly? JoinDate { get; set; }
    public long? UserId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class StaffRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string Designation { get; set; } = "";
    public string? SalaryType { get; set; }
    public decimal? SalaryAmount { get; set; }
    public string? ShiftStart { get; set; }
    public string? ShiftEnd { get; set; }
    public DateOnly JoinDate { get; set; }
    public long? UserId { get; set; }
    public string? UserLogin { get; set; }
    public bool IsActive { get; set; }
}

public class StaffDayRow
{
    public long StaffId { get; set; }
    public string Name { get; set; } = "";
    public string Designation { get; set; } = "";
    public string? ShiftStart { get; set; }
    public long? AttendanceId { get; set; }
    public DateTime? CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public int LateMinutes { get; set; }
    public string? Method { get; set; }
    public string? Note { get; set; }
}

public class StaffAttendanceEditRequest
{
    [Required]
    public long? StaffId { get; set; }

    [Required]
    public DateOnly? WorkDate { get; set; }

    [Required, RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Enter the time as HH:MM.")]
    public string CheckIn { get; set; } = "";

    [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9]$", ErrorMessage = "Enter the time as HH:MM.")]
    public string? CheckOut { get; set; }

    [StringLength(200)]
    public string? Note { get; set; }
}

public class StaffScanRequest
{
    [Required, StringLength(64)]
    public string Code { get; set; } = "";
}

public class StaffMonthRow
{
    public long StaffId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public int LateMinutes { get; set; }
}

public class StaffMonthStaff
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Designation { get; set; } = "";
    public DateOnly JoinDate { get; set; }
}

public class UserOptionRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}

public class StaffActionRequest
{
    [Required]
    public long? StaffId { get; set; }
}

public class StaffScanResult
{
    public string Name { get; set; } = "";
    public string Action { get; set; } = "";
    public DateTime At { get; set; }
}
