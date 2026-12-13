param([switch]$Publish)
$ErrorActionPreference = 'Stop'
$workspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$output = Join-Path $workspace '.local/server'
$logs = Join-Path $workspace 'logs'
if ($Publish) {
    dotnet publish (Join-Path $workspace 'src/Coshkat.Web/Coshkat.Web.csproj') -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=9.0.22 -o $output
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
}
if (-not (Test-Path -LiteralPath (Join-Path $output 'Coshkat.Web.dll'))) { throw 'Run with -Publish first.' }
if (Get-NetTCPConnection -State Listen -LocalPort 5211 -ErrorAction SilentlyContinue) { throw 'Port 5211 is already occupied.' }
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousUrls = $env:ASPNETCORE_URLS
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = 'http://127.0.0.1:5211'
    $hostPath = (Get-Command dotnet).Source
    $process = Start-Process -FilePath $hostPath -ArgumentList ('"' + (Join-Path $output 'Coshkat.Web.dll') + '"') -WorkingDirectory $output -WindowStyle Hidden -RedirectStandardOutput (Join-Path $logs 'hardened-server.stdout.log') -RedirectStandardError (Join-Path $logs 'hardened-server.stderr.log') -PassThru
    Write-Output "Started PID $($process.Id): http://localhost:5211"
} finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $env:ASPNETCORE_URLS = $previousUrls
}
