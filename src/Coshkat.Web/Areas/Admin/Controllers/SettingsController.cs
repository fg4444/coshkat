using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Coshkat.Web.Services.Audit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class SettingsController : AdminBaseController
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public SettingsController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IActionResult> Index()
    {
        var settings = await _db.SystemSettings.FirstOrDefaultAsync() ?? new SystemSettings
        {
            OrganizationName = "كوشكات"
        };

        var vm = new SettingsViewModel
        {
            OrganizationName = settings.OrganizationName,
            ReceiptHeader = settings.ReceiptHeader,
            ReceiptFooter = settings.ReceiptFooter,
            DefaultCurrency = settings.DefaultCurrency,
            EnableDailyClosing = settings.EnableDailyClosing,
            WhatsAppApiProvider = settings.WhatsAppApiProvider,
            WhatsAppApiKey = settings.WhatsAppApiKey,
            WhatsAppApiUrl = settings.WhatsAppApiUrl
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(SettingsViewModel vm)
    {
        if (!ModelState.IsValid) return View("Index", vm);

        var settings = await _db.SystemSettings.FirstOrDefaultAsync();
        if (settings is null)
        {
            settings = new SystemSettings();
            _db.SystemSettings.Add(settings);
        }

        settings.OrganizationName = vm.OrganizationName;
        settings.ReceiptHeader = vm.ReceiptHeader;
        settings.ReceiptFooter = vm.ReceiptFooter;
        settings.DefaultCurrency = vm.DefaultCurrency;
        settings.EnableDailyClosing = vm.EnableDailyClosing;
        settings.WhatsAppApiProvider = vm.WhatsAppApiProvider;
        settings.WhatsAppApiKey = vm.WhatsAppApiKey;
        settings.WhatsAppApiUrl = vm.WhatsAppApiUrl;

        await _db.SaveChangesAsync();
        await _audit.LogAsync("Update", "SystemSettings", settings.Id.ToString(), $"EnableDailyClosing={vm.EnableDailyClosing}");

        TempData["Success"] = "تم حفظ الإعدادات";
        return RedirectToAction(nameof(Index));
    }
}
