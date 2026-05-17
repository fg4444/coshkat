using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Coshkat.Infrastructure.Persistence.Seed;

public static class DbSeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IConfiguration configuration)
    {
        await db.Database.MigrateAsync();

        // 1) Default tenant
        var tenant = await db.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "DEFAULT");
        if (tenant is null)
        {
            tenant = new Tenant { Name = "المنظمة الافتراضية", Code = "DEFAULT", IsActive = true };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        // 2) Roles
        foreach (var role in UserRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new ApplicationRole(role));
        }

        // 3) Read seed credentials from configuration (env vars / user secrets / appsettings)
        var adminEmail = configuration["Seed:AdminEmail"];
        var adminPassword = configuration["Seed:AdminPassword"];
        var supervisorEmail = configuration["Seed:SupervisorEmail"];
        var supervisorPassword = configuration["Seed:SupervisorPassword"];
        var employeeEmail = configuration["Seed:EmployeeEmail"];
        var employeePassword = configuration["Seed:EmployeePassword"];

        // 4) Create default admin ONLY if no admin exists
        // Password is read from config and used ONCE for first creation only.
        // After that, password is owned by the user — never reset by seeder.
        var anyAdmin = await db.Users.IgnoreQueryFilters().AnyAsync();
        if (!anyAdmin)
        {
            if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            {
                throw new InvalidOperationException(
                    "First-run setup requires Seed:AdminEmail and Seed:AdminPassword in configuration. " +
                    "Set them via environment variables or appsettings.Development.json.");
            }

            var admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "المدير العام",
                IsActive = true,
                TenantId = tenant.Id
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, UserRoles.Admin);
            else
                throw new InvalidOperationException(
                    "Failed to create initial admin: " + string.Join(", ", result.Errors.Select(e => e.Description)));
        }

        // 5) Default project categories
        if (!await db.ProjectCategories.IgnoreQueryFilters().AnyAsync(c => c.TenantId == tenant.Id))
        {
            db.ProjectCategories.AddRange(
                new ProjectCategory { Name = "إفطار صائم", Icon = "utensils", TenantId = tenant.Id },
                new ProjectCategory { Name = "كفالة يتيم", Icon = "child", TenantId = tenant.Id },
                new ProjectCategory { Name = "بناء مسجد", Icon = "mosque", TenantId = tenant.Id },
                new ProjectCategory { Name = "إغاثة طارئة", Icon = "hand-holding-heart", TenantId = tenant.Id },
                new ProjectCategory { Name = "تبرع عام", Icon = "donate", TenantId = tenant.Id }
            );
            await db.SaveChangesAsync();
        }

        // 6) Default location
        var location = await db.Locations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.TenantId == tenant.Id && l.Name == "الفرع الرئيسي");
        if (location is null)
        {
            location = new Location
            {
                Name = "الفرع الرئيسي",
                City = "الرياض",
                Address = "الفرع الرئيسي للمنظمة",
                Phone = "0500000000",
                IsActive = true,
                TenantId = tenant.Id
            };
            db.Locations.Add(location);
            await db.SaveChangesAsync();
        }

        // 7) Default project
        var iftarCategory = await db.ProjectCategories.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenant.Id && c.Name == "إفطار صائم");
        if (iftarCategory is not null)
        {
            var hasProject = await db.Projects.IgnoreQueryFilters()
                .AnyAsync(p => p.TenantId == tenant.Id);
            if (!hasProject)
            {
                var project = new Project
                {
                    Name = "إفطار صائم 1447هـ",
                    Description = "مشروع إفطار صائم لشهر رمضان",
                    CategoryId = iftarCategory.Id,
                    StartDate = DateTime.UtcNow,
                    TargetAmount = 50000m,
                    AutoCloseOnTarget = false,
                    Status = ProjectStatus.Active,
                    IsAvailableInAllLocations = true,
                    TenantId = tenant.Id
                };
                db.Projects.Add(project);
                await db.SaveChangesAsync();

                db.Set<ProjectLocation>().Add(new ProjectLocation
                {
                    ProjectId = project.Id,
                    LocationId = location.Id
                });
                await db.SaveChangesAsync();
            }
        }

        // 8) Optional supervisor (only if email + password provided AND no supervisor exists)
        if (!string.IsNullOrWhiteSpace(supervisorEmail) && !string.IsNullOrWhiteSpace(supervisorPassword))
        {
            var existing = await userManager.FindByEmailAsync(supervisorEmail);
            if (existing is null)
            {
                var supervisor = new ApplicationUser
                {
                    UserName = supervisorEmail,
                    Email = supervisorEmail,
                    EmailConfirmed = true,
                    FullName = "المشرف العام",
                    IsActive = true,
                    TenantId = tenant.Id
                };
                var r = await userManager.CreateAsync(supervisor, supervisorPassword);
                if (r.Succeeded)
                    await userManager.AddToRoleAsync(supervisor, UserRoles.Supervisor);
            }
        }

        // 9) Optional employee
        if (!string.IsNullOrWhiteSpace(employeeEmail) && !string.IsNullOrWhiteSpace(employeePassword))
        {
            var existing = await userManager.FindByEmailAsync(employeeEmail);
            if (existing is null)
            {
                var employee = new ApplicationUser
                {
                    UserName = employeeEmail,
                    Email = employeeEmail,
                    EmailConfirmed = true,
                    FullName = "موظف الفرع الرئيسي",
                    IsActive = true,
                    TenantId = tenant.Id,
                    LocationId = location.Id
                };
                var r = await userManager.CreateAsync(employee, employeePassword);
                if (r.Succeeded)
                    await userManager.AddToRoleAsync(employee, UserRoles.Employee);
            }
        }

        // 10) Default system settings
        if (!await db.SystemSettings.IgnoreQueryFilters().AnyAsync(s => s.TenantId == tenant.Id))
        {
            db.SystemSettings.Add(new SystemSettings
            {
                OrganizationName = "المنظمة الافتراضية",
                DefaultCurrency = "SAR",
                EnableDailyClosing = true,
                ReceiptHeader = "بسم الله الرحمن الرحيم",
                ReceiptFooter = "جزاكم الله خيراً",
                TenantId = tenant.Id
            });
            await db.SaveChangesAsync();
        }
    }
}
