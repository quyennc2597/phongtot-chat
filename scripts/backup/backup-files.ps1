<#
.SYNOPSIS
  Sao lưu thư mục file đính kèm (Storage:RootPath) ra máy khác bằng robocopy (Windows).
.NOTES
  Dùng /E (KHÔNG /MIR): file bị job dọn mồ côi xoá vẫn còn ở bản sao lưu.
  /XO: bỏ qua file cũ hơn ở đích (key bất biến nên chỉ chép file mới).
.EXAMPLE
  .\backup-files.ps1 -StorageRoot E:\PhongTotChat\storage -RemoteTarget \\backup-srv\phongtot-chat\files
#>
[CmdletBinding()]
param(
  [string] $StorageRoot = $(if ($env:STORAGE_ROOT) { $env:STORAGE_ROOT } else { 'E:\PhongTotChat\storage' }),
  [string] $RemoteTarget = $env:REMOTE_TARGET,
  [string] $LogFile = 'E:\Backup\PhongTotChat\robocopy-files.log'
)
$ErrorActionPreference = 'Stop'
if (-not $RemoteTarget) { throw 'Đặt -RemoteTarget hoặc $env:REMOTE_TARGET' }
New-Item -ItemType Directory -Force -Path (Split-Path $LogFile) | Out-Null

& robocopy $StorageRoot $RemoteTarget /E /XO /Z /COPY:DAT /DCOPY:T /R:3 /W:10 /MT:8 /NP "/LOG+:$LogFile"
if ($LASTEXITCODE -ge 8) { throw "robocopy lỗi ($LASTEXITCODE) — xem $LogFile" }
Write-Output "xong (robocopy exit $LASTEXITCODE)"
exit 0
