# Rà soát 26/11/2026 — 04. Kiểm kê rác trong repo

- Người rà soát: devops-engineer · Phạm vi: toàn repo `d:\app\phongtot-chat` (trừ `node_modules`)
- Bối cảnh: [ADR-0020](../../adr/0020-mot-app-net8-chua-giao-dien.md), tức **một app .NET 8 phục vụ cả BE lẫn FE** (`/` = chat-web, `/admin/` = admin). ADR-0020 **vẫn giữ** cách chạy "tách riêng" (`ng serve` 4200/4300 + proxy) để hot reload khi sửa giao diện, nên các cấu hình đó **không phải rác**. Chỉ cần ghi rõ đó là chế độ phụ.
- Cách đo: `du -sh`, `git ls-files -- <path>`, `git check-ignore -q <path>`. Repo có 1 commit (`Initial commit`), 666 file được track, working tree sạch tại thời điểm rà soát.
- **Chưa xóa gì.** Đây chỉ là danh sách để người dùng quyết.

Phân loại:
- **A**: xóa an toàn. File sinh ra hoặc rác cục bộ, không track (đã nằm trong `.gitignore`), xóa xong build lại được.
- **B**: nên xóa hoặc sửa, nhưng là file **đang được track** hoặc là tài liệu, nên cần người dùng đồng ý.
- **C**: giữ.

---

## 1. Bảng tổng hợp

### A — xóa an toàn (không track, sinh lại được)

| Đường dẫn | Kích thước | Track? | Ignore? | Lý do / lưu ý |
|---|---:|---|---|---|
| `PhongTot_AI_Team.zip` | 1,1 MB | không | có (`.gitignore`) | Gói cài đặt "phòng ban AI" ban đầu. Nội dung đã bung ra repo. Nên giữ 1 bản ngoài repo nếu muốn lưu trữ. |
| `.vs/` | 3,0 MB | không | có | Cache Visual Studio. **Đang bị VS khóa** (`*.vsidx` báo "Device or resource busy"), nên đóng VS trước khi xóa. |
| `frontend/.angular/cache/` | 23 MB | không | có | Cache build Angular. |
| `frontend/dist/` (`chat-web` 7,8 MB, `admin` 8,0 MB, `release` 1,6 MB) | ~17 MB | không | có | Bản build. **Lưu ý:** `dist/chat-web`, `dist/admin` là nơi app Development (F5 / `run-app.cmd`) đọc giao diện. Xóa xong thì lần Run sau tự build lại. `dist/release` do `dotnet publish` sinh ra. |
| `backend/**/bin`, `backend/**/obj` | ~215 MB (Api/bin 155 MB gồm Release 102 MB + Debug 53 MB; tests/bin 97 MB) | không | có | Output build. `Api/bin/Debug` **đang được app của người dùng dùng (cổng 5080)**, nên dừng app trước khi xóa. `Api/bin/Release/net8.0/win-x64` (49 MB) là sản phẩm phụ khi tôi build EF bundle kiểm chứng. |
| `backend/src/PhongTot.Chat.Api/logs/` | 614 KB | không | có | Log Serilog dev (19 → 26/11). File của hôm nay đang được ghi. |
| `backend/storage/` | 312 KB | không | có (`storage/`) | File upload dev (`Storage:RootPath` mặc định `../../storage/files`). **Chỉ xóa khi chấp nhận mất file đính kèm của dữ liệu seed/dev.** |
| `tools/e2e-realtime/node_modules/` | 8,4 MB | không | có | `npm ci` lại được. |
| `frontend/node_modules/` | 331 MB | không | có | Chỉ xóa khi cần cài sạch, vì build/publish sẽ chạy `npm ci` lại. Không phải rác. |

Tổng A có thể thu hồi (không tính `node_modules` của frontend): khoảng **265 MB**, toàn bộ nằm ngoài git.

### B — nên xóa hoặc sửa, cần người dùng đồng ý (file đang track)

