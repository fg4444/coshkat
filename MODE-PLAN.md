# MODE PLAN — نظام استقبال التبرعات (Coshkat)

> **التاريخ:** 2026-04-12
> **النوع:** تطبيق ويب سحابي متجاوب (Responsive + PWA) — ASP.NET Core MVC (.NET 9)
> **النشر:** **سحابي من اليوم الأول** — يعمل من أي مكان وعلى الجوال والكمبيوتر.
> **قاعدة البيانات:** SQL Server (LocalDB للتطوير، Cloud SQL للإنتاج).
> **اللغة الأساسية:** عربي (RTL) — قابل للتوسعة للإنجليزية لاحقاً
> **الجاهزية للبيع:** النظام مصمّم Multi-Tenant Ready ليُباع لجمعيات متعددة مستقبلاً.

---

## 1) نظرة عامة على النظام

نظام لإدارة استقبال التبرعات في **مواقع متعددة**، حيث يتم استلام التبرعات لـ**مشاريع خيرية متغيرة** عبر **موظفين مختصين** في كل موقع. يدعم النظام طباعة سندات القبض، إرسال إيصالات عبر واتساب، تقارير تفصيلية، وإغلاق يومي اختياري للنقدية.

### الأهداف الرئيسية
1. تسجيل التبرعات بسرعة ودقة في كل موقع.
2. تتبع المشاريع وحالة تمويلها.
3. إصدار سندات قبض رسمية ومرسلة للمتبرع.
4. تقارير شاملة لاتخاذ القرار.
5. ضبط الصلاحيات حسب الدور والموقع.

---

## 2) الأدوار والصلاحيات (Roles)

| الدور | الصلاحيات |
|------|-----------|
| **Admin** | إدارة كاملة: المواقع، المشاريع، المستخدمين، الإعدادات، كل التقارير، اعتماد الإغلاقات. |
| **Supervisor** | الإشراف على عدة مواقع، عرض تقاريرها، اعتماد الإغلاقات اليومية. |
| **Employee** | تسجيل التبرعات في موقعه، طباعة السندات، عرض إغلاقاته الخاصة فقط. |

> الموظف لا يرى بيانات موقع غير موقعه. الموقع الواحد قد يحتوي على **أكثر من موظف**.

---

## 3) الكيانات (Entities / Domain Model)

### 3.1 Tenant *(للجاهزية المستقبلية للبيع)*
- `Id`, `Name`, `Code`, `IsActive`, `CreatedAt`
- كل الكيانات الأخرى مرتبطة بـ `TenantId` (Filter عبر EF Global Query Filter).

### 3.2 User (يعتمد على ASP.NET Identity)
- `Id`, `FullName`, `Email`, `PhoneNumber`, `Role`, `LocationId?`, `IsActive`, `TenantId`

### 3.3 Location (موقع)
- `Id`, `Name`, `Address`, `City`, `Phone`, `IsActive`, `TenantId`
- علاقة: `Location 1—N Users (Employees)`

### 3.4 ProjectCategory (تصنيف مشروع)
- `Id`, `Name`, `Icon`, `TenantId`
- أمثلة: إفطار صائم، كفالة يتيم، بناء مسجد، إغاثة طارئة.

### 3.5 Project (مشروع)
- `Id`, `Name`, `Description`, `CategoryId`, `StartDate`, `EndDate?`, `TargetAmount?`
- `AutoCloseOnTarget` (bool) — **خيار: إغلاق تلقائي عند بلوغ المستهدف أم استمرار الاستقبال حتى الإيقاف اليدوي**
- `Status` enum: `Active`, `Paused`, `Closed`
- `IsAvailableInAllLocations` (bool) — لو false ترتبط بقائمة `ProjectLocations`
- `TenantId`

### 3.6 ProjectLocation (M-N للربط الانتقائي)
- `ProjectId`, `LocationId`

### 3.7 Donor (متبرع — اختياري)
- `Id`, `FullName?`, `PhoneNumber?`, `NationalId?`, `Email?`, `Notes?`, `TenantId`
- التبرعات المجهولة مسموحة (بدون متبرع).

