<#
  نسخة احتياطية لقاعدة Coshkat (نفس طريقة نظام المبيعات).
  الاستخدام:
    .\scripts\backup.ps1 -OutDir "C:\Users\Public\coshkat-backups"
  خدمة SQL Server هي اللي تكتب الملف، فاختر مجلد تقدر تكتب فيه (مثل C:\Users\Public).
#>
param(
    [string]$Server = ".\SQLEXPRESS01",
    [string]$Database = "CoshkatDb",
    [Parameter(Mandatory = $true)][string]$OutDir
)
$ErrorActionPreference = "Stop"
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$target = Join-Path $OutDir "$Database-$stamp"
New-Item -ItemType Directory -Force $target | Out-Null

$cs = "Server=$Server;Database=master;Integrated Security=True;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection $cs
$conn.Open()
try {
    $cmd = $conn.CreateCommand()
    $cmd.CommandTimeout = 0
    $bak = Join-Path ([IO.Path]::GetFullPath($target)) "database.bak"
    $cmd.CommandText = "BACKUP DATABASE [$Database] TO DISK = N'$bak' WITH COPY_ONLY, CHECKSUM, INIT"
    [void]$cmd.ExecuteNonQuery()
    $cmd.CommandText = "RESTORE VERIFYONLY FROM DISK = N'$bak' WITH CHECKSUM"
    [void]$cmd.ExecuteNonQuery()
} finally { $conn.Close() }

Write-Output "تمت النسخة: $target"
