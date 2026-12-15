using System.ComponentModel.DataAnnotations;
using Coshkat.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Models.Donations;

public class DonationCreateViewModel
{
    [Required(ErrorMessage = "الموقع مطلوب")]
    [Display(Name = "الموقع")]
    public int? LocationId { get; set; }

    [Required(ErrorMessage = "المشروع مطلوب")]
    [Display(Name = "المشروع")]
    public int? ProjectId { get; set; }

    [Required(ErrorMessage = "المبلغ مطلوب")]
    [Range(0.01, 9999999, ErrorMessage = "المبلغ غير صحيح")]
    [Display(Name = "المبلغ")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "نوع الدفع مطلوب")]
    [Display(Name = "نوع الدفع")]
    public PaymentType? PaymentType { get; set; }

    [Display(Name = "وصف التبرع العيني")]
    [StringLength(500)]
    public string? InKindDescription { get; set; }

    [Display(Name = "اسم المتبرع")]
    [StringLength(200)]
    public string? DonorName { get; set; }

    [Display(Name = "جوال المتبرع")]
    [StringLength(15)]
    [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "رقم الجوال لازم يكون أرقام فقط (مثل 05xxxxxxxx)")]
    public string? DonorPhone { get; set; }

    [Display(Name = "ملاحظات")]
    [StringLength(500)]
    public string? Notes { get; set; }

    public IEnumerable<SelectListItem> LocationOptions { get; set; } = [];
    public IEnumerable<SelectListItem> ProjectOptions { get; set; } = [];
    public bool LockLocation { get; set; }
    public bool LockProject { get; set; }
    public string? LocationName { get; set; }
    public string? ProjectName { get; set; }
}

public class DonationListItemViewModel
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public string? DonorName { get; set; }
    public string? DonorPhone { get; set; }
    public decimal Amount { get; set; }
    public PaymentType PaymentType { get; set; }
    public bool ReceiptSentViaWhatsApp { get; set; }
}
