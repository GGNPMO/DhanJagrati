<#
.SYNOPSIS
  Hosts Dhan Jagrati from this PC and publishes it on the internet through a Cloudflare Tunnel.

.DESCRIPTION
  1. Builds the React UI and copies it into the API (one site, one port).
  2. Publishes the API in Release and starts it in Production mode on http://localhost:<Port>
     (in its own window, using the connection string from src\DhanJagrati.Api\appsettings.json
     or the ConnectionStrings__DhanJagrati environment variable).
  3. Starts cloudflared: a quick tunnel (random https://*.trycloudflare.com address) or, with
     -TunnelName, your named tunnel on your own domain.

  Stop: close the cloudflared window (Ctrl+C) and the API window.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy\host-local.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy\host-local.ps1 -SkipBuild -TunnelName dhanjagrati
#>
param(
    [int]$Port = 5072,
    [switch]$SkipBuild,
    [string]$TunnelName
)

$ErrorActionPreference = 'Stop'

# Windows PowerShell 5.1 turns anything a native program writes to stderr (warnings included) into a
# terminating error when ErrorActionPreference is 'Stop'. Run native tools with 'Continue' and judge
# them by their exit code instead.
function Invoke-Native([string]$What, [scriptblock]$Command) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command 2>&1 | ForEach-Object { Write-Host "$_" } }
    finally { $ErrorActionPreference = $previous }
    if ($LASTEXITCODE) { throw "$What failed (exit code $LASTEXITCODE)." }
}

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$web = Join-Path $root 'src\DhanJagrati.Web'
$apiProject = Join-Path $root 'src\DhanJagrati.Api'
$out = Join-Path $root 'publish\live'
$data = Join-Path $apiProject 'App_Data'   # member photos + sign-in keys (same folder as development)

$cloudflared = (Get-Command cloudflared -ErrorAction SilentlyContinue).Source
if (-not $cloudflared) { $cloudflared = 'C:\Program Files (x86)\cloudflared\cloudflared.exe' }
if (-not (Test-Path $cloudflared)) { throw 'cloudflared not found. Install it with: winget install --id Cloudflare.cloudflared' }

if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port is already in use (is the development API still running? stop it with Ctrl+C), or pass -Port <other>."
}

if (-not $SkipBuild) {
    Write-Host '==> Building the web UI' -ForegroundColor Cyan
    Push-Location $web
    try {
        if (-not (Test-Path 'node_modules')) { Invoke-Native 'npm ci' { npm ci } }
        Invoke-Native 'Web build' { npm run build }
    } finally { Pop-Location }

    Write-Host '==> Copying the UI into the API (wwwroot)' -ForegroundColor Cyan
    robocopy (Join-Path $web 'dist') (Join-Path $apiProject 'wwwroot') /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw 'Copying dist to wwwroot failed' }

    Write-Host '==> Publishing the API (Release)' -ForegroundColor Cyan
    Invoke-Native 'API publish' { dotnet publish (Join-Path $apiProject 'DhanJagrati.Api.csproj') --configuration Release --output $out }
}

Write-Host "==> Starting the application on http://localhost:$Port (Production)" -ForegroundColor Cyan
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = "http://localhost:$Port"
$env:App__UploadPath = Join-Path $data 'uploads'
$env:App__KeysPath = Join-Path $data 'keys'
$api = Start-Process dotnet -ArgumentList "`"$(Join-Path $out 'DhanJagrati.Api.dll')`"" -WorkingDirectory $out -PassThru

$healthy = $false
for ($i = 0; $i -lt 60 -and -not $api.HasExited; $i++) {
    try {
        $health = Invoke-RestMethod "http://localhost:$Port/api/health" -TimeoutSec 3
        if ($health.database) { $healthy = $true; break }
    } catch { Start-Sleep -Seconds 1 }
}
if (-not $healthy) { throw 'The application did not become healthy (database not reachable?). Check the API window for errors.' }
Write-Host "    Application is up: http://localhost:$Port" -ForegroundColor Green

Write-Host '==> Opening the Cloudflare tunnel (Ctrl+C here to stop publishing)' -ForegroundColor Cyan
# cloudflared writes all of its log lines (even INFO) to stderr: show them as plain text instead of
# letting PowerShell treat them as errors, and highlight the public address when it appears.
$ErrorActionPreference = 'Continue'
$tunnelArgs = if ($TunnelName) { @('tunnel', 'run', $TunnelName) } else { @('tunnel', '--url', "http://localhost:$Port") }
& $cloudflared @tunnelArgs 2>&1 | ForEach-Object {
    $line = "$_"
    if ($line -match '(https://[a-z0-9-]+\.trycloudflare\.com)') {
        Write-Host ''
        Write-Host "    PUBLIC ADDRESS:  $($Matches[1])" -ForegroundColor Green
        Write-Host '    Open it in any browser. Keep this window open; Ctrl+C stops publishing.' -ForegroundColor Green
        Write-Host ''
    } else {
        Write-Host $line -ForegroundColor DarkGray
    }
}
