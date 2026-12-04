<#
.SYNOPSIS
  Builds a release package of Dhan Jagrati: API, web UI and database scripts.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy\publish.ps1
  # output: publish\api, publish\web, publish\db
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\publish')
)

$ErrorActionPreference = 'Stop'

# Native tools (npm, dotnet) may write warnings to stderr; judge them by exit code, not by stderr output
# (Windows PowerShell 5.1 would otherwise stop on the first warning line).
function Invoke-Native([string]$What, [scriptblock]$Command) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command 2>&1 | ForEach-Object { Write-Host "$_" } }
    finally { $ErrorActionPreference = $previous }
    if ($LASTEXITCODE) { throw "$What failed (exit code $LASTEXITCODE)." }
}

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$Output = [IO.Path]::GetFullPath($Output)

Write-Host "==> Cleaning $Output"
if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }
New-Item -ItemType Directory -Force -Path $Output | Out-Null

Write-Host '==> Unit tests'
Invoke-Native 'Unit tests' { dotnet test (Join-Path $root 'tests\DhanJagrati.Domain.Tests') --configuration Release }
Invoke-Native 'Application tests' { dotnet test (Join-Path $root 'tests\DhanJagrati.Application.Tests') --configuration Release }

Write-Host '==> Publishing API'
Invoke-Native 'API publish' { dotnet publish (Join-Path $root 'src\DhanJagrati.Api\DhanJagrati.Api.csproj') --configuration Release --output (Join-Path $Output 'api') }
# Never ship a developer connection string: production reads ConnectionStrings__DhanJagrati from the environment.
$settings = Join-Path $Output 'api\appsettings.json'
$json = Get-Content $settings -Raw | ConvertFrom-Json
if ($json.PSObject.Properties.Name -contains 'ConnectionStrings') { $json.PSObject.Properties.Remove('ConnectionStrings') }
$json | ConvertTo-Json -Depth 10 | Set-Content $settings -Encoding utf8
Remove-Item (Join-Path $Output 'api\appsettings.Development.json') -ErrorAction SilentlyContinue

Write-Host '==> Building web UI'
Push-Location (Join-Path $root 'src\DhanJagrati.Web')
try {
    Invoke-Native 'npm ci' { npm ci }
    Invoke-Native 'Web build' { npm run build }
} finally { Pop-Location }
Copy-Item (Join-Path $root 'src\DhanJagrati.Web\dist') (Join-Path $Output 'web') -Recurse

Write-Host '==> Database scripts'
New-Item -ItemType Directory -Force -Path (Join-Path $Output 'db\patches') | Out-Null
Copy-Item (Join-Path $root 'scheema\dhanjagrati.sql') (Join-Path $Output 'db')
Copy-Item (Join-Path $root 'scheema\dhanjagrati_patches\*.sql') (Join-Path $Output 'db\patches')

Write-Host "==> Done: $Output"
