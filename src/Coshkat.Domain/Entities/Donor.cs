using Coshkat.Domain.Common;

namespace Coshkat.Domain.Entities;

public class Donor : TenantBaseEntity
{
    public string? FullName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? NationalId { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }

    public ICollection<Donation> Donations { get; set; } = [];
}
