using Coshkat.Domain.Common;

namespace Coshkat.Domain.Entities;

public class ProjectCategory : TenantBaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Icon { get; set; }

    public ICollection<Project> Projects { get; set; } = [];
}
