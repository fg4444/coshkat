namespace Coshkat.Web.Services.WhatsApp;

public class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "UltraMsg";
    public string InstanceId { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string DefaultCountryCode { get; set; } = "966";
}
