@echo off
REM ============================================================================
REM  Chay Phong Tot Chat (1 app .NET 8 chua ca giao dien - ADR-0020)
REM  Cach dung: double-click file nay, hoac VS Code: "Phong Tot Chat (khong debug)".
REM  Khong phu thuoc PATH cua VS Code / ExecutionPolicy PowerShell.
REM  Tat app: Ctrl+C trong cua so nay (hoac dong cua so).
REM ============================================================================
setlocal
set "PATH=C:\Program Files\dotnet;C:\Program Files\nodejs;%PATH%"
set "ROOT=%~dp0.."
if "%PORT%"=="" set "PORT=5080"
set "API=%ROOT%\Presentations\Chat"

echo.
echo ================= PHONG TOT CHAT =================
echo   Cong: %PORT%
echo ==================================================

REM --- Cong dang bi giu? Neu la ban Phong Tot Chat cu (Chat.dll / PhongTot.Chat.Api) thi tu tat; app khac thi bao loi. ---
netstat -ano -p tcp | findstr LISTENING | findstr /c:":%PORT% " >nul
if not errorlevel 1 (
  echo [i] Cong %PORT% dang bi giu - kiem tra co phai Phong Tot Chat cu khong...
  powershell -NoProfile -ExecutionPolicy Bypass -Command "$c = Get-NetTCPConnection -LocalPort %PORT% -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1; if (-not $c) { exit 0 }; $p = Get-CimInstance Win32_Process -Filter ('ProcessId=' + $c.OwningProcess); if ($p.CommandLine -match 'PhongTot\.Chat\.Api|Presentations\\Chat|\\Chat\.dll') { Write-Output ('[i] Tat ban cu (pid ' + $p.ProcessId + ')'); Stop-Process -Id $p.ProcessId -Force; Start-Sleep -Milliseconds 800; exit 0 } else { Write-Output ('[LOI] Cong %PORT% bi chuong trinh khac chiem: ' + $p.Name + ' (pid ' + $p.ProcessId + ')'); exit 1 }"
  if errorlevel 1 exit /b 1
)

where node >nul 2>nul || (echo [LOI] Khong thay Node.js ^(C:\Program Files\nodejs^). & exit /b 1)
where dotnet >nul 2>nul || (echo [LOI] Khong thay .NET SDK ^(C:\Program Files\dotnet^). & exit /b 1)

echo.
echo [1/3] Build giao dien (chat-web + admin, ban dev)...
pushd "%ROOT%\Presentations\Chat\wwwroot\apps"
if not exist node_modules (
  call npm install || goto :fail
)
call npm run build:host:dev || goto :fail
popd

echo.
echo [2/3] Build .NET...
dotnet build "%API%" -nologo -v q || goto :fail

echo.
echo [3/3] Khoi dong app...
echo ==================================================
echo   Web chat : http://localhost:%PORT%/
echo   Admin    : http://localhost:%PORT%/admin/
echo   API docs : http://localhost:%PORT%/scalar/v1
echo   (Doi dong "Now listening on" ben duoi roi mo trinh duyet)
echo ==================================================
cd /d "%API%"
REM Cau hinh (chuoi ket noi DB, khoa dev...) lay tu appsettings.Development.json - khong truyen o day.
dotnet bin\Debug\net8.0\Chat.dll --environment Development --urls http://localhost:%PORT%
exit /b %errorlevel%

:fail
echo.
echo [LOI] Buoc tren that bai - xem thong bao loi ngay phia tren.
exit /b 1
