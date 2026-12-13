using System.Security.Claims;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;

namespace Coshkat.Web.Services;

public static class AccessScope
{
    public static bool CanUseLocation(ClaimsPrincipal principal, ApplicationUser user, int locationId) =>
        user.IsActive && (principal.IsInRole(UserRoles.Admin) ||
            ((principal.IsInRole(UserRoles.Supervisor) || principal.IsInRole(UserRoles.Employee)) &&
             user.LocationId == locationId));

    public static bool CanReadRecord(ClaimsPrincipal principal, ApplicationUser user, int locationId, string employeeId) =>
        CanUseLocation(principal, user, locationId) &&
        (!principal.IsInRole(UserRoles.Employee) || employeeId == user.Id);
}
