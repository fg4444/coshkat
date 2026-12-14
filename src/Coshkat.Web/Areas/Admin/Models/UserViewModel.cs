using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Areas.Admin.Models;

public class UserViewModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "الاسم مطلوب")]
    [StringLength(200)]
    [Display(Name = "الاسم الكامل")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "اسم المستخدم مطلوب")]
    [RegularExpression(@"^[A-Za-z0-9._-]{3,50}$", ErrorMessage = "اسم المستخدم: حروف إنجليزية وأرقام فقط (3 إلى 50)، مثل ahmad1")]
    [Display(Name = "اسم المستخدم")]
    public string UserName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "البريد الإلكتروني غير صحيح")]
    [Display(Name = "البريد الإلكتروني (اختياري)")]
    public string? Email { get; set; }

    [StringLength(20)]
    [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "الرقم لازم يكون أرقام فقط (مثل 05xxxxxxxx)")]
    [Display(Name = "الجوال")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "الدور مطلوب")]
    [Display(Name = "الدور")]
    public string Role { get; set; } = string.Empty;

    [Display(Name = "الموقع")]
    public int? LocationId { get; set; }

    [Display(Name = "نشط")]
    public bool IsActive { get; set; } = true;

    [DataType(DataType.Password)]
    [Display(Name = "كلمة المرور")]
    [StringLength(100, MinimumLength = 12, ErrorMessage = "كلمة المرور 12 حرفًا على الأقل")]
    public string? Password { get; set; }

    public IEnumerable<SelectListItem> RoleOptions { get; set; } = [];
    public IEnumerable<SelectListItem> LocationOptions { get; set; } = [];
}

public class UserListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? LocationName { get; set; }
    public bool IsActive { get; set; }
}
