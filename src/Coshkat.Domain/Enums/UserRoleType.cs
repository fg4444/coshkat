namespace Coshkat.Domain.Enums;

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Supervisor = "Supervisor";
    public const string Employee = "Employee";
    /// <summary>المالية: تشوف التقارير والمبالغ لكل المواقع وتصدّر إكسل، بدون تسجيل أو تعديل.</summary>
    public const string Finance = "Finance";

    public static readonly string[] All = [Admin, Supervisor, Employee, Finance];
}
