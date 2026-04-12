using System.ComponentModel.DataAnnotations;
using Coshkat.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Areas.Admin.Models;

public class ProjectViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "اسم المشروع مطلوب")]
    [StringLength(200)]
    [Display(Name = "اسم المشروع")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "الوصف")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "التصنيف مطلوب")]
    [Display(Name = "التصنيف")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "تاريخ البدء مطلوب")]
    [DataType(DataType.Date)]
    [Display(Name = "تاريخ البدء")]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    [Display(Name = "تاريخ الانتهاء")]
    public DateTime? EndDate { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "المبلغ يجب أن يكون موجباً")]
    [Display(Name = "المبلغ المستهدف (اختياري)")]
    public decimal? TargetAmount { get; set; }

    [Display(Name = "إقفال تلقائي عند بلوغ المستهدف")]
    public bool AutoCloseOnTarget { get; set; }

    [Display(Name = "الحالة")]
    public ProjectStatus Status { get; set; } = ProjectStatus.Active;

    [Display(Name = "متاح في كل المواقع")]
    public bool IsAvailableInAllLocations { get; set; } = true;

    [Display(Name = "مواقع محددة")]
    public List<int> SelectedLocationIds { get; set; } = [];

    public IEnumerable<SelectListItem> CategoryOptions { get; set; } = [];
    public IEnumerable<SelectListItem> LocationOptions { get; set; } = [];
}
