namespace Coshkat.Domain.Enums;

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Supervisor = "Supervisor";
    public const string Employee = "Employee";

    public static readonly string[] All = [Admin, Supervisor, Employee];
}
