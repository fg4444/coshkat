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
            if (user is null || !user.IsActive || (!accountPage && !principal.IsInRole(UserRoles.Admin) &&
                (!user.LocationId.HasValue || !(principal.IsInRole(UserRoles.Supervisor) || principal.IsInRole(UserRoles.Employee)))))
            { context.Result = new ForbidResult(); return; }
        }
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        await next();
    }
}
