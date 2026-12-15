using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Models.Supervision;

public class SupervisionViewModel
{
    public List<SupervisionEmployeeRow> Employees { get; set; } = [];
    public List<SelectListItem> LocationOptions { get; set; } = [];
    public List<SupervisionProjectOption> ProjectOptions { get; set; } = [];
}

/// <summary>مشروع نشط؛ AllLocations أو قائمة المواقع المسموح فيها.</summary>
public class SupervisionProjectOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool AllLocations { get; set; }
    public List<int> LocationIds { get; set; } = [];
}

public class SupervisionEmployeeRow
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int? LocationId { get; set; }
    public string? LocationName { get; set; }
    public int? ProjectId { get; set; }
    public string? ProjectName { get; set; }
}
