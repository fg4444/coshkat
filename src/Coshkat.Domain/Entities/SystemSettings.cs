using Coshkat.Domain.Common;

namespace Coshkat.Domain.Entities;

public class SystemSettings : TenantBaseEntity
{
    public string OrganizationName { get; set; } = string.Empty;
    public string? OrganizationLogo { get; set; }
    public string? ReceiptHeader { get; set; }
    public string? ReceiptFooter { get; set; }
    public string DefaultCurrency { get; set; } = "SAR";

    public bool EnableDailyClosing { get; set; } = true;

    public string? WhatsAppApiProvider { get; set; }
    public string? WhatsAppApiKey { get; set; }
    public string? WhatsAppApiUrl { get; set; }
}