### 3.8 Donation (تبرع) ⭐
- `Id`, `ReceiptNumber` (تسلسلي تلقائي), `Date`
- `DonorId?`, `DonorPhoneSnapshot` (يُسأل دوماً لإرسال الإيصال عبر واتساب)
- `ProjectId`, `LocationId`, `EmployeeId` (من سجّل)
- `Amount`, `Currency`, `PaymentType` enum: `Cash`, `POS`, `BankTransfer`, `InKind`
- `InKindDescription?` (لو عيني)
- `Notes?`, `ReceiptSentViaWhatsApp` (bool), `WhatsAppSentAt?`
- `DailyClosingId?` (لو الإغلاق اليومي مفعّل)
- `TenantId`

### 3.9 DailyClosing (إغلاق يومي — اختياري)
- `Id`, `EmployeeId`, `LocationId`, `Date`
- `TotalCash`, `TotalPOS`, `TotalBankTransfer`, `TotalInKindCount`, `GrandTotal`
- `Status` enum: `Draft`, `Submitted`, `Approved`, `Rejected`
- `SubmittedAt`, `ApprovedById?`, `ApprovedAt?`, `RejectionReason?`
- `TenantId`

### 3.10 SystemSettings (إعدادات عامة)
- `EnableDailyClosing` (bool) — **تفعيل/تعطيل ميزة الإغلاق اليومي**
- `WhatsAppApiProvider`, `WhatsAppApiKey`, `WhatsAppApiUrl`
- `OrganizationName`, `OrganizationLogo`, `ReceiptHeader`, `ReceiptFooter`
- `DefaultCurrency`
- `TenantId`

### 3.11 AuditLog (سجل تدقيق)
- `Id`, `UserId`, `Action`, `EntityName`, `EntityId`, `OldValue`, `NewValue`, `Timestamp`, `IpAddress`

---

## 4) الحزمة التقنية (Tech Stack)

| الطبقة | التقنية | السبب |
|-------|---------|------|
| Framework | **ASP.NET Core MVC 9** (.NET 9) | أحدث إصدار، أداء عالي، LTS قريب |
| ORM | **Entity Framework Core 9** (Code First + Migrations) | إدارة مرنة للسكيما |
| Database | **SQL Server LocalDB** (تطوير) / **Azure SQL** أو **MonsterASP SQL** (إنتاج) | يدعم النشر السحابي |
| Hosting | **Azure App Service** أو **MonsterASP.NET** (الأرخص لـ .NET 9) | يعمل من أي مكان 24/7 |
| File Storage | **Azure Blob Storage** أو مجلد على السيرفر السحابي | لرفع الشعارات وصور المشاريع |
| PWA | **Service Worker + Manifest** | يعمل كأيقونة على شاشة الجوال |
| CDN/Security | **Cloudflare** (مجاني) | حماية + SSL + سرعة |
| Authentication | **ASP.NET Core Identity** | جاهز ومتكامل |
| Authorization | **Policy-Based + Role-Based** | مرونة في الصلاحيات |
| UI | **Bootstrap 5 RTL** + **AdminLTE** أو **Tabler** | احترافي وعربي |
| Tables | **DataTables.net** + Server-Side Processing | جداول قوية للبيانات الكبيرة |
| Charts | **Chart.js** أو **ApexCharts** | رسومات تفاعلية للداشبورد |
| Forms | **jQuery Validation** + **Select2** + **Flatpickr (Arabic)** | تجربة إدخال سلسة |
| PDF (السندات) | **QuestPDF** (مجاني للاستخدام التجاري المحدود) أو **iText 8** | توليد سندات PDF عربية |
| Excel Export | **ClosedXML** | تصدير التقارير |
| WhatsApp | **WhatsApp Cloud API** (Meta) أو **Twilio WhatsApp** أو **UltraMsg** | إرسال الإيصالات |
| Background Jobs | **Hangfire** | جدولة إرسال واتساب وإغلاقات |
| Logging | **Serilog** + File/SQL Sink | تتبع الأخطاء |
| Mapping | **Mapster** أو **AutoMapper** | DTO ↔ Entity |
| Validation | **FluentValidation** | قواعد تحقق نظيفة |
| Localization | **IStringLocalizer** + Resource Files (.resx) | عربي/إنجليزي |
| Testing | **xUnit** + **Moq** + **FluentAssertions** | اختبارات الوحدة |

