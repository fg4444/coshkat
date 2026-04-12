using Coshkat.Domain.Common;

namespace Coshkat.Domain.Entities;

public class Location : TenantBaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ProjectLocation> ProjectLocations { get; set; } = [];
    public ICollection<Donation> Donations { get; set; } = [];
}
