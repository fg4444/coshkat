# نشر Coshkat على سيرفر Azure (Ubuntu)

الوضع الحالي (تم التحقق 2026-12-13):
- الخدمة `coshkat` تشغّل السورس مباشرة بـ `dotnet run` من `/home/azureuser/coshkat/coshkat` على `127.0.0.1:5000`.
- Nginx يوجّه `internal.beralbosor.sa` إليها.
- الإعدادات في `src/Coshkat.Web/appsettings.Production.json` على السيرفر (غير موجود في Git).

الهدف: نفس طريقة نظام المبيعات الخيري، أي نسخة منشورة (publish) في `/var/www/coshkat` والخدمة تشغّل الـ dll مباشرة.

> كل الأوامر التالية تُنفَّذ على السيرفر بعد الدخول بـ:
> `ssh -i C:\myProjects\beralbosor-server_key.pem azureuser@20.203.9.69`

## 1) نسخة احتياطية قبل أي شي
```bash
STAMP=$(date +%F_%H%M)
mkdir -p ~/backups/coshkat
/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C \
  -Q "BACKUP DATABASE [CoshkatDb] TO DISK = N'/var/opt/mssql/backup/CoshkatDb_$STAMP.bak' WITH COPY_ONLY, CHECKSUM, INIT"
sudo mv /var/opt/mssql/backup/CoshkatDb_$STAMP.bak ~/backups/coshkat/
sudo chown azureuser: ~/backups/coshkat/CoshkatDb_$STAMP.bak
sudo cp /etc/systemd/system/coshkat.service ~/backups/coshkat/coshkat.service.$STAMP
```
(يطلب كلمة مرور `sa`.)

## 2) سحب الكود وبناء النسخة المنشورة
```bash
cd ~/coshkat/coshkat
git pull
~/.dotnet/dotnet publish src/Coshkat.Web/Coshkat.Web.csproj -c Release -o ~/coshkat-build
cp src/Coshkat.Web/appsettings.Production.json ~/coshkat-build/
rm -f ~/coshkat-build/appsettings.Development.json
```

**مهم مع الكود الجديد:** الإصدار الجديد ما يطبّق الـ Migrations في الإنتاج إلا إذا كان في `appsettings.Production.json`:
```json
"Database": { "RunSetupOnStartup": true }
```
أضفها قبل التشغيل، وإلا التطبيق يشتغل على مخطط قاعدة قديم.

## 3) تبديل الملفات
```bash
sudo systemctl stop coshkat
sudo rm -rf /var/www/coshkat-previous
[ -d /var/www/coshkat ] && sudo mv /var/www/coshkat /var/www/coshkat-previous
sudo mv ~/coshkat-build /var/www/coshkat
sudo mkdir -p /var/www/coshkat/logs
sudo chown -R azureuser: /var/www/coshkat
```

## 4) تعديل الخدمة (مرة وحدة فقط)
```bash
sudo systemctl edit --full coshkat
```
غيّر السطرين إلى:
```
WorkingDirectory=/var/www/coshkat
ExecStart=/home/azureuser/.dotnet/dotnet /var/www/coshkat/Coshkat.Web.dll --urls http://127.0.0.1:5000
```
واترك بقية الأسطر (`Environment=ASPNETCORE_ENVIRONMENT=Production` وغيرها) كما هي.

## 5) التشغيل والتحقق
```bash
sudo systemctl daemon-reload
sudo systemctl start coshkat
sleep 5
systemctl is-active coshkat
curl -s -o /dev/null -w "%{http_code}\n" http://127.0.0.1:5000/Account/Login
journalctl -u coshkat -n 30 --no-pager
```
المتوقع: `active` و `200`. بعدها افتح `https://internal.beralbosor.sa` وسجّل دخول.

## الرجوع للنسخة السابقة لو صار خطأ
```bash
sudo systemctl stop coshkat
sudo rm -rf /var/www/coshkat && sudo mv /var/www/coshkat-previous /var/www/coshkat
sudo systemctl start coshkat
```
ولو المشكلة في القاعدة: استعد ملف الـ `.bak` من `~/backups/coshkat/`.

## التحديثات لاحقاً
الخطوات 1 و2 و3 و5 فقط (الخدمة ما تحتاج تعديل مرة ثانية).
