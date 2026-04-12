using System.ComponentModel.DataAnnotations;

namespace Coshkat.Web.Areas.Admin.Models;

public class CategoryViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "اسم التصنيف مطلوب")]
    [StringLength(150)]
    [Display(Name = "اسم التصنيف")]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "أيقونة (Bootstrap Icon)")]
    public string? Icon { get; set; }
}
