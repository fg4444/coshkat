using Coshkat.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Coshkat.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = UserRoles.Admin)]
public abstract class AdminBaseController : Controller
{
}
