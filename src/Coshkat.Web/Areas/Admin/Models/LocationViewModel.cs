using System.ComponentModel.DataAnnotations;

namespace Coshkat.Web.Areas.Admin.Models;

public class LocationViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "اسم الموقع مطلوب")]
    [StringLength(200)]
    [Display(Name = "اسم الموقع")]
    public string Name { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "العنوان")]
    public string? Address { get; set; }

    [StringLength(20)]
    [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "الرقم لازم يكون أرقام فقط (مثل 05xxxxxxxx)")]
    [Display(Name = "الهاتف")]
    public string? Phone { get; set; }

    [Display(Name = "نشط")]
    public bool IsActive { get; set; } = true;
}
