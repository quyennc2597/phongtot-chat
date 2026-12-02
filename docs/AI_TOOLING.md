# Công cụ AI (MCP, hook, team agent)

> Chủ sở hữu: devops-engineer. Cấu hình MCP giống nhau ở 3 nơi: `.mcp.json` (Claude Code), `.cursor/mcp.json` (Cursor, khoá `mcpServers`),
> `.vscode/mcp.json` (VS Code / Copilot, khoá `servers`). **Không** ghi token/connection string vào các file này.

## 1. Yêu cầu chung
- Node.js ≥ 20 (cho `npx`): angular-cli MCP, playwright MCP.
- .NET SDK 8+ (repo build `net8.0`; `global.json` cho phép SDK mới hơn qua `rollForward: latestMajor`).
- Mở Claude Code tại gốc repo → lần đầu sẽ hỏi bật các MCP trong `.mcp.json` → chọn đồng ý. Kiểm tra: `/mcp`.

## 2. Các MCP server

| MCP | Cách chạy | Ghi chú |
|---|---|---|
| angular-cli | `npx -y @angular/cli mcp` | Gọi `get_best_practices` trước khi viết component mới |
| microsoft-learn | HTTP `https://learn.microsoft.com/api/mcp` | Không cần đăng nhập. Tra tài liệu .NET 8 / ASP.NET Core / EF Core |
| figma | HTTP `https://mcp.figma.com/mcp` | Cần đăng nhập OAuth (mục 4). File: `B0dvTIVBrkPqzWv2invwiQ` |
| playwright | `npx -y @playwright/mcp@latest` | Chụp màn hình so với `design/*.png` |
| sql-dev | `dab start --mcp-stdio role:anonymous --config tools/mcp/dab-config.dev.json` | **Chỉ DB dev, chỉ đọc** (mục 3) |

## 3. Cài Data API builder (`dab`) cho MCP `sql-dev`

1. Cài .NET SDK 8+ rồi: `dotnet tool install --global Microsoft.DataApiBuilder` (cần bản **≥ 1.7** có SQL MCP Server / `--mcp-stdio`).
   Cập nhật: `dotnet tool update --global Microsoft.DataApiBuilder`. Kiểm tra: `dab --version`.
   > Nếu máy chỉ có runtime .NET mới hơn bản `dab` yêu cầu: đặt `DOTNET_ROLL_FORWARD=Major` trước khi mở IDE.
2. Chạy SQL Server dev: `docker compose up -d sqlserver` (hoặc `scripts/dev.ps1 up`), API dev chạy migration + seed.
3. Tạo login chỉ đọc schema `chat` (khuyến nghị): sửa mật khẩu trong `tools/mcp/create-mcp-reader.sql` rồi
   `sqlcmd -S localhost,1433 -U sa -C -i tools/mcp/create-mcp-reader.sql`.
4. Đặt biến môi trường **trước khi mở IDE** (không ghi vào repo):
   - PowerShell (lưu cho user): `[Environment]::SetEnvironmentVariable('SQL_DEV_CONN','Server=localhost,1433;Database=PhongTotChat;User Id=chat_mcp_reader;Password=...;TrustServerCertificate=True','User')`
   - bash/zsh: `export SQL_DEV_CONN='Server=localhost,1433;Database=PhongTotChat;User Id=chat_mcp_reader;Password=...;TrustServerCertificate=True'`
5. Kiểm tra cấu hình: `dab validate --config tools/mcp/dab-config.dev.json`.

Quy định (PROMPT 16.1): `dab-config.dev.json` chỉ có `"actions": ["read"]` cho role `anonymous` trên các bảng `chat.*`,
REST/GraphQL tắt, MCP chỉ bật `describe-entities` + `read-records`; `chat.DeviceTokens.Token` bị loại khỏi kết quả.
**Cấm** thêm quyền ghi, **cấm** trỏ `SQL_DEV_CONN` vào staging/production.

## 4. Đăng nhập Figma MCP

- **Claude Code**: gõ `/mcp` → chọn `figma` → *Authenticate* → trình duyệt mở trang Figma → *Allow access*. Token lưu ở keychain của Claude Code, không nằm trong repo.
- **Cursor**: Settings → MCP → `figma` → *Connect* / *Login*.
- **VS Code**: mở `.vscode/mcp.json` → bấm *Start* trên `figma` → đăng nhập khi được hỏi (Accounts menu → Figma).
- Cần tài khoản có quyền xem file "Phòng Tốt Chat Mockup" (`B0dvTIVBrkPqzWv2invwiQ`). Ảnh `design/*.png` vẫn là chuẩn cuối cùng.

## 5. Playwright MCP

- Lần đầu: `npx playwright install chromium` (trình duyệt cho MCP).
- Chạy app: `nx serve chat-web` / `nx serve admin` (hoặc lệnh frontend tương ứng) + API dev, rồi yêu cầu agent mở URL, chụp ảnh ở 390×844 / 1440×900 và so với `design/*.png`.
- Visual test tự động (CI, tuỳ chọn): `tests/visual/playwright.config.ts` — bật bằng label `visual` trên PR hoặc biến repo `VISUAL_TESTS=true`.

## 6. Hook tự format (Claude Code)

`.claude/settings.json` → PostToolUse (`Edit|Write|MultiEdit`) chạy `scripts/hooks/format-on-edit.sh`:
- `.ts/.html/.scss` (và JSON trong `Presentations/Chat/wwwroot/apps/`) → `prettier --write` (ưu tiên `Presentations/Chat/wwwroot/apps/node_modules/.bin/prettier`, rồi gốc repo, rồi `npx --no-install`).
- `.cs` → `dotnet format Chat.sln --no-restore --include <file>` (~5 giây).
- Thiếu node/dotnet/prettier → bỏ qua êm (luôn exit 0). Bỏ qua `libs/api-client`, `bin/`, `obj/`, `node_modules/`.
- Windows: Claude Code chạy hook bằng Git Bash — cần cài Git for Windows.

Commit: `npm install` ở gốc repo (cài husky + lint-staged + commitlint) → hook `pre-commit` (lint-staged) và `commit-msg` (Conventional Commits).

## 7. Chạy team AI `/build-phongtot-chat`

1. Mở Claude Code tại gốc repo (`claude`), đảm bảo `/mcp` thấy các server cần dùng.
2. Gõ `/build-phongtot-chat` (mặc định `all`) hoặc theo giai đoạn: `/build-phongtot-chat 0`, `/build-phongtot-chat 3 S-101,S-102`.
3. Tech Lead (phiên chính) giao việc cho subagent trong `.claude/agents/*.md`; mỗi agent ghi `docs/handoff/<yyyyMMdd>-<agent>.md`.
4. Theo dõi: `docs/handoff/`, `docs/bugs/`, `docs/reviews/`. Câu hỏi chặn tiến độ nằm ở `docs/OPEN_QUESTIONS.md`.
5. Sau mỗi giai đoạn chạy "Định nghĩa xong" (AGENTS.md): `dotnet build -warnaserror`, `dotnet format --verify-no-changes`, `dotnet test`,
   `npx nx run-many -t lint test build`, `npx stylelint "**/*.scss"`. Lối tắt: `scripts/dev.ps1 build|verify|test`.
