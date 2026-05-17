# دليل إعادة بناء مشروع كوشكات (Coshkat Rebuild Guide)

نظام استقبال وإدارة التبرعات للمنظمات الخيرية — ASP.NET Core MVC 9، عربي RTL، PWA.

---

## 1. نظرة عامة

- **الاسم:** كوشكات (Coshkat)
- **النوع:** ASP.NET Core MVC 9 + Razor Views
- **اللغة:** عربي (RTL)
- **قاعدة البيانات:** SQL Server LocalDB + EF Core 9 Code-First
- **الهوية:** ASP.NET Core Identity (Admin / Supervisor / Employee)
- **المعمارية:** Clean Architecture (Domain / Application / Infrastructure / Web)
- **متعدد المستأجرين:** EF Global Query Filters + `ITenantEntity`
- **الحذف الناعم:** `IsDeleted`
- **الواجهة:** Bootstrap 5 RTL + Bootstrap Icons + خط Tajawal
- **PWA:** Service Worker + manifest + offline
- **WhatsApp:** UltraMsg HTTP API
- **السجلات:** Serilog
- **الاختبارات:** xUnit + EF InMemory

---

## 2. هيكل الحل (Solution Structure)

```
coshkat/
├── Coshkat.sln
├── src/
│   ├── Coshkat.Domain/           # الكيانات + Enums + واجهات مشتركة
│   ├── Coshkat.Application/      # DTOs + خدمات التطبيق (اختياري)
│   ├── Coshkat.Infrastructure/   # AppDbContext + Identity + Migrations + Seed
│   └── Coshkat.Web/              # MVC + Views + wwwroot + Services
└── tests/
    └── Coshkat.Tests/            # xUnit
```

### أوامر إنشاء الحل

```bash
dotnet new sln -n Coshkat
dotnet new classlib -n Coshkat.Domain          -o src/Coshkat.Domain
dotnet new classlib -n Coshkat.Application     -o src/Coshkat.Application
dotnet new classlib -n Coshkat.Infrastructure  -o src/Coshkat.Infrastructure
dotnet new mvc      -n Coshkat.Web             -o src/Coshkat.Web
dotnet new xunit    -n Coshkat.Tests           -o tests/Coshkat.Tests

dotnet sln add src/Coshkat.Domain src/Coshkat.Application src/Coshkat.Infrastructure src/Coshkat.Web tests/Coshkat.Tests

dotnet add src/Coshkat.Application     reference src/Coshkat.Domain
dotnet add src/Coshkat.Infrastructure  reference src/Coshkat.Domain src/Coshkat.Application
dotnet add src/Coshkat.Web             reference src/Coshkat.Domain src/Coshkat.Application src/Coshkat.Infrastructure
dotnet add tests/Coshkat.Tests         reference src/Coshkat.Web
```

### الحزم المطلوبة

**Coshkat.Infrastructure:**
```bash
dotnet add src/Coshkat.Infrastructure package Microsoft.EntityFrameworkCore.SqlServer --version 9.0.14
dotnet add src/Coshkat.Infrastructure package Microsoft.EntityFrameworkCore.Tools     --version 9.0.14
dotnet add src/Coshkat.Infrastructure package Microsoft.AspNetCore.Identity.EntityFrameworkCore --version 9.0.14
```

**Coshkat.Web:**
```bash
dotnet add src/Coshkat.Web package Microsoft.EntityFrameworkCore.Design --version 9.0.14
dotnet add src/Coshkat.Web package Microsoft.AspNetCore.Identity.UI     --version 9.0.14
dotnet add src/Coshkat.Web package Serilog.AspNetCore
```

**Tests:**
```bash
dotnet add tests/Coshkat.Tests package Microsoft.EntityFrameworkCore.InMemory --version 9.0.14
```

---

## 3. كيانات النطاق (Domain Entities)

في `src/Coshkat.Domain/Entities/`:

- **Tenant** — المنظمة (Name, Code, IsActive)
- **Location** — الموقع (Name, Code, Address, TenantId)
- **ProjectCategory** — فئة المشروع (Name, Icon, TenantId)
- **Project** — المشروع (Name, Description, CategoryId, TargetAmount, AutoCloseOnTarget, IsActive, TenantId)
- **ProjectLocation** — ربط المشروع بالموقع (many-to-many)
- **Donor** — المتبرع (FullName, Phone, Email, TenantId) — تطابق/إنشاء تلقائي عبر الهاتف
- **Donation** — التبرع (ReceiptNumber, Amount, PaymentType, Notes, DonorId, ProjectId, LocationId, EmployeeId, DailyClosingId, CreatedAt, TenantId)
- **DailyClosing** — التقفيل اليومي (Date, LocationId, EmployeeId, TotalAmount, Status [Draft/Submitted/Approved/Rejected], ApprovedById, Notes, TenantId)
- **SystemSettings** — الإعدادات (OrganizationName, DefaultCurrency, EnableDailyClosing, ReceiptHeader, ReceiptFooter, TenantId)
- **AuditLog** — (UserId, UserName, Action, EntityType, EntityId, Details, IpAddress, CreatedAt, TenantId)

