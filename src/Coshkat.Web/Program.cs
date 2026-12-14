using Coshkat.Infrastructure;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Infrastructure.Persistence.Seed;
using Coshkat.Web.Services;
using Coshkat.Web.Services.WhatsApp;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Serilog;

var appCulture = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.GetCultureInfo("ar-SA").Clone();
appCulture.DateTimeFormat.Calendar = new System.Globalization.GregorianCalendar();
appCulture.NumberFormat.NumberDecimalSeparator = ".";
appCulture.NumberFormat.NumberGroupSeparator = ",";
appCulture.NumberFormat.CurrencyDecimalSeparator = ".";
appCulture.NumberFormat.CurrencyGroupSeparator = ",";
appCulture.NumberFormat.DigitSubstitution = System.Globalization.DigitShapes.None;
appCulture.NumberFormat.NativeDigits = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = appCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = appCulture;

var builder = WebApplication.CreateBuilder(args);

// Serilog
builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/coshkat-.log", rollingInterval: RollingInterval.Day));

// Infrastructure (DbContext + Identity)
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddScoped<ActiveAccountCookieEvents>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.EventsType = typeof(ActiveAccountCookieEvents);
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p.RequireRole(Coshkat.Domain.Enums.UserRoles.Admin));
    options.AddPolicy("SupervisorOrAdmin", p => p.RequireRole(
        Coshkat.Domain.Enums.UserRoles.Admin,
        Coshkat.Domain.Enums.UserRoles.Supervisor));
    options.AddPolicy("FinanceOrAdmin", p => p.RequireRole(
        Coshkat.Domain.Enums.UserRoles.Admin,
        Coshkat.Domain.Enums.UserRoles.Finance));
    options.AddPolicy("DonorExport", p => p.RequireRole(
        Coshkat.Domain.Enums.UserRoles.Admin,
        Coshkat.Domain.Enums.UserRoles.Supervisor,
        Coshkat.Domain.Enums.UserRoles.Finance));
    options.AddPolicy("AnyAuthenticated", p => p.RequireAuthenticatedUser());
});

builder.Services.AddScoped<IReceiptNumberGenerator, ReceiptNumberGenerator>();
builder.Services.Configure<WhatsAppOptions>(builder.Configuration.GetSection(WhatsAppOptions.SectionName));
builder.Services.AddHttpClient<IWhatsAppService, UltraMsgWhatsAppService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Coshkat.Web.Services.Audit.IAuditService, Coshkat.Web.Services.Audit.AuditService>();
builder.Services.AddScoped<Coshkat.Web.Services.PasswordResetService>();

builder.Services.AddScoped<AccountScopeFilter>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<AccountScopeFilter>();
    var messages = options.ModelBindingMessageProvider;
    messages.SetValueMustNotBeNullAccessor(_ => "هذا الحقل مطلوب");
    messages.SetMissingBindRequiredValueAccessor(_ => "هذا الحقل مطلوب");
    messages.SetMissingKeyOrValueAccessor(() => "هذا الحقل مطلوب");
    messages.SetMissingRequestBodyRequiredValueAccessor(() => "البيانات المطلوبة غير موجودة");
    messages.SetAttemptedValueIsInvalidAccessor((_, _) => "لا يمكن إدخال نص في مكان رقم");
    messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"القيمة «{value}» غير صحيحة");
    messages.SetUnknownValueIsInvalidAccessor(_ => "القيمة غير صحيحة");
    messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "القيمة غير صحيحة");
    messages.SetValueIsInvalidAccessor(value => $"القيمة «{value}» غير صحيحة");
    messages.SetValueMustBeANumberAccessor(_ => "لا يمكن إدخال نص في مكان رقم");
    messages.SetNonPropertyValueMustBeANumberAccessor(() => "يجب إدخال رقم");
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("messages", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "anonymous",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    KnownNetworks = { },
    KnownProxies = { }
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    await next();
});
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Apply migrations + seed data
using (var scope = app.Services.CreateScope())
{
    var sp = scope.ServiceProvider;
    var db = sp.GetRequiredService<AppDbContext>();
    var userMgr = sp.GetRequiredService<UserManager<ApplicationUser>>();
    var roleMgr = sp.GetRequiredService<RoleManager<ApplicationRole>>();
    var cfg = sp.GetRequiredService<IConfiguration>();
    if (app.Environment.IsEnvironment("Testing"))
    {
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(
            Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetConnectionString(db.Database));
        if (!connection.InitialCatalog.StartsWith("CoshkatSecurityTest_", StringComparison.Ordinal))
            throw new InvalidOperationException("Testing must use an isolated CoshkatSecurityTest_ database.");
    }
    if (app.Environment.IsDevelopment() || cfg.GetValue<bool>("Database:RunSetupOnStartup"))
        await DbSeeder.SeedAsync(db, userMgr, roleMgr, cfg);
}

app.Run();

public partial class Program { }
