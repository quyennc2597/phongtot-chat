<#
.SYNOPSIS
  Script dev tiện dụng (Windows PowerShell 5.1 / PowerShell 7).
.EXAMPLE
  .\scripts\dev.ps1            # = api: chạy API (Development)
  .\scripts\dev.ps1 up         # docker compose up -d sqlserver
  .\scripts\dev.ps1 build      # dotnet build -warnaserror
  .\scripts\dev.ps1 test
  .\scripts\dev.ps1 format     # verify: chỉ kiểm tra
  .\scripts\dev.ps1 ef migrations add Ten_Co_Nghia
.NOTES
  Tự thêm "C:\Program Files\dotnet" vào PATH nếu thiếu. Nếu máy KHÔNG có runtime ASP.NET Core 8
  thì đặt DOTNET_ROLL_FORWARD=Major để chạy app net8.0 trên runtime mới hơn (chỉ dùng cho dev).
#>
param(
  [ValidateSet('api', 'watch', 'up', 'build', 'test', 'format', 'verify', 'ef')]
  [string] $Command = 'api',
  [Parameter(ValueFromRemainingArguments = $true)] [string[]] $Rest = @()
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo
$sln = 'backend/PhongTot.Chat.sln'
$api = 'backend/src/PhongTot.Chat.Api'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
  foreach ($d in @("$env:ProgramFiles\dotnet", "$env:USERPROFILE\.dotnet")) {
    if (Test-Path (Join-Path $d 'dotnet.exe')) { $env:PATH = "$d;$env:PATH"; break }
  }
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Không tìm thấy dotnet. Cài .NET SDK 8+ : https://dot.net' }

$runtimes = & dotnet --list-runtimes 2>$null
if (-not ($runtimes | Where-Object { $_ -match '^Microsoft\.AspNetCore\.App 8\.' })) {
  $env:DOTNET_ROLL_FORWARD = 'Major'
  Write-Output '[dev] Không có runtime ASP.NET Core 8 -> DOTNET_ROLL_FORWARD=Major (chạy trên runtime mới hơn).'
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
if (-not $env:ASPNETCORE_ENVIRONMENT) { $env:ASPNETCORE_ENVIRONMENT = 'Development' }

# Nạp .env (KEY=VALUE) nếu có — không ghi đè biến đã đặt.
if (Test-Path .env) {
  foreach ($line in Get-Content .env -Encoding UTF8) {
    if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$') {
      $k = $Matches[1]; $v = $Matches[2].Trim().Trim('"')
      if (-not [Environment]::GetEnvironmentVariable($k)) { [Environment]::SetEnvironmentVariable($k, $v) }
    }
  }
}
if ($env:MSSQL_SA_PASSWORD -and -not $env:ConnectionStrings__ChatDb) {
  $port = if ($env:SQL_PORT) { $env:SQL_PORT } else { '1433' }
  $db = if ($env:SQL_DATABASE) { $env:SQL_DATABASE } else { 'PhongTotChat' }
  $env:ConnectionStrings__ChatDb = "Server=localhost,$port;Database=$db;User Id=sa;Password=$($env:MSSQL_SA_PASSWORD);TrustServerCertificate=True"
}
# Development: CHỈ dùng khoá DEV-ONLY- (security S-01). Không lấy JWT_SIGNING_KEY (có thể là khoá thật).
if (-not $env:Jwt__SigningKey) { $env:Jwt__SigningKey = $(if ($env:DEV_JWT_SIGNING_KEY) { $env:DEV_JWT_SIGNING_KEY } else { 'DEV-ONLY-local-jwt-signing-key-0123456789abcdef' }) }
if (-not $env:Files__UrlSigningKey) { $env:Files__UrlSigningKey = $(if ($env:DEV_FILES_URL_SIGNING_KEY) { $env:DEV_FILES_URL_SIGNING_KEY } else { 'DEV-ONLY-local-file-url-key-0123456789abcdef' }) }
$env:PhongTot__UseFake = 'true'
if ($env:ASPNETCORE_ENVIRONMENT -eq 'Development' -and $env:Jwt__SigningKey.StartsWith('DEV-ONLY-', [StringComparison]::Ordinal)) {
  $env:DevAuth__Enabled = 'true'
} else {
  $env:DevAuth__Enabled = 'false'
  Write-Output '[dev] Khoá JWT không có tiền tố DEV-ONLY- hoặc không phải Development -> tắt /dev/token.'
}

switch ($Command) {
  'api'    { & dotnet run --project $api @Rest }
  'watch'  { & dotnet watch --project $api run @Rest }
  'up'     { & docker compose up -d sqlserver @Rest }
  'build'  { & dotnet build $sln -warnaserror @Rest }
  'test'   { & dotnet test $sln @Rest }
  'format' { & dotnet format $sln @Rest }
  'verify' { & dotnet format $sln --verify-no-changes @Rest }
  'ef'     {
    & dotnet tool restore | Out-Null
    & dotnet ef @Rest --project backend/src/PhongTot.Chat.Repository --startup-project $api
  }
}
exit $LASTEXITCODE
