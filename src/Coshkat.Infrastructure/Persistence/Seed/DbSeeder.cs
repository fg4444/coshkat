using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Infrastructure.Persistence.Seed;

public static class DbSeeder
{
    public const string DefaultAdminEmail = "admin@coshkat.local";
    public const string DefaultAdminPassword = "Admin@123456";

    public static async Task SeedAsync(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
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

        // 3) Default admin
        var admin = await userManager.FindByEmailAsync(DefaultAdminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = DefaultAdminEmail,
                Email = DefaultAdminEmail,
                EmailConfirmed = true,
                FullName = "المدير العام",
                IsActive = true,
                TenantId = tenant.Id
            };
            var result = await userManager.CreateAsync(admin, DefaultAdminPassword);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, UserRoles.Admin);
        }

        // 4) Default project categories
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

        // 5) Default system settings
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
