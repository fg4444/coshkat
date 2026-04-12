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

    [StringLength(100)]
    [Display(Name = "المدينة")]
    public string? City { get; set; }

    [StringLength(20)]
    [Phone(ErrorMessage = "رقم الهاتف غير صحيح")]
    [Display(Name = "الهاتف")]
    public string? Phone { get; set; }

    [Display(Name = "نشط")]
    public bool IsActive { get; set; } = true;
}
