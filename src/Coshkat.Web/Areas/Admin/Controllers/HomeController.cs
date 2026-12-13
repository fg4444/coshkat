using Microsoft.AspNetCore.Mvc;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class HomeController : AdminBaseController
{
    public IActionResult Index() => View();
}
