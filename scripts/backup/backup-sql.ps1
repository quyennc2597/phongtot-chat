<#
.SYNOPSIS
  Sao lưu SQL Server cho Phòng Tốt Chat (Windows). Full hằng ngày + log mỗi 15 phút, copy ra máy khác bằng robocopy.
.EXAMPLE
  .\backup-sql.ps1 -Kind Full
  .\backup-sql.ps1 -Kind Log
  Task Scheduler: powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\phongtot-chat\scripts\backup\backup-sql.ps1 -Kind Full
.NOTES
  Mặc định Windows Authentication (-E). Dùng SQL login: đặt $env:SQL_USER và $env:SQL_PASSWORD (không ghi vào script).
  DB phải ở RECOVERY FULL để backup log.
#>
[CmdletBinding()]
param(
  [ValidateSet('Full', 'Log')] [string] $Kind = 'Full',
  [string] $SqlServer = $(if ($env:SQL_SERVER) { $env:SQL_SERVER } else { 'localhost' }),
  [string] $Database = $(if ($env:SQL_DATABASE) { $env:SQL_DATABASE } else { 'PhongTotChat' }),
  [string] $BackupDir = $(if ($env:BACKUP_DIR) { $env:BACKUP_DIR } else { 'E:\Backup\PhongTotChat\sql' }),
  [string] $RemoteTarget = $env:REMOTE_TARGET,   # vd \\backup-srv\phongtot-chat\sql
  [int] $RetentionDays = 14
)
$ErrorActionPreference = 'Stop'

$sqlcmd = (Get-Command sqlcmd -ErrorAction SilentlyContinue).Source
if (-not $sqlcmd) { throw 'Không tìm thấy sqlcmd (cài "sqlcmd" hoặc SQL Server Command Line Utilities).' }

New-Item -ItemType Directory -Force -Path $BackupDir | Out-Null
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')

if ($Kind -eq 'Full') {
  $file = Join-Path $BackupDir "$($Database)_FULL_$stamp.bak"
  $tsql = "BACKUP DATABASE [$Database] TO DISK = N'$file' WITH COMPRESSION, CHECKSUM, INIT, STATS = 10;"
} else {
  $file = Join-Path $BackupDir "$($Database)_LOG_$stamp.trn"
  $tsql = "BACKUP LOG [$Database] TO DISK = N'$file' WITH COMPRESSION, CHECKSUM, INIT;"
}

$auth = @('-E')
if ($env:SQL_USER) {
  if (-not $env:SQL_PASSWORD) { throw 'Thiếu $env:SQL_PASSWORD' }
  $env:SQLCMDPASSWORD = $env:SQL_PASSWORD
  $auth = @('-U', $env:SQL_USER)
}

Write-Output "[$((Get-Date).ToUniversalTime().ToString('s'))Z] $Kind -> $file"
& $sqlcmd -S $SqlServer @auth -C -b -Q $tsql
if ($LASTEXITCODE -ne 0) { throw "BACKUP thất bại ($LASTEXITCODE)" }
& $sqlcmd -S $SqlServer @auth -C -b -Q "RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM;"
if ($LASTEXITCODE -ne 0) { throw "VERIFYONLY thất bại ($LASTEXITCODE)" }

if ($RemoteTarget) {
  # /E: không xoá phía đích; /Z: chép tiếp khi đứt mạng; mã thoát robocopy < 8 là thành công.
  & robocopy $BackupDir $RemoteTarget *.bak *.trn /E /Z /R:3 /W:10 /NP /NFL /NDL | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy lỗi ($LASTEXITCODE)" }
}

Get-ChildItem -Path (Join-Path $BackupDir '*') -File -Include "$($Database)_FULL_*.bak", "$($Database)_LOG_*.trn" |
  Where-Object { $_.LastWriteTimeUtc -lt (Get-Date).ToUniversalTime().AddDays(-$RetentionDays) } |
  Remove-Item -Force -Confirm:$false
Write-Output 'xong'
exit 0
