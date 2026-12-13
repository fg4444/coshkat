using System.Security.Claims;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Coshkat.Web.Services;

public sealed class ActiveAccountCookieEvents(SignInManager<ApplicationUser> signIn, AppDbContext db) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var user = await signIn.ValidateSecurityStampAsync(context.Principal);
        if (user is null || !user.IsActive || user.TenantId != db.GetCurrentTenantId())
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        // Regenerate current roles on every request; never authorize with stale roles.
        context.ReplacePrincipal(await signIn.CreateUserPrincipalAsync(user));
    }
}
