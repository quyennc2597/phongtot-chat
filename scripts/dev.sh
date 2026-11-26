#!/usr/bin/env bash
# Script dev tiện dụng (Linux/macOS/Windows Git Bash).
#   scripts/dev.sh            # = api: chạy API (Development)
#   scripts/dev.sh up         # docker compose up -d sqlserver (cần Docker)
#   scripts/dev.sh build      # dotnet build -warnaserror
#   scripts/dev.sh test       # dotnet test
#   scripts/dev.sh format     # dotnet format (sửa) ; "verify" để chỉ kiểm tra
#   scripts/dev.sh ef <args>  # dotnet ef ... (Repository + startup Api)
# Tự thêm dotnet vào PATH nếu thiếu; nếu máy KHÔNG có runtime ASP.NET Core 8 thì đặt DOTNET_ROLL_FORWARD=Major
# để chạy app net8.0 trên runtime mới hơn (chỉ dùng cho dev).
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
cd "$repo"
sln="backend/PhongTot.Chat.sln"
api="backend/src/PhongTot.Chat.Api"

if ! command -v dotnet >/dev/null 2>&1; then
  for d in "/c/Program Files/dotnet" "/usr/share/dotnet" "/usr/local/share/dotnet" "$HOME/.dotnet"; do
    if [ -x "$d/dotnet" ] || [ -x "$d/dotnet.exe" ]; then export PATH="$d:$PATH"; break; fi
  done
fi
command -v dotnet >/dev/null 2>&1 || { echo "Không tìm thấy dotnet. Cài .NET SDK 8+ : https://dot.net" >&2; exit 1; }

if ! dotnet --list-runtimes 2>/dev/null | grep -q '^Microsoft.AspNetCore.App 8\.'; then
  export DOTNET_ROLL_FORWARD=Major
  echo "[dev] Không có runtime ASP.NET Core 8 -> DOTNET_ROLL_FORWARD=Major (chạy trên runtime mới hơn)."
fi

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"

# Nạp .env (nếu có) cho các biến JWT_*, MSSQL_SA_PASSWORD... — chỉ dòng KEY=VALUE.
if [ -f .env ]; then
  set -a
  # shellcheck disable=SC1091
  . ./.env
  set +a
fi
if [ -n "${MSSQL_SA_PASSWORD:-}" ] && [ -z "${ConnectionStrings__ChatDb:-}" ]; then
  export ConnectionStrings__ChatDb="Server=localhost,${SQL_PORT:-1433};Database=${SQL_DATABASE:-PhongTotChat};User Id=sa;Password=${MSSQL_SA_PASSWORD};TrustServerCertificate=True"
fi
# Development: CHỈ dùng khoá DEV-ONLY- (security S-01). Không lấy JWT_SIGNING_KEY (có thể là khoá thật).
export Jwt__SigningKey="${Jwt__SigningKey:-${DEV_JWT_SIGNING_KEY:-DEV-ONLY-local-jwt-signing-key-0123456789abcdef}}"
export Files__UrlSigningKey="${Files__UrlSigningKey:-${DEV_FILES_URL_SIGNING_KEY:-DEV-ONLY-local-file-url-key-0123456789abcdef}}"
export PhongTot__UseFake=true
if [ "$ASPNETCORE_ENVIRONMENT" = "Development" ] && [ "${Jwt__SigningKey#DEV-ONLY-}" != "$Jwt__SigningKey" ]; then
  export DevAuth__Enabled=true
else
  export DevAuth__Enabled=false
  echo "[dev] Khoá JWT không có tiền tố DEV-ONLY- hoặc không phải Development -> tắt /dev/token."
fi

cmd="${1:-api}"
[ $# -gt 0 ] && shift
case "$cmd" in
  api)    exec dotnet run --project "$api" "$@" ;;
  watch)  exec dotnet watch --project "$api" run "$@" ;;
  up)     exec docker compose up -d sqlserver "$@" ;;
  build)  exec dotnet build "$sln" -warnaserror "$@" ;;
  test)   exec dotnet test "$sln" "$@" ;;
  format) exec dotnet format "$sln" "$@" ;;
  verify) exec dotnet format "$sln" --verify-no-changes "$@" ;;
  ef)     dotnet tool restore >/dev/null
          exec dotnet ef "$@" --project backend/src/PhongTot.Chat.Repository --startup-project "$api" ;;
  *) echo "Lệnh không hợp lệ: $cmd (api|watch|up|build|test|format|verify|ef)" >&2; exit 2 ;;
esac