### حزم NuGet الرئيسية
```
Microsoft.EntityFrameworkCore.SqlServer
Microsoft.EntityFrameworkCore.Tools
Microsoft.AspNetCore.Identity.EntityFrameworkCore
QuestPDF
ClosedXML
Hangfire.AspNetCore
Hangfire.SqlServer
Serilog.AspNetCore
Serilog.Sinks.File
FluentValidation.AspNetCore
Mapster
```

---

## 5) معمارية المشروع (Project Architecture)

نمط **Clean Architecture مبسّط** (3 طبقات) ليبقى النظام قابلاً للصيانة والبيع:

```
Coshkat.sln
├── src/
│   ├── Coshkat.Domain/           ← Entities, Enums, Interfaces
│   ├── Coshkat.Application/      ← Services, DTOs, Validators, Business Logic
│   ├── Coshkat.Infrastructure/   ← EF DbContext, Repositories, WhatsApp, PDF
│   └── Coshkat.Web/              ← MVC Controllers, Views, wwwroot
└── tests/
    └── Coshkat.Tests/
```

### المجلدات داخل Coshkat.Web
```
Areas/
  ├── Admin/         ← لوحة تحكم المدير
  ├── Supervisor/    ← لوحة المشرف
  └── Employee/      ← شاشات الموظف
Controllers/
Views/
  Shared/_Layout.cshtml    ← RTL + Bootstrap 5
wwwroot/
  css/  js/  lib/  uploads/
```

---

## 6) الشاشات الأساسية (Screens / Use Cases)

### 6.1 المصادقة
- تسجيل الدخول
- نسيت كلمة المرور
- تغيير كلمة المرور

### 6.2 لوحة Admin
- **Dashboard:** إجماليات اليوم/الشهر، أعلى المشاريع، أعلى المواقع، رسومات بيانية.
- **إدارة المواقع:** CRUD + ربط الموظفين.
- **إدارة المشاريع:** CRUD + رفع صورة + ضبط `AutoCloseOnTarget` + تخصيص للمواقع.
- **إدارة تصنيفات المشاريع:** CRUD.
- **إدارة المستخدمين:** CRUD + إسناد الدور والموقع.
- **المتبرعون:** قائمة، بحث، كشف حساب لكل متبرع.
- **الإعدادات العامة:** بيانات المنظمة، الشعار، تفعيل/تعطيل الإغلاق اليومي، إعدادات واتساب.
- **سجل التدقيق:** عرض كل العمليات.

### 6.3 لوحة Employee
- **شاشة تسجيل تبرع جديد** (الشاشة الأهم — مصممة للسرعة):
  - بحث/إضافة متبرع برقم الجوال (إجباري لإرسال الإيصال).
  - اختيار المشروع (يعرض المشاريع النشطة المتاحة في موقعه فقط).
  - إدخال المبلغ + نوع الدفع.
  - زر "حفظ وطباعة سند" + إرسال واتساب تلقائي.
- **تبرعاتي اليوم:** قائمة بما سجّله مع إجمالي.
- **إغلاق اليوم** (إن كان مفعلاً): زر تقديم إغلاق + طباعة.

### 6.4 لوحة Supervisor
- عرض تبرعات المواقع المسؤول عنها.
- اعتماد/رفض الإغلاقات اليومية المقدّمة.
- التقارير على مستوى مواقعه.

### 6.5 التقارير (متاحة بصلاحيات)
1. **تقرير تبرعات يومي/شهري/فترة مخصصة** — مع فلاتر (موقع، مشروع، موظف، نوع دفع).
2. **تقرير حسب المشروع** — مع نسبة الإنجاز من المستهدف ورسم بياني.
3. **تقرير حسب الموقع**.
4. **تقرير حسب الموظف** ⭐ (لأن الموقع قد يحوي عدة موظفين).
5. **كشف حساب متبرع**.
6. **تقرير الإغلاقات اليومية** (إن كان مفعلاً).
7. تصدير كل تقرير إلى **PDF** و **Excel**.

