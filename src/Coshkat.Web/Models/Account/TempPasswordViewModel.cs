namespace Coshkat.Web.Models.Account;

public class TempPasswordViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string TempPassword { get; set; } = string.Empty;
    public string BackUrl { get; set; } = "/";
    public string BackLabel { get; set; } = "رجوع";
}
