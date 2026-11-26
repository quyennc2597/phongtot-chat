# Handoff — devops-engineer — 19/11/2026 (Giai đoạn 0: tooling, docker, CI, deploy)

## Đã làm
- **Docker dev**: `docker-compose.yml` (sqlserver 2022 + Full-Text tự build, healthcheck sqlcmd18→sqlcmd; api build từ Dockerfile, depends_on healthy, volume file ngoài wwwroot + log), `.env.example`, `.dockerignore`.
- **API Dockerfile** `backend/src/PhongTot.Chat.Api/Dockerfile`: sdk:8.0 → aspnet:8.0, context = gốc repo, cache restore theo csproj, user non-root (`$APP_UID`), port 8080, `Storage__RootPath=/var/lib/phongtot-chat/storage` (VOLUME).
- **SQL FTS image** `deploy/sqlserver/Dockerfile` (repo apt `mssql-server-2022` jammy → `mssql-server-fts`).
- **CI** `.github/workflows/ci.yml` (16.4): backend (restore, build `-warnaserror`, `format --verify-no-changes`, test Testcontainers + coverage, `list package --vulnerable` fail High/Critical); migrations (`dotnet ef migrations has-pending-model-changes` qua `.config/dotnet-tools.json` dotnet-ef 8.0.11); api-client (chạy API Dev + SQL service → `npm run gen:api` → `git diff --exit-code frontend/libs/api-client`); frontend (npm ci, `nx affected -t lint test build` hoặc npm scripts nếu không phải Nx, stylelint, `npm audit --audit-level=high`); commitlint trên PR; visual tuỳ chọn (label `visual`/`VISUAL_TESTS`/dispatch). Job frontend/api-client/visual tự bỏ qua (warning) khi chưa có frontend.
- **MCP** đúng 16.1: `.mcp.json`, `.cursor/mcp.json` (mcpServers), `.vscode/mcp.json` (servers + type). `tools/mcp/dab-config.dev.json`: 11 bảng `chat.*`, role anonymous chỉ `read`, REST/GraphQL tắt, MCP chỉ describe/read, conn `@env('SQL_DEV_CONN')`, loại cột `DeviceTokens.Token`. `tools/mcp/create-mcp-reader.sql` (login SELECT-only schema chat).
- **Hook Claude** `.claude/settings.json` PostToolUse `Edit|Write|MultiEdit` → `scripts/hooks/format-on-edit.sh` (prettier cho .ts/.html/.scss, `dotnet format --include` cho .cs; bỏ qua êm; không cần jq).
- **Commit tooling** gốc: `package.json` (husky 9, lint-staged 15, commitlint 19, prettier 3), `commitlint.config.mjs`, `lint-staged.config.mjs`, `scripts/hooks/frontend-eslint.mjs`, `.husky/pre-commit`, `.husky/commit-msg`, `.prettierrc.json`, `.prettierignore`.
- **Deploy**: `deploy/nginx/chat.phongtot.com.conf` (Upgrade/Connection map, read timeout 120s, `client_max_body_size 110m`, tus không buffer, `/protected-files/` internal cho X-Accel-Redirect, log_format bỏ query `/hubs/chat` và `/files`, chặn `/hangfire`, `/metrics` nội bộ); `deploy/iis/web.config` (ANCM v2 inprocess, webSocket, 110MB, không secret).
- **Backup**: `scripts/backup/backup-sql.{sh,ps1}` (full/log, COMPRESSION+CHECKSUM+VERIFYONLY, rsync/robocopy ra máy khác, retention), `scripts/backup/backup-files.{sh,ps1}` (rsync/robocopy tăng dần, không xoá đích).
- **Dev scripts**: `scripts/dev.ps1`, `scripts/dev.sh` (api|watch|up|build|test|format|verify|ef; tự thêm dotnet vào PATH; `DOTNET_ROLL_FORWARD=Major` nếu thiếu runtime ASP.NET Core 8; nạp `.env`).
- **Docs**: `docs/OPERATIONS.md`, `docs/AI_TOOLING.md`, `docs/MIGRATE_TO_MINIO.md`.

## Sửa file cấu hình gốc (có lý do)
- `.editorconfig`: `[*.{cs,csx}] end_of_line` **crlf → lf**. Lý do: toàn bộ 49 file .cs hiện là LF; với crlf thì `dotnet format --verify-no-changes` báo `ENDOFLINE` (đã tái hiện) và CI Linux luôn đỏ. Kèm `.gitattributes` mới (`* text=auto eol=lf`, `.ps1` CRLF) để Windows (`core.autocrlf=true` trên máy này) không đổi xuống dòng.
- `.gitignore`: thêm `.nuget/`, `.ci-storage/` (thư mục CI).
- KHÔNG sửa `Directory.Build.props` / `Directory.Packages.props`.