| Đường dẫn | Kích thước | Track | Đề xuất | Lý do |
|---|---:|---:|---|---|
| `PhongTot_AI_Team/` | 1,2 MB | 22 file | **Xóa** | Bản sao y hệt nội dung đã có trong repo (đã so bằng `cmp`): 7 ảnh `design/*.png`, `PROMPT_PhongTot_Chat.md`, `README_AI_TEAM.md`, `docs/TEAM.md`, 11 agent `.claude/agents/*.md`, `.claude/commands/build-phongtot-chat.md`. Không file nào khác bản đang dùng. Chỉ `.gitignore`, `.dockerignore`, `.prettierignore` nhắc tới thư mục này (để loại trừ nó). |
| `TEAM.md` (gốc) | 3,9 KB | 1 | **Xóa** | Trùng từng byte với `docs/TEAM.md`. `CLAUDE.md` và README đều trỏ tới `docs/TEAM.md`. |
| `README_AI_TEAM.md` (gốc) | 1,3 KB | 1 | **Xóa** hoặc chuyển vào `docs/AI_TOOLING.md` | Hướng dẫn "giải nén gói, `git init`…" chỉ dùng một lần khi khởi tạo, nay lỗi thời. Phần "Chạy `/build-phongtot-chat`" đã có trong `CLAUDE.md`. Chỉ handoff cũ nhắc tới file này. |
| `docker-compose.yml`, dòng 78–79 `Cors__AllowedOrigins__0/1` mặc định `http://localhost:4200`, `:4300` | — | 1 | **Sửa** (không xóa file) | **Lỗi thật:** biến môi trường ghi đè **phần tử 0 và 1** của mảng `Cors:AllowedOrigins` trong `appsettings.json` (`https://phongtot.com`, `https://www.phongtot.com`). Hậu quả: chạy compose "Production" thì web phongtot.com **bị CORS chặn**, còn localhost dev lại được cho phép. Theo ADR-0020 chat-web/admin cùng origin nên không cần 4200/4300. Bỏ 2 dòng này, hoặc đặt mặc định là origin thật. Xem 05-trien-khai.md mục 6. |
| `docs/test-reports/2026-11-20-*`, `2026-11-22-*` (ảnh PNG) | 5,5 MB (4 thư mục, 60 ảnh) | 64 file | **Cân nhắc xóa ảnh**, giữ `.md` | Báo cáo kiểm thử trước ADR-0020 (chạy tách 4200/4300). Các đợt 25/11 đã chụp lại trên app gộp. Toàn bộ `docs/test-reports` có 15 MB và 175 PNG nằm trong git, làm repo nặng. Đề xuất: giữ ảnh của đợt mới nhất mỗi chủ đề, hoặc chuyển ảnh sang Git LFS / lưu ngoài repo và thêm quy ước "không commit ảnh test quá 30 ngày". |
| `README.md` mục "Chạy frontend" (`start:chat-web` 4200, `start:admin` 4300) và mục "Chạy backend" | — | 1 | **Sửa tài liệu** | README chưa nhắc ADR-0020. Người mới đọc sẽ chạy theo kiểu 3 tiến trình cũ. Cần thêm mục đầu "Chạy dự án = 1 app .NET 8" (`scripts/run-app.cmd` / F5 "▶ Phòng Tốt Chat" / `dotnet publish`) và hạ cách `ng serve` xuống "chế độ hot reload (tuỳ chọn)". |
| `tools/e2e-realtime/README.md` (dòng 23, 45, 56: "mặc định web 4200, admin 4300") | — | 1 | **Sửa tài liệu** | ADR-0020 đã chạy E2E trên app gộp (`WEB_URL=ADMIN_URL=API_URL=http://localhost:5082`). README nên ghi cách này là mặc định. |
| `scripts/dev.ps1`, `scripts/dev.sh` (lệnh `api`) | 36 KB cả thư mục | có | **Sửa** (không xóa) | `dev.ps1 api` gọi `dotnet run` nhưng không build giao diện trước, nên `/` và `/admin/` chỉ hiện cảnh báo "Chưa có bản build". Thêm bước `npm run build:host:dev`, hoặc trỏ người dùng sang `run-app.cmd`. Các lệnh khác (`up`, `build`, `test`, `format`, `ef`) vẫn đúng. |
| `.vscode/launch.json` nhóm "Tách riêng…" và các task `frontend: chat-web (4200)`, `frontend: admin (4300)`, `dev: …` | — | có | **Giữ** (đã đúng ADR-0020), chỉ đổi tên nhóm thành "Hot reload (tuỳ chọn)" | ADR-0020 quyết định giữ chế độ này. Không phải rác. |

### C — giữ

