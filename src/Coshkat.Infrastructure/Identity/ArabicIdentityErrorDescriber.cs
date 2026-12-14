using Microsoft.AspNetCore.Identity;

namespace Coshkat.Infrastructure.Identity;

/// <summary>رسائل أخطاء الحسابات بالعربي بدل الإنجليزي.</summary>
public class ArabicIdentityErrorDescriber : IdentityErrorDescriber
{
    private static IdentityError E(string code, string msg) => new() { Code = code, Description = msg };

    public override IdentityError DuplicateUserName(string userName) => E(nameof(DuplicateUserName), $"اسم المستخدم «{userName}» مستخدم من قبل، اختر اسماً ثانياً");
    public override IdentityError InvalidUserName(string? userName) => E(nameof(InvalidUserName), "اسم المستخدم غير صحيح: حروف إنجليزية وأرقام فقط");
    public override IdentityError DuplicateEmail(string email) => E(nameof(DuplicateEmail), $"البريد «{email}» مستخدم من قبل");
    public override IdentityError InvalidEmail(string? email) => E(nameof(InvalidEmail), "البريد الإلكتروني غير صحيح");
    public override IdentityError PasswordTooShort(int length) => E(nameof(PasswordTooShort), $"كلمة المرور لازم تكون {length} خانة على الأقل");
    public override IdentityError PasswordRequiresDigit() => E(nameof(PasswordRequiresDigit), "كلمة المرور لازم يكون فيها رقم واحد على الأقل");
    public override IdentityError PasswordRequiresLower() => E(nameof(PasswordRequiresLower), "كلمة المرور لازم يكون فيها حرف إنجليزي صغير");
    public override IdentityError PasswordRequiresUpper() => E(nameof(PasswordRequiresUpper), "كلمة المرور لازم يكون فيها حرف إنجليزي كبير");
    public override IdentityError PasswordRequiresNonAlphanumeric() => E(nameof(PasswordRequiresNonAlphanumeric), "كلمة المرور لازم يكون فيها رمز مثل ! أو @");
    public override IdentityError PasswordMismatch() => E(nameof(PasswordMismatch), "كلمة المرور الحالية غير صحيحة");
    public override IdentityError InvalidToken() => E(nameof(InvalidToken), "انتهت صلاحية العملية، حاول مرة ثانية");
    public override IdentityError ConcurrencyFailure() => E(nameof(ConcurrencyFailure), "تعدّلت البيانات من شخص ثاني، حدّث الصفحة وحاول مرة ثانية");
    public override IdentityError DefaultError() => E(nameof(DefaultError), "صار خطأ غير متوقع");
}