## File thay đổi
Mới: `docker-compose.yml`, `.env.example`, `.dockerignore`, `.gitattributes`, `.config/dotnet-tools.json`, `.mcp.json`, `.cursor/mcp.json`, `.vscode/mcp.json`, `.claude/settings.json`, `package.json`, `commitlint.config.mjs`, `lint-staged.config.mjs`, `.prettierrc.json`, `.prettierignore`, `.husky/pre-commit`, `.husky/commit-msg`, `.github/workflows/ci.yml`, `backend/src/PhongTot.Chat.Api/Dockerfile`, `deploy/sqlserver/Dockerfile`, `deploy/nginx/chat.phongtot.com.conf`, `deploy/iis/web.config`, `scripts/dev.{sh,ps1}`, `scripts/hooks/format-on-edit.sh`, `scripts/hooks/frontend-eslint.mjs`, `scripts/backup/backup-{sql,files}.{sh,ps1}`, `tools/mcp/dab-config.dev.json`, `tools/mcp/create-mcp-reader.sql`, `docs/OPERATIONS.md`, `docs/AI_TOOLING.md`, `docs/MIGRATE_TO_MINIO.md`.
Sửa: `.editorconfig`, `.gitignore`.

## Lệnh đã chạy & kết quả
- `python json.load` cho 5 file JSON (MCP ×3, dab, dotnet-tools): OK.
- `bash -n` 4 script .sh: OK. PowerShell `Parser.ParseFile` 3 script .ps1: 0 lỗi (đã lưu UTF-8 **có BOM** + CRLF — bắt buộc cho PS 5.1 với tiếng Việt).
- Hook: giả lập payload Edit (đường dẫn Windows `D:\\...`) trên `PairKey.cs` → exit 0, ~5s, file không đổi; payload rỗng / file không tồn tại → exit 0.
- `dotnet format --include <file> --verify-no-changes`: xác nhận `--include` nhận đường dẫn tương đối gốc repo.
- `scripts/dev.sh verify ...` với PATH tối giản: tự tìm dotnet, exit 0.
- `dotnet format backend/PhongTot.Chat.sln --verify-no-changes` toàn solution: **đỏ** do code Infrastructure đang dở của agent khác (`ChatDbContext.cs`: CS0246 `ParticipantConfiguration`, `UtcDateTimeConverter`; IDE0005; MA0006) — không thuộc vùng devops.
- **CHƯA chạy** (máy không có docker/node): `docker compose`, build image, `npm install`/husky, CI thật, `nginx -t`, `dab validate`, YAML lint (không có pyyaml).
- Ghi chú môi trường: máy này **có** runtime `Microsoft.AspNetCore.App 8.0.34` (briefing ghi không có) → dev script không cần roll-forward ở đây.

## Việc còn lại
- Sinh `package-lock.json` gốc (`npm install` ở gốc) khi có node; CI commitlint tạm dùng `npm install` nếu thiếu lock.
- Chạy thử `docker compose up --build` và workflow CI trên GitHub lần đầu; xác nhận khoá `runtime.mcp.dml-tools` của dab (cần dab ≥ 1.7) bằng `dab validate`.
- Giai đoạn 8: rà lại nginx/IIS theo endpoint thực tế (đường dẫn tus, `/files`).