---

## 7) تكامل واتساب (WhatsApp Receipts)

### الخيارات (يختار العميل من الإعدادات)
1. **WhatsApp Cloud API** (Meta المباشر) — مجاني نسبياً، يتطلب رقم Business.
2. **Twilio WhatsApp** — موثوق، مدفوع.
3. **UltraMsg** — أرخص وأبسط للاستخدام في السعودية/الخليج.

### آلية العمل
1. عند حفظ التبرع → توليد سند PDF.
2. رفعه على مسار مؤقت أو تحويله Base64.
3. إرسال رسالة واتساب للرقم تحوي:
   - شكر للمتبرع باسمه.
   - رقم السند، المبلغ، المشروع، التاريخ.
   - رابط/مرفق PDF.
4. تحديث `ReceiptSentViaWhatsApp = true` و `WhatsAppSentAt`.
5. في حال الفشل → إعادة المحاولة عبر **Hangfire** (3 مرات بفواصل زمنية).

---

## 8) الجاهزية للبيع المستقبلي

| الميزة | كيف نبنيها من الآن |
|-------|---------------------|
| **Multi-Tenant** | حقل `TenantId` في كل جدول + EF Global Query Filter |
| **Branding قابل للتخصيص** | شعار، اسم، ألوان من إعدادات المنظمة |
| **تعدد العملات** | حقل `Currency` في `Donation` و `SystemSettings.DefaultCurrency` |
| **تعدد اللغات** | استخدام `IStringLocalizer` من اليوم الأول |
| **License Key (مستقبلاً)** | جدول `License` بفترة صلاحية + تحقق عند الإقلاع |
| **سهولة النشر** | سكربت Setup.exe + إنشاء قاعدة بيانات تلقائياً عبر `Database.Migrate()` |
| **نسخ احتياطي** | شاشة Backup/Restore تستخدم `BACKUP DATABASE` |
| **أداء** | Indexing على الحقول الرئيسية (`Date`, `LocationId`, `ProjectId`) |

---

## 9) الأمان (Security)

- **ASP.NET Core Identity** مع كلمات مرور Hashed (PBKDF2).
- **Anti-Forgery Tokens** على كل الـ Forms.
- **HTTPS Enforced** في الإنتاج.
- **Role + Policy Authorization** على كل Action.
- **Filter حسب الموقع:** الموظف لا يستطيع جلب بيانات خارج موقعه (تحقق على الـ Server).
- **Audit Log** لكل عملية حساسة (إنشاء/تعديل/حذف تبرع، اعتماد إغلاق).
- **Rate Limiting** على شاشة تسجيل الدخول.
- **حماية حقول الجوال** من الإدخال الخاطئ (Validation E.164).

---

## 10) خطة التنفيذ المرحلية (Phases)

### **Phase 0 — التحضير والإعداد** *(يوم واحد)*
- إنشاء Solution وطبقاتها.
- ضبط Git و .gitignore.
- تثبيت الحزم الأساسية.
- إعداد Serilog و appsettings.

### **Phase 1 — البنية التحتية وقاعدة البيانات** *(2-3 أيام)*
- تعريف كل الـ Entities.
- إنشاء `AppDbContext` + Configurations.
- إعداد ASP.NET Identity.
- أول Migration + Seed Data (Admin افتراضي + تصنيفات).
- إعداد Multi-Tenant Filter.

### **Phase 2 — المصادقة والصلاحيات** *(2 أيام)*
- شاشات تسجيل الدخول.
- إدارة المستخدمين والأدوار.
- Authorization Policies.
- Layouts عربية RTL.

### **Phase 3 — إدارة المواقع والمشاريع** *(3 أيام)*
- CRUD المواقع.
- CRUD تصنيفات المشاريع.
- CRUD المشاريع مع `AutoCloseOnTarget` والربط بالمواقع.
- شاشة إدارة المتبرعين.

