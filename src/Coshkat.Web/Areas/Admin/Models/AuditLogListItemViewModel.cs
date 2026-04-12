namespace Coshkat.Web.Areas.Admin.Models;

public class AuditLogListItemViewModel
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
}
