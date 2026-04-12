using System.ComponentModel.DataAnnotations;

namespace Coshkat.Web.Areas.Admin.Models;

public class DonorViewModel
{
    public int Id { get; set; }

    [StringLength(200)]
    [Display(Name = "الاسم الكامل")]
    public string? FullName { get; set; }

    [StringLength(20)]
    [Phone(ErrorMessage = "رقم الجوال غير صحيح")]
    [Display(Name = "رقم الجوال")]
    public string? PhoneNumber { get; set; }

    [StringLength(20)]
    [Display(Name = "رقم الهوية")]
    public string? NationalId { get; set; }

    [StringLength(200)]
    [EmailAddress(ErrorMessage = "البريد الإلكتروني غير صحيح")]
    [Display(Name = "البريد الإلكتروني")]
    public string? Email { get; set; }

    [StringLength(500)]
    [Display(Name = "ملاحظات")]
    public string? Notes { get; set; }
}
