using System.ComponentModel.DataAnnotations;

namespace Gms.Models.Dto;

public class EquipmentSaveRequest
{
    [Required]
    public long? EquipmentTypeId { get; set; }

    [Range(1, 1000)]
    public int Quantity { get; set; } = 1;

    [Range(0, 1000)]
    public int UnderRepair { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
}

public class EquipmentRow
{
    public long Id { get; set; }
    public long EquipmentTypeId { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int Quantity { get; set; }
    public int UnderRepair { get; set; }
    public int Working => Quantity - UnderRepair;
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
}

public class EquipmentTypeRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
}
