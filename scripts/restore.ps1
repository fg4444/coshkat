<#
  استعادة نسخة Coshkat على السيرفر (نفس طريقة نظام المبيعات).
    .\scripts\restore.ps1 -BackupDir "D:\backups\CoshkatDb-20261213-120000"
  لو القاعدة موجودة مسبقاً على السيرفر، أضف -Replace (يستبدلها بالكامل).
#>
param(
    [Parameter(Mandatory = $true)][string]$BackupDir,
    [string]$Server = ".\SQLEXPRESS01",
    [string]$Database = "CoshkatDb",
    [switch]$Replace
)
$ErrorActionPreference = "Stop"
$cs = "Server=$Server;Database=master;Integrated Security=True;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection $cs
$conn.Open()
try {
    $cmd = $conn.CreateCommand()
    $cmd.CommandTimeout = 0
    $cmd.CommandText = "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(4000))"
    $dataDir = [string]$cmd.ExecuteScalar()
    $bak = Join-Path ([IO.Path]::GetFullPath($BackupDir)) "database.bak"

    $cmd.CommandText = "RESTORE FILELISTONLY FROM DISK = N'$bak'"
    $r = $cmd.ExecuteReader(); $moves = @()
    while ($r.Read()) {
        $logical = $r.GetString(0); $type = $r.GetString(2)
        $ext = if ($type -eq "L") { "_log.ldf" } else { ".mdf" }
        $moves += "MOVE N'$logical' TO N'$(Join-Path $dataDir ($Database + $ext))'"
    }
    $r.Close()
    $options = @($moves) + "CHECKSUM" + "RECOVERY"
    if ($Replace) { $options += "REPLACE" }
    $cmd.CommandText = "RESTORE DATABASE [$Database] FROM DISK = N'$bak' WITH $($options -join ', ')"
    [void]$cmd.ExecuteNonQuery()
} finally { $conn.Close() }
Write-Output "تمت الاستعادة إلى $Database"
