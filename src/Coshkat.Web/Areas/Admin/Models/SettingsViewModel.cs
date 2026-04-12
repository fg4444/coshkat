using System.ComponentModel.DataAnnotations;

namespace Coshkat.Web.Areas.Admin.Models;

public class SettingsViewModel
{
    [Required(ErrorMessage = "اسم الجهة مطلوب")]
    [StringLength(200)]
    [Display(Name = "اسم الجهة / المنظمة")]
    public string OrganizationName { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "رأس الإيصال")]
    public string? ReceiptHeader { get; set; }

    [StringLength(500)]
    [Display(Name = "ذيل الإيصال")]
    public string? ReceiptFooter { get; set; }

    [StringLength(10)]
    [Display(Name = "العملة الافتراضية")]
    public string DefaultCurrency { get; set; } = "SAR";

    [Display(Name = "تفعيل الإقفال اليومي")]
    public bool EnableDailyClosing { get; set; }

    [StringLength(50)]
    [Display(Name = "مزود الواتساب")]
    public string? WhatsAppApiProvider { get; set; }

    [StringLength(500)]
    [Display(Name = "مفتاح API للواتساب")]
    public string? WhatsAppApiKey { get; set; }

    [StringLength(500)]
    [Display(Name = "رابط API للواتساب")]
    public string? WhatsAppApiUrl { get; set; }
}
