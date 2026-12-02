@echo off
REM ============================================================================
REM  Publish Phong Tot Chat tren may nay (khong qua GitHub) - ADR-0020, D-034
REM  Cach dung: double-click file nay, hoac go: scripts\publish.cmd [tuy chon]
REM    --skip-checks   bo qua buoc kiem tra (chi dung khi can gap)
REM    --no-pause      khong dung man hinh khi xong (chay tu script khac)
REM  Truoc khi publish tu kiem tra (thay CI): lint, typecheck, stylelint, test
REM  frontend; build -warnaserror, format, unit test backend; integration test
REM  neu Docker dang chay. Loi o buoc nao thi DUNG, khong publish.
REM  Ket qua:   artifacts\phongtot-chat-<ngay-gio>\      (backend + chat-web + admin)
REM             artifacts\phongtot-chat-<ngay-gio>.zip   (de chep len server)
REM  Moi lan chay tao thu muc moi, khong de len ban cu.
REM ============================================================================
setlocal
set "PATH=C:\Program Files\dotnet;C:\Program Files\nodejs;%PATH%"
set "ROOT=%~dp0.."
for %%i in ("%ROOT%") do set "ROOT=%%~fi"
set "SLN=%ROOT%\backend\PhongTot.Chat.sln"
set "FE=%ROOT%\frontend"

set "SKIP_CHECKS="
set "NO_PAUSE="
for %%a in (%*) do (
  if /i "%%~a"=="--skip-checks" set "SKIP_CHECKS=1"
  if /i "%%~a"=="--no-pause" set "NO_PAUSE=1"
)

where node >nul 2>nul || (echo [LOI] Khong thay Node.js ^(C:\Program Files\nodejs^). & goto :fail)
where dotnet >nul 2>nul || (echo [LOI] Khong thay .NET SDK ^(C:\Program Files\dotnet^). & goto :fail)

for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmmss"') do set "STAMP=%%i"
if "%STAMP%"=="" (echo [LOI] Khong lay duoc ngay gio. & goto :fail)
set "OUT=%ROOT%\artifacts\phongtot-chat-%STAMP%"

if defined SKIP_CHECKS (
  echo.
  echo [CANH BAO] Bo qua buoc kiem tra ^(--skip-checks^).
  goto :publish
)

REM ---------------------------------------------------------------- frontend
echo.
echo [1/4] Kiem tra frontend...
pushd "%FE%" || goto :fail
if not exist node_modules (
  echo       Cai thu vien npm ^(npm ci^)...
  call npm ci --no-audit --no-fund || (popd & goto :fail)
)
echo       - ESLint
call npm run -s lint || (popd & echo [LOI] ESLint bao loi. & goto :fail)
echo       - Kiem tra kieu ^(vue-tsc^)
call npm run -s typecheck || (popd & echo [LOI] Sai kieu TypeScript. & goto :fail)
echo       - Stylelint
call npm run -s stylelint || (popd & echo [LOI] Stylelint bao loi. & goto :fail)
echo       - Unit test
call npm test || (popd & echo [LOI] Unit test frontend do. & goto :fail)
popd

REM ---------------------------------------------------------------- backend
echo.
echo [2/4] Kiem tra backend...
echo       - Build Release ^(canh bao = loi^)
dotnet build "%SLN%" -c Release -warnaserror -nologo -v q || (echo [LOI] Build backend loi hoac co canh bao. & goto :fail)
echo       - Dinh dang code ^(dotnet format^)
dotnet format "%SLN%" --verify-no-changes --no-restore || (echo [LOI] Sai dinh dang - chay: dotnet format backend\PhongTot.Chat.sln & goto :fail)
echo       - Unit test
dotnet test "%ROOT%\backend\tests\PhongTot.Chat.UnitTests" -c Release --no-build -nologo -v q || (echo [LOI] Unit test backend do. & goto :fail)
docker info >nul 2>nul
if errorlevel 1 (
  echo       - [CANH BAO] Docker khong chay: BO QUA integration test ^(SQL Server that qua Testcontainers^).
) else (
  echo       - Integration test ^(Docker^)
  dotnet test "%ROOT%\backend\tests\PhongTot.Chat.IntegrationTests" -c Release --no-build -nologo -v q || (echo [LOI] Integration test do. & goto :fail)
)

REM ---------------------------------------------------------------- publish
:publish
echo.
echo [3/4] dotnet publish (Release, gom ca giao dien)...
dotnet publish "%ROOT%\backend\src\PhongTot.Chat.Api" -c Release -o "%OUT%" -nologo || goto :fail
if not exist "%OUT%\wwwroot\index.html" (echo [LOI] Ban publish thieu giao dien chat-web. & goto :fail)
if not exist "%OUT%\wwwroot\admin\index.html" (echo [LOI] Ban publish thieu giao dien admin. & goto :fail)

echo.
echo [4/4] Nen zip...
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Compress-Archive -Path (Join-Path $env:OUT '*') -DestinationPath ($env:OUT + '.zip')" || goto :fail

echo.
echo ==================================================
echo   XONG
if defined SKIP_CHECKS (echo   ^(KHONG kiem tra - --skip-checks^)) else (echo   Da qua toan bo buoc kiem tra)
echo   Thu muc: %OUT%
echo   Zip    : %OUT%.zip
echo   Cach dua len server: docs\OPERATIONS.md muc 2
echo ==================================================
if not defined NO_PAUSE pause
exit /b 0

:fail
echo.
echo [LOI] Publish that bai - xem thong bao loi ngay phia tren. Chua tao ban publish moi.
if not defined NO_PAUSE pause
exit /b 1