### **Phase 4 — تسجيل التبرعات (القلب)** *(4-5 أيام)* ⭐
- شاشة تسجيل التبرع المُحسّنة للسرعة.
- توليد رقم السند التلقائي.
- منطق التحقق (المشروع نشط، لم يبلغ المستهدف لو AutoClose، إلخ).
- شاشة "تبرعاتي اليوم".
- توليد سند PDF عبر QuestPDF.

### **Phase 5 — تكامل واتساب** *(3 أيام)*
- Service مجرّد `IWhatsAppService` مع Provider Pattern.
- Implementation لـ UltraMsg (الأبسط للبداية).
- Hangfire Job للإرسال + إعادة المحاولة.
- شاشة إعدادات الواتساب.

### **Phase 6 — الإغلاق اليومي** *(2-3 أيام)*
- Toggle في الإعدادات.
- شاشة تقديم الإغلاق للموظف.
- شاشة اعتماد الإغلاق للمشرف.
- تقرير الإغلاقات.

### **Phase 7 — التقارير والداشبورد** *(4-5 أيام)*
- Dashboard للمدير مع Chart.js.
- التقارير السبعة الأساسية.
- تصدير PDF و Excel لكل تقرير.
- فلاتر متقدمة (تواريخ، موقع، موظف، مشروع، نوع دفع).

### **Phase 8 — التدقيق والسجلات والإعدادات** *(2 أيام)*
- AuditLog Middleware.
- شاشة عرض السجلات.
- شاشة الإعدادات العامة.
- رفع شعار المنظمة.

### **Phase 9 — النشر السحابي والـ PWA** *(4 أيام)*
- إعداد **Azure App Service** أو **MonsterASP.NET**.
- ترحيل قاعدة البيانات من LocalDB إلى **Azure SQL / Cloud SQL**.
- ضبط **Connection Strings** في `appsettings.Production.json` + Environment Variables.
- ربط **Domain مخصص** + شهادة **SSL** عبر Cloudflare.
- إضافة **PWA Manifest + Service Worker** ليعمل كأيقونة على الجوال.
- إعداد **CI/CD** عبر GitHub Actions للنشر التلقائي.
- نسخ احتياطي تلقائي يومي لقاعدة البيانات.
- اختبار الوصول من عدة أجهزة وأماكن.

### **Phase 10 — الاختبار والتسليم** *(3-4 أيام)*
- اختبارات الوحدة للمنطق الحرج.
- اختبار يدوي شامل (UAT).
- إصلاح الملاحظات.
- تسليم نهائي.

> **الإجمالي التقديري:** **30–35 يوم عمل** (حسب التفرغ والتعقيد الفعلي).

---

## 11) المخاطر والحلول

| المخاطرة | الحل |
|---------|------|
| تكلفة WhatsApp Cloud API | البدء بـ UltraMsg أو السماح بإرسال يدوي كـ Fallback |
| أخطاء الإدخال (مبالغ خاطئة) | شاشة تأكيد قبل الحفظ + إمكانية إلغاء (مع AuditLog) |
| فقدان البيانات | نسخ احتياطي يومي تلقائي عبر Hangfire |
| الموظف يسجل في موقع غير موقعه | فلترة Server-Side صارمة |
| بطء التقارير مع البيانات الكبيرة | Indexing + Pagination + Server-Side DataTables |
| تعدد المنظمات مستقبلاً | Multi-Tenant جاهز من البداية |

---

## 12) الخطوات التالية

1. ✅ **مراجعتك واعتمادك لهذه الخطة.**
2. بعد الموافقة، أبدأ بـ **Phase 0 + Phase 1** (إنشاء Solution + قاعدة البيانات).
3. بعد كل Phase نراجع النتيجة معاً قبل الانتقال للذي يليه.

---

## 13) أسئلة مفتوحة (اختيارية — يمكن حسمها لاحقاً)

- هل لديك حساب WhatsApp Business جاهز، أم نختار UltraMsg مؤقتاً؟
- هل تحتاج تطبيق Mobile للموظف لاحقاً (Flutter / .NET MAUI)؟
- هل تحتاج لوحة ويب عامة للمتبرع يستعرض فيها تبرعاته السابقة؟

---

**تم إعداد الخطة في:** `c:\myProjects\coshkat\MODE-PLAN.md`
**جاهز للتحميل والمراجعة.**
