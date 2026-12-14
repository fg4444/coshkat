using System.Security.Cryptography;
using Coshkat.Infrastructure.Identity;
using Coshkat.Web.Services.Audit;
using Microsoft.AspNetCore.Identity;

namespace Coshkat.Web.Services;

/// <summary>
/// إعادة تعيين كلمة المرور من المشرف أو المدير: يطلّع كلمة مؤقتة تظهر مرة وحدة،
/// ويُجبر المستخدم يغيّرها أول ما يدخل. ما فيه إيميل ولا رسائل.
/// </summary>
public sealed class PasswordResetService(UserManager<ApplicationUser> users, IAuditService audit)
{
    // بدون الحروف اللي تتلخبط بالقراءة (I l O 0 1)
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lower = "abcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";

    public static string GenerateTemporaryPassword(int length = 12)
    {
        var all = Upper + Lower + Digits;
        var chars = new char[length];
        chars[0] = Upper[RandomNumberGenerator.GetInt32(Upper.Length)];
        chars[1] = Lower[RandomNumberGenerator.GetInt32(Lower.Length)];
        chars[2] = Digits[RandomNumberGenerator.GetInt32(Digits.Length)];
        for (var i = 3; i < length; i++) chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }

    /// <returns>كلمة المرور المؤقتة، أو null مع رسالة الخطأ.</returns>
    public async Task<(string? TempPassword, string? Error)> ResetAsync(ApplicationUser user, string byRole)
    {
        var temp = GenerateTemporaryPassword();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, temp);
        if (!result.Succeeded)
            return (null, string.Join(" ", result.Errors.Select(e => e.Description)));

        user.MustChangePassword = true;
        await users.UpdateAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await users.UpdateSecurityStampAsync(user); // يطلّعه من أي جهاز داخل فيه

        await audit.LogAsync("ResetPassword", "User", user.Id, $"By {byRole}; temporary password issued");
        return (temp, null);
    }
}