## Cần ai làm gì
- **backend-dotnet**: dùng đúng tên cấu hình mà compose/CI/docs đang đặt: `ConnectionStrings:ChatDb`, `Jwt:{Algorithm,Issuer,Audience,SigningKey,Authority}`, `PhongTot:{ApiBaseUrl,ServiceToken,UseFake}`, `Storage:{RootPath,UseXAccelRedirect}` (khi true trả `X-Accel-Redirect: /protected-files/<StorageKey>`), `Files:UrlSigningKey`, `Hangfire:DashboardEnabled`, `Metrics:Enabled`, `Cors:AllowedOrigins[]`. Swagger JSON ở `/swagger/v1/swagger.json` trong Development (CI api-client lấy từ đó). Upload tus ở `/api/files/tus` (quyết định #9; nginx tắt buffer ở đó). Health `/health/live`, `/health/ready`. Nếu đổi tên → báo devops.
- **frontend-angular**: `frontend/package.json` cần script `gen:api` đọc URL OpenAPI từ env `OPENAPI_URL` (mặc định `http://localhost:5080/swagger/v1/swagger.json`) và ghi vào `frontend/libs/api-client`; scripts `lint`, `test`, `build` (nếu không dùng Nx); có `package-lock.json`, stylelint, prettier trong devDependencies (hook ưu tiên `frontend/node_modules/.bin/prettier`).
- **dba-sqlserver**: migration nằm trong `PhongTot.Chat.Infrastructure` với startup `PhongTot.Chat.Api` (CI chạy `has-pending-model-changes` như vậy); cần design-time factory nếu Program yêu cầu kết nối DB lúc khởi tạo. Nếu thêm bảng `chat.*` → báo devops thêm vào `dab-config.dev.json`.
- **qa-test-engineer**: Testcontainers chạy trên runner ubuntu có Docker; visual test đặt `tests/visual/playwright.config.ts`.
- **solution-architect**: ghi vào DECISIONS: đổi `.editorconfig` .cs sang LF + `.gitattributes`; tooling commit gốc (husky/lint-staged/commitlint/prettier — npm, không phải NuGet).

---

## Vòng sửa 1 (19/11/2026)

### Đã làm
1. **Quyết định #9 / S-13 — tus `/api/files/tus`**: nginx `location /api/files/tus` (tắt `proxy_request_buffering` + `proxy_buffering`, timeout 300s); OPERATIONS + handoff cập nhật. Không còn `/api/uploads` trong vùng devops.
2. **S-01 (phần 3) + S-14 — compose an toàn mặc định**:
   - `docker-compose.yml`: `ASPNETCORE_ENVIRONMENT=Production` cố định, `DevAuth__Enabled=false`, `Swagger__Enabled=false`, `Hangfire__DashboardEnabled=false`, `PhongTot__UseFake` mặc định `false`; cổng `127.0.0.1:1433` và `127.0.0.1:8080`; login app qua `SQL_APP_USER`/`SQL_APP_PASSWORD` (rơi về sa nếu trống).
   - Mới `docker-compose.dev.yml` (override): Development, `DevAuth__Enabled=true`, `PhongTot__UseFake=true`, `PhongTot__ServiceToken=""`, khoá `DEV_JWT_SIGNING_KEY`/`DEV_FILES_URL_SIGNING_KEY` mặc định tiền tố `DEV-ONLY-`, `Database__MigrateOnStartup/SeedDevData=true`, Swagger + Hangfire dashboard.
   - `scripts/dev.sh|ps1`: chỉ dùng khoá `DEV-ONLY-` (không đọc `JWT_SIGNING_KEY`), `PhongTot__UseFake=true`, `DevAuth__Enabled=true` chỉ khi Development + khoá có tiền tố `DEV-ONLY-`.
   - nginx: `location /dev/`, `= /dev`, `/swagger`, `/scalar`, `/openapi`, `/hangfire` → 404. IIS web.config: `denyUrlSequences /dev/`, `hiddenSegments` swagger/scalar/hangfire.
   - `.env.example` viết lại: 2 bộ khoá (Production cục bộ / `DEV_*` có `DEV-ONLY-`), cảnh báo không đặt khoá thật, Issuer/Audience không để trống (S-07), `SQL_APP_*`, `CORS_ORIGIN_*`.
   - `docs/OPERATIONS.md`: bảng chế độ chạy compose, biến `DevAuth__Enabled`/`Swagger__Enabled`, mục quản lý secret (S-15), chặn đường dev ở nginx/IIS.
3. **Các mục review khác thuộc devops**: S-08 — thêm `Content-Security-Policy: default-src 'none'; sandbox` (+ nosniff, HSTS) cho `/files/` và `/protected-files/` ở nginx. S-15 — quy trình secret trong OPERATIONS. Code review (`docs/reviews/code-20261119.md`) không có mục nào thuộc vùng devops.
4. **S-06 — CI**: tách job riêng `nuget-vulnerable` (chạy cả khi build/test đỏ): `dotnet restore` → `dotnet list package --vulnerable --include-transitive`, fail khi High/Critical, cảnh báo khi Moderate. `npm audit --audit-level=high` vẫn ở job frontend. Job api-client dùng khoá `DEV-ONLY-ci-…`, `DevAuth__Enabled=false`, `Swagger__Enabled=true`.

### File thay đổi (vòng 1)
`docker-compose.yml`, `docker-compose.dev.yml` (mới), `.env.example`, `deploy/nginx/chat.phongtot.com.conf`, `deploy/iis/web.config`, `.github/workflows/ci.yml`, `scripts/dev.sh`, `scripts/dev.ps1`, `docs/OPERATIONS.md`, handoff này.

### Lệnh đã chạy
- `bash -n scripts/dev.sh`: OK; PowerShell parse `scripts/dev.ps1`: 0 lỗi (UTF-8 BOM + CRLF giữ nguyên).
- `grep api/uploads` trong vùng devops: không còn.
- CHƯA chạy: docker compose (cả override), `nginx -t`, CI thật (máy không có docker/node).

### Lưu ý / cần ai làm gì
- **CI `nuget-vulnerable` sẽ ĐỎ** cho tới khi backend-dotnet nâng `Microsoft.AspNetCore.SignalR.Client` và Testcontainers (SSH.NET) — đúng như S-06 (High trong IntegrationTests vẫn tính).
- **backend-dotnet**: đọc cờ `DevAuth:Enabled` (Tech Lead chốt tên này; hiện code chưa có) + kiểm tra `DEV-ONLY-` + `PhongTot:UseFake=true` trước khi map `/dev/token`; đọc `Swagger:Enabled`; `UseForwardedHeaders` với KnownProxies = nginx (S-12); CSP sandbox cho nhánh Kestrel stream `/files` (S-08).
- **dba-sqlserver**: tạo login `chat_app` (S-14); compose đã nhận qua `SQL_APP_USER`/`SQL_APP_PASSWORD`.
