using System.ComponentModel.DataAnnotations;

namespace Coshkat.Web.Models.Account;

public class ChangePasswordViewModel
{
    [DataType(DataType.Password)]
    [Display(Name = "كلمة المرور الحالية")]
    public string? CurrentPassword { get; set; }

    /// <summary>دخل بكلمة مؤقتة من المشرف: ما نطلب الحالية.</summary>
    public bool Forced { get; set; }

    [Required(ErrorMessage = "كلمة المرور الجديدة مطلوبة")]
    [StringLength(100, MinimumLength = 12, ErrorMessage = "كلمة المرور لازم تكون 12 خانة على الأقل")]
    [DataType(DataType.Password)]
    [Display(Name = "كلمة المرور الجديدة")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "تأكيد كلمة المرور مطلوب")]
    [DataType(DataType.Password)]
    [Display(Name = "تأكيد كلمة المرور الجديدة")]
    [Compare(nameof(NewPassword), ErrorMessage = "كلمتا المرور غير متطابقتين")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
