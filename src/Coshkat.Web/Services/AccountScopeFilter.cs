using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Coshkat.Web.Services;

public sealed class AccountScopeFilter(UserManager<ApplicationUser> users) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true &&
            !context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            var user = await users.GetUserAsync(context.HttpContext.User);
            var principal = context.HttpContext.User;
            var accountPage = context.Controller is Controllers.AccountController;
            // كلمة مرور مؤقتة من المشرف/المدير: لازم يغيّرها قبل أي شي ثاني
            if (user is not null && user.IsActive && user.MustChangePassword && !accountPage)
            {
                context.Result = new RedirectToActionResult("ChangePassword", "Account", new { area = "" });
                return;
            }
            // المالية: ما لها موقع، وتشتغل في صفحة المالية بس
            if (user is not null && user.IsActive && principal.IsInRole(UserRoles.Finance) && !principal.IsInRole(UserRoles.Admin))
            {
                if (!accountPage && context.Controller is not Controllers.FinanceController)
                    context.Result = new RedirectToActionResult("Index", "Finance", new { area = "" });
                else
                {
                    context.HttpContext.Response.Headers.CacheControl = "no-store";
                    await next();
                }
                return;
            }
            if (user is null || !user.IsActive || (!accountPage && !principal.IsInRole(UserRoles.Admin) &&
                (!user.LocationId.HasValue || !(principal.IsInRole(UserRoles.Supervisor) || principal.IsInRole(UserRoles.Employee)))))
            { context.Result = new ForbidResult(); return; }
        }
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        await next();
    }
}
