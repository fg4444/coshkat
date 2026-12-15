using Coshkat.Domain.Common;
using Coshkat.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace Coshkat.Infrastructure.Identity;

public class ApplicationUser : IdentityUser, ITenantEntity
{
    public string FullName { get; set; } = string.Empty;
    public int? LocationId { get; set; }
    public Location? Location { get; set; }
    /// <summary>المشروع اللي حدده المشرف للموظف؛ يظهر ثابتاً في صفحة تسجيل التبرع.</summary>
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>يتفعّل لما المشرف أو المدير يعيد تعيين كلمة المرور؛ يُجبر المستخدم يغيّرها عند الدخول.</summary>
    public bool MustChangePassword { get; set; }
    public int TenantId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ApplicationRole : IdentityRole
{
    public ApplicationRole() { }
    public ApplicationRole(string name) : base(name) { }
}