**واجهات مشتركة:** `ITenantEntity { int TenantId }`, `ISoftDelete { bool IsDeleted }`, `IAuditable { DateTime CreatedAt; DateTime? UpdatedAt }`.

**Enums:** `PaymentType { Cash, Bank, Card, Other }`, `ClosingStatus { Draft, Submitted, Approved, Rejected }`, `UserRoles.All = { Admin, Supervisor, Employee }`.

**Identity:** `ApplicationUser : IdentityUser<int>` مع `FullName`, `IsActive`, `TenantId`, `LocationId?`. `ApplicationRole : IdentityRole<int>`.

---

## 4. البنية التحتية (Infrastructure)

### AppDbContext

- يرث من `IdentityDbContext<ApplicationUser, ApplicationRole, int>`
- `DbSet` لكل كيان
- `ApplyGlobalFilters` عبر Reflection: لكل كيان ينفذ `ITenantEntity` أو `ISoftDelete` يضيف فلتر عام
- `ICurrentTenantService` + `ICurrentUserService` يتم حقنها لقراءة `TenantId`/`UserId` الحاليين

### المهاجرات (Migrations)

```bash
dotnet ef migrations add Initial --project src/Coshkat.Infrastructure --startup-project src/Coshkat.Web
dotnet ef database update        --project src/Coshkat.Infrastructure --startup-project src/Coshkat.Web
```

### DbSeeder (`src/Coshkat.Infrastructure/Persistence/Seed/DbSeeder.cs`)

عند كل إقلاع:
1. `MigrateAsync()`
2. ينشئ `Tenant DEFAULT`
3. ينشئ أدوار `Admin/Supervisor/Employee`
4. ينشئ/يُحدّث المستخدم الإداري ويعيد ضبط كلمة المرور ويفك الحظر ويصفر محاولات الفشل
5. يزرع فئات المشاريع الافتراضية (إفطار صائم، كفالة يتيم، بناء مسجد، إغاثة طارئة، تبرع عام)
6. يزرع `SystemSettings` الافتراضية

**بيانات الدخول الافتراضية:**
- البريد: `admin@coshkat.local`
- كلمة المرور: `Admin@123456`

---

## 5. الإعدادات (Configuration)

