using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Models.Supervision;

public class SupervisionViewModel
{
    public List<SupervisionEmployeeRow> Employees { get; set; } = [];
    public List<SelectListItem> LocationOptions { get; set; } = [];
}

public class SupervisionEmployeeRow
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int? LocationId { get; set; }
    public string? LocationName { get; set; }
}