| Đường dẫn | Kích thước | Lý do |
|---|---:|---|
| `.cursor/` (`mcp.json`, `rules/*.mdc`) | 4 KB, 4 file track | Tooling IDE Cursor theo PROMPT 16.1 (MCP + rule trỏ về `AGENTS.md`). Nhỏ, không xung đột. |
| `.config/dotnet-tools.json` | 1 KB | Ghim `dotnet-ef 8.0.11`. Cần cho `dotnet tool restore`, migration và EF bundle (CI bước "Restore dotnet tools"). |
| `package.json` gốc (+ `.husky/`, `commitlint.config.mjs`, `lint-staged.config.mjs`, `.prettierrc.json`) | ~3 KB | Tooling commit ở gốc (ADR-0018), không phải app. *Lưu ý:* hiện **chưa có `node_modules` ở gốc** nên hook husky chưa hoạt động trên máy này. Chạy `npm install` ở gốc một lần. |
| `docker-compose.yml` | 3,9 KB | Đúng mô hình 1 app: chỉ có `sqlserver` + `api` (image API đã chứa giao diện). **Không** có service frontend/nginx riêng. Chỉ cần sửa CORS (mục B). |
| `docker-compose.dev.yml` | 1,1 KB | Override Development cục bộ. Hợp lý. |
| `deploy/nginx/chat.phongtot.com.conf` | ~6 KB | **Không lỗi thời:** reverse proxy đưa mọi đường dẫn (kể cả `/`, `/admin/`) vào Kestrel, nên vẫn đúng với 1 app. Không có `root`/`try_files` phục vụ frontend riêng. |
| `deploy/iis/web.config` | ~3 KB | Vẫn đúng. Nên **đưa vào gói publish** (xem 05-trien-khai.md, lỗi đóng gói #1). |
| `deploy/sqlserver/Dockerfile` | ~1 KB | SQL Server 2022 + Full-Text cho compose/CI. |
| `design/` | 1,1 MB, 7 PNG | Mockup gốc. `AGENTS.md` và agent `frontend-angular`, `product-analyst`, `ui-fidelity-reviewer` tham chiếu tới. |
| `samples/react-native/` | 72 KB, 12 file | Mã mẫu được `docs/MOBILE_INTEGRATION.md` dẫn link. |
| `tools/mcp/` | 12 KB | `dab-config.dev.json` + SQL tạo login chỉ đọc cho MCP (PROMPT 16.1). |
| `tools/e2e-realtime/` (trừ `node_modules`) | ~95 KB | Bộ E2E realtime và responsive. ADR-0020 dùng nó để kiểm chứng app gộp (21/21). `proxy.test.json` phục vụ chế độ `ng serve` 4201 khi test song song. |
| `frontend/proxy.conf.json` | 370 B | Proxy `/api`, `/hubs`, `/files` cho chế độ hot reload `ng serve` (ADR-0020 giữ). |
| `backend/src/PhongTot.Chat.Api/Dockerfile` | ~2 KB | Đúng mô hình 1 app: stage `node:22-alpine` build giao diện, chép vào `wwwroot/`. Không có Dockerfile hay nginx riêng của frontend trong repo (đã tìm: chỉ có 2 Dockerfile, Api và sqlserver). |
| `scripts/run-app.cmd`, `scripts/backup/*`, `scripts/hooks/*` | — | Đang dùng. |
| `docs/handoff/*` nhắc 4200/4300 | — | Biên bản lịch sử, không sửa. |

---

## 2. Script, cấu hình, Dockerfile hay nginx cũ của frontend tách riêng

Đã tìm: `find -name "Dockerfile*" -o -name "nginx*" -o -name "*.conf" -o -name "proxy*.json"` (trừ `node_modules`) và `grep "4200|4300|ng serve"`.

- **Không tồn tại** Dockerfile, nginx hay IIS riêng cho frontend. Không có service `web`/`frontend` trong compose.
- Còn nhắc 4200/4300 ở: `.vscode/launch.json`, `.vscode/tasks.json` (chế độ hot reload, giữ), `frontend/package.json` (`start:*`, giữ), `appsettings.Development.json` (CORS dev cho hot reload, giữ), `docker-compose.yml` (**lỗi, sửa**), `README.md` (**sửa tài liệu**), `tools/e2e-realtime/README.md` + `run.mjs` (mặc định URL, sửa tài liệu), `docs/handoff/20261119-frontend-angular.md` (lịch sử).

## 3. `.gitignore` còn thiếu

Đã kiểm bằng `git check-ignore`. Các mục sau **chưa** bị ignore:

```gitignore
# Kết quả test E2E / Playwright
test-results/
playwright-report/
# Output publish / migration (tránh commit nhầm)
publish/
artifacts/
efbundle
efbundle.exe
migrate*.sql
# Giao diện chép vào API khi ai đó publish vào thư mục dự án
backend/src/PhongTot.Chat.Api/wwwroot/
# Chứng chỉ / khoá
*.pfx
*.pem
*.key
# IDE / hệ điều hành
.idea/
Thumbs.db
.DS_Store
```

Nên thêm `.idea/`, `test-results/`, `playwright-report/` vào `.dockerignore` (hiện đã có `.idea/`). `.gitignore` gốc đã có `PhongTot_AI_Team.zip`. Nếu xóa `PhongTot_AI_Team/` thì bỏ luôn dòng tương ứng trong `.dockerignore` / `.prettierignore` cho gọn (không bắt buộc).

## 4. Lệnh dọn đề xuất (chỉ chạy khi người dùng đồng ý; dừng app cổng 5080 và đóng Visual Studio trước)

```powershell
# A — rác sinh ra (không track)
Remove-Item -Recurse -Force frontend\.angular, frontend\dist, tools\e2e-realtime\node_modules
Get-ChildItem backend -Recurse -Directory -Include bin,obj | Remove-Item -Recurse -Force
Remove-Item -Force PhongTot_AI_Team.zip          # nếu đã có bản lưu ngoài repo
Remove-Item -Recurse -Force .vs                  # sau khi đóng Visual Studio
# B — file track (cần đồng ý), rồi commit riêng: "chore: dọn bản sao gói AI team"
git rm -r PhongTot_AI_Team TEAM.md README_AI_TEAM.md
```