### `src/Coshkat.Web/appsettings.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=CoshkatDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  },
  "WhatsApp": {
    "Enabled": false,
    "Provider": "UltraMsg",
    "InstanceId": "",
    "Token": "",
    "DefaultCountryCode": "966"
  },
  "Serilog": { "MinimumLevel": "Information" }
}
```

### السياسات (Policies) في `Program.cs`

```csharp
options.AddPolicy("AdminOnly",         p => p.RequireRole("Admin"));
options.AddPolicy("SupervisorOrAdmin", p => p.RequireRole("Admin","Supervisor"));
```

### `UseForwardedHeaders` للنشر خلف Reverse Proxy.

---

## 6. المراحل (Phases 0–10)

### Phase 0 — البنية الأساسية
- إنشاء الحل والمشاريع والحزم
- تهيئة Serilog، Bootstrap RTL في `_Layout`, خط Tajawal

### Phase 1 — النطاق + المهاجرات
- كل الكيانات + `AppDbContext` + Identity + Migration `Initial` + DbSeeder

### Phase 2 — الهوية والصلاحيات
- `AccountController` (Login/Logout/AccessDenied)
- `Views/Account/Login.cshtml` — حقول `dir="ltr"` بدون input-group
- تسجيل الدخول بالبريد، الأدوار الثلاثة

### Phase 3 — الإدارة (Areas/Admin)
- CRUD للمواقع، فئات المشاريع، المشاريع (مع ربط المواقع)، المستخدمين
- `Areas/Admin/Controllers/*` + Views

### Phase 4 — تسجيل التبرعات
- `Services/ReceiptNumberGenerator.cs` — يولد `LOC{locId:D2}-{yyyyMMdd}-{seq:D4}` باستخدام `SemaphoreSlim`
- `DonationsController` — Create/Save/Index/Details/ResendWhatsApp/ProjectsForLocation
- AJAX لفلترة المشاريع حسب الموقع
- إنشاء/مطابقة المتبرع عبر الهاتف
- إغلاق المشروع تلقائياً عند بلوغ الهدف إذا كان `AutoCloseOnTarget`
- موظف Employee مقيّد بموقعه (`LockLocation`)

### Phase 5 — WhatsApp (UltraMsg)
- `Services/WhatsApp/` : `WhatsAppOptions`, `IWhatsAppService`, `UltraMsgWhatsAppService`, `ReceiptMessageBuilder`
- تطبيع الهاتف: `05xxx → 9665xxx`
- قالب رسالة عربي مع إيموجي
- إرسال تلقائي عند الحفظ + زر إعادة إرسال

### Phase 6 — التقفيل اليومي
- `DailyClosingsController` — Index/Today/Submit/Details/Approve/Reject
- يقرأ `SystemSettings.EnableDailyClosing` عبر `IsFeatureEnabledAsync`
- الرفض يفك ربط التبرعات (`DailyClosingId = null`)
- رابط في Navbar مشروط بالتفعيل

### Phase 7 — لوحة التحكم + التقارير
- `HomeController` — KPIs حسب الدور (اليوم/الشهر/السنة، المشاريع النشطة، التقفيلات المعلقة، أعلى 5 مشاريع/مواقع/موظفين)
- `ReportsController` (SupervisorOrAdmin) — فلاتر (تاريخ، موقع، مشروع، فئة، موظف) + GroupBy (مشروع/موقع/فئة/موظف/نوع دفع/يوم)
- شريط تقدم نسبي

### Phase 8 — التدقيق + الإعدادات
- `Services/Audit/IAuditService.cs` + `AuditService.cs` — `IHttpContextAccessor` لمستخدم + IP
- `Areas/Admin/Controllers/SettingsController.cs` — تعديل `SystemSettings`
- `Areas/Admin/Controllers/AuditLogsController.cs` — فلترة + آخر 500
- ربط `IAuditService` في: `Donations.Save`, `DailyClosings.Submit/Approve/Reject`, `Settings.Save`

### Phase 9 — PWA + السحابة
- `wwwroot/manifest.webmanifest` — standalone, RTL, shortcuts
- `wwwroot/icons/icon.svg` — أيقونة قلب زرقاء
- `wwwroot/sw.js` — cache v2، statics cache-first، pages network-first، **استثناء `/Account/`**
- `wwwroot/offline.html`
- `Program.cs` — `UseForwardedHeaders`
- `appsettings.Production.json` — قالب

### Phase 10 — الاختبارات
```bash
dotnet test tests/Coshkat.Tests/Coshkat.Tests.csproj
```
- `ReceiptMessageBuilderTests` (6 اختبارات)
- `ReceiptNumberGeneratorTests` (4 اختبارات: يبدأ 0001، زيادة يومية لكل موقع، استقلال المواقع، إعادة الضبط في يوم جديد)
- **النتيجة:** 11/11 ✅

---

## 7. أوامر التشغيل

### التطوير
```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run \
  --project src/Coshkat.Web \
  --no-launch-profile \
  --urls http://localhost:5050
```

افتح: http://localhost:5050 — سجل الدخول بـ `admin@coshkat.local` / `Admin@123456`.

### الاختبارات
```bash
dotnet test tests/Coshkat.Tests/Coshkat.Tests.csproj
```

### إعادة المهاجرات
```bash
dotnet ef migrations add <Name> --project src/Coshkat.Infrastructure --startup-project src/Coshkat.Web
dotnet ef database update        --project src/Coshkat.Infrastructure --startup-project src/Coshkat.Web
```

---

## 8. مشاكل معروفة + حلولها

| المشكلة | الحل |
|---|---|
| `ConnectionString property has not been initialized` | تم الإقلاع بـ Production دون connection string. شغّل بـ `ASPNETCORE_ENVIRONMENT=Development` أو عرّف Production CS. |
| كلمة المرور تختفي أثناء الكتابة في Chrome | SW كان يعترض `/Account/`. تأكد من وجود `if (url.pathname.startsWith('/Account/')) return;` في `sw.js` + `dir="ltr"` على حقول الدخول + بدون `input-group`. |
| "بيانات غير صحيحة" رغم صحة كلمة المرور | `DbSeeder` يعيد ضبط كلمة المرور للإداري عند كل إقلاع — تحقق أن الحقل `IsActive=true` واللوك أوت مصفر. |
| RZ1031 في Razor عند `@()` داخل tag helper | استخدم `@if` لتبديل العنصر كاملاً بدلاً من سمة شرطية. |
| تحذير `Location` global query filter | تجاهله أو اجعل navigation اختيارية. غير مؤثر. |

---

## 9. ملفات رئيسية للرجوع السريع

- `src/Coshkat.Web/Program.cs` — DI، Identity، Policies، Seeder، SW
- `src/Coshkat.Infrastructure/Persistence/AppDbContext.cs` — الفلاتر العامة
- `src/Coshkat.Infrastructure/Persistence/Seed/DbSeeder.cs` — البيانات الأولية + إعادة ضبط الإداري
- `src/Coshkat.Web/Services/ReceiptNumberGenerator.cs` — صيغة الفواتير
- `src/Coshkat.Web/Services/WhatsApp/UltraMsgWhatsAppService.cs` — إرسال واتساب
- `src/Coshkat.Web/Controllers/DonationsController.cs` — منطق التبرع
- `src/Coshkat.Web/Controllers/DailyClosingsController.cs` — التقفيل
- `src/Coshkat.Web/Controllers/ReportsController.cs` — التقارير
- `src/Coshkat.Web/wwwroot/sw.js` — Service Worker

---

## 10. صيغة رقم الفاتورة

`LOC{locationId:D2}-{yyyyMMdd}-{seq:D4}`

مثال: `LOC01-20260412-0001` — مستقل لكل موقع، يُصفّر يومياً، آمن من التزامن عبر `SemaphoreSlim`.

---

**آخر تحديث:** 2026-04-12
