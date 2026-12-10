namespace Gms.Models.Entities;

public class Module
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
    public int SortOrder { get; set; }
}

public class MenuItem
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Title { get; set; } = "";
    public string? Icon { get; set; }
    public string? Url { get; set; }
    public int? ModuleId { get; set; }
    public int SortOrder { get; set; }
}
