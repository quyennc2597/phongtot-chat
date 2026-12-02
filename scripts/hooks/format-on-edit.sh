#!/usr/bin/env bash
# Hook PostToolUse (Edit|Write|MultiEdit) của Claude Code — PROMPT mục 16.3.
#   .ts/.html/.scss/.json(frontend) -> prettier --write <file>
#   .cs                              -> dotnet format <sln> --include <file>
# Đọc JSON hook từ stdin, lấy tool_input.file_path. Chạy được trên Linux/macOS và Windows Git Bash.
# Luôn thoát 0: thiếu công cụ hoặc format lỗi thì bỏ qua êm (không chặn agent).

set -u

input="$(cat 2>/dev/null || true)"
[ -z "$input" ] && exit 0

# Lấy "file_path": "..." (không cần jq). JSON escape "\\" -> "/" cho đường dẫn Windows.
file="$(printf '%s' "$input" | tr -d '\r\n' | sed -n 's/.*"file_path"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p')"
[ -z "$file" ] && exit 0
file="$(printf '%s' "$file" | sed 's#\\\\#/#g; s#\\#/#g')"

repo="${CLAUDE_PROJECT_DIR:-$(cd "$(dirname "$0")/../.." && pwd)}"
repo="$(printf '%s' "$repo" | sed 's#\\#/#g')"

# Chuyển "D:/x" -> "/d/x" khi chạy Git Bash (cygpath có sẵn trong Git for Windows).
to_posix() {
  if command -v cygpath >/dev/null 2>&1; then cygpath -u "$1" 2>/dev/null || printf '%s' "$1"; else printf '%s' "$1"; fi
}
file="$(to_posix "$file")"
repo="$(to_posix "$repo")"

[ -f "$file" ] || exit 0

case "$file" in
  "$repo"/*) rel="${file#"$repo"/}" ;;
  *) exit 0 ;; # ngoài repo -> bỏ qua
esac

# Không đụng file sinh tự động / thư mục build.
case "$rel" in
  */node_modules/*|*/bin/*|*/obj/*|*/dist/*|Presentations/Chat/wwwroot/apps/libs/api-client/*|*/Migrations/*.Designer.cs) exit 0 ;;
esac

log() { printf '[format-on-edit] %s\n' "$*" >&2; }

run_prettier() {
  local bin=""
  if [ -x "$repo/Presentations/Chat/wwwroot/apps/node_modules/.bin/prettier" ] && [ "${rel#Presentations/Chat/wwwroot/apps/}" != "$rel" ]; then
    bin="$repo/Presentations/Chat/wwwroot/apps/node_modules/.bin/prettier"
  elif [ -x "$repo/node_modules/.bin/prettier" ]; then
    bin="$repo/node_modules/.bin/prettier"
  elif command -v npx >/dev/null 2>&1; then
    (cd "$repo" && npx --no-install prettier --write --log-level warn "$rel") >/dev/null 2>&1 || log "bỏ qua prettier ($rel)"
    return 0
  else
    log "không có prettier/node — bỏ qua $rel"
    return 0
  fi
  (cd "$repo" && "$bin" --write --log-level warn "$rel") >/dev/null 2>&1 || log "prettier lỗi trên $rel (bỏ qua)"
}

find_dotnet() {
  if command -v dotnet >/dev/null 2>&1; then command -v dotnet; return 0; fi
  for p in "/c/Program Files/dotnet/dotnet.exe" "/usr/share/dotnet/dotnet" "/usr/local/share/dotnet/dotnet" "$HOME/.dotnet/dotnet"; do
    [ -x "$p" ] && { printf '%s' "$p"; return 0; }
  done
  return 1
}

run_dotnet_format() {
  local dn sln
  dn="$(find_dotnet)" || { log "không có dotnet — bỏ qua $rel"; return 0; }
  sln="Chat.sln"
  [ -f "$repo/$sln" ] || return 0
  # --no-restore: nhanh; nếu chưa restore thì lỗi -> bỏ qua êm.
  (cd "$repo" && DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 \
    "$dn" format "$sln" --no-restore --include "$rel" --verbosity quiet) >/dev/null 2>&1 \
    || log "dotnet format lỗi/không áp dụng cho $rel (bỏ qua)"
}

case "$rel" in
  *.ts|*.html|*.scss) run_prettier ;;
  Presentations/Chat/wwwroot/apps/*.json|Presentations/Chat/wwwroot/apps/**/*.json) run_prettier ;;
  *.cs) run_dotnet_format ;;
esac

exit 0
