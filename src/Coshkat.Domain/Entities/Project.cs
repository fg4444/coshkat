using Coshkat.Domain.Common;
using Coshkat.Domain.Enums;

namespace Coshkat.Domain.Entities;

public class Project : TenantBaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }

    public int CategoryId { get; set; }
    public ProjectCategory? Category { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }

    public decimal? TargetAmount { get; set; }
    public bool AutoCloseOnTarget { get; set; }

    public ProjectStatus Status { get; set; } = ProjectStatus.Active;
    public bool IsAvailableInAllLocations { get; set; } = true;

    public ICollection<ProjectLocation> ProjectLocations { get; set; } = [];
    public ICollection<Donation> Donations { get; set; } = [];
}
