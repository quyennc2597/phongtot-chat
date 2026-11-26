# ADR-0018: Xuống dòng LF cho `.cs` và tooling commit bằng npm ở gốc repo

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead (#10) theo đề xuất devops-engineer · Ghi: solution-architect

## Quyết định
1. `.editorconfig`: `[*.{cs,csx}] end_of_line = lf` (trước là crlf). `.gitattributes`: `* text=auto eol=lf`; `*.ps1|*.cmd|*.bat` giữ CRLF; ảnh đánh dấu `binary`.
   Lý do: toàn bộ file `.cs` thực tế là LF; để crlf thì `dotnet format --verify-no-changes` báo `ENDOFLINE` và CI Linux luôn đỏ; máy Windows lại có `core.autocrlf=true`.
2. Tooling commit ở **gốc repo** là gói **npm** riêng (`package.json` tên "phongtot-chat-repo-tooling"), không phải NuGet và tách khỏi `frontend/package.json`: `husky` 9, `lint-staged` 15, `@commitlint/cli` + `@commitlint/config-conventional` 19, `prettier` 3. Cấu hình: `commitlint.config.mjs`, `lint-staged.config.mjs`, `.husky/pre-commit`, `.husky/commit-msg`, `.prettierrc.json`. Pre-commit chạy prettier, eslint (frontend), `dotnet format --include` cho `.cs`. Commit theo Conventional Commits (`feat(chat): …`).
3. Script PowerShell lưu UTF-8 **có BOM** + CRLF để PS 5.1 đọc đúng tiếng Việt.

## Hệ quả
+ `dotnet format` ổn định giữa Windows và CI. − Phải `npm install` ở gốc mới kích hoạt hook (máy dev chưa có node nên chưa chạy); `package-lock.json` gốc sẽ sinh khi có node.
