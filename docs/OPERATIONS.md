# Vận hành Phòng Tốt Chat

> Chủ sở hữu: devops-engineer. Áp dụng cho `chat.phongtot.com` (API + SignalR Hub `/hubs/chat` + `/files`).
> Backend: ASP.NET Core **.NET 8** (`net8.0`). Cấu hình nhạy cảm **chỉ** qua biến môi trường / secret store.

## 1. Thành phần & cấu hình

| Thành phần | Production | Dev |
|---|---|---|
| API | Kestrel `127.0.0.1:5080` sau nginx (Linux) hoặc IIS + ASP.NET Core Module V2 (Windows) | `docker compose up` hoặc `scripts/dev.ps1` / `scripts/dev.sh` |
| SQL Server | 2022, RECOVERY FULL, có Full-Text Search | image `deploy/sqlserver/Dockerfile` (2022 + `mssql-server-fts`) |
| File | `Storage:RootPath` trên ổ/phân vùng riêng, NGOÀI wwwroot | volume `chatfiles` |
| Job nền | Hangfire (SQL Server) chạy trong API; dashboard `/hangfire` **chỉ Development** | |

Cấu hình máy chủ — chọn một trong hai:
- **File** (IIS / chạy exe trên Windows): chép `appsettings.Production.template.json` (có sẵn trong bản publish) thành `appsettings.Production.json`
  cùng thư mục với `PhongTot.Chat.Api.exe` rồi điền. Bản publish **không** mang file này nên chép bản mới lên không đè cấu hình thật;
  file nằm trong `.gitignore`, không commit.
- **Biến môi trường** như bảng dưới.

Thiếu khoá bắt buộc → app dừng ngay khi khởi động và liệt kê đủ các khoá còn thiếu (`Hosting/RequiredConfiguration.cs`).

Biến môi trường (dấu `__` = cấp con trong cấu hình .NET):

| Biến | Ý nghĩa |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__ChatDb` | Chuỗi kết nối SQL Server (login riêng của app, không dùng `sa`) |
| `Jwt__Algorithm` / `Jwt__Issuer` / `Jwt__Audience` | `HS256` / `https://phongtot.com` / `https://phongtot.com` (khớp SSO Phòng Tốt) |
| `Jwt__SigningKey` | Khoá HS256 = `Jwt:Key` của pfr-api (secret) |
| `Jwt__Authority` | Chỉ khi chuyển RS256 (URL có JWKS) |
| `PhongTot__ApiBaseUrl` | URL gốc pfr-api (vd `https://api.phongtot.com`) |
| `PhongTot__ServiceToken` | Token máy-với-máy gọi pfr-api (secret) |
| `PhongTot__UseFake` | `false` ở production |
| `Storage__RootPath` | vd `/var/lib/phongtot-chat/storage` hoặc `E:\PhongTotChat\storage` |
| `Storage__UseXAccelRedirect` | `true` với nginx (trả `X-Accel-Redirect: /protected-files/<key>`), `false` với IIS |
| `Files__UrlSigningKey` | Khoá HMAC ký URL `/files` (secret, ≥ 32 byte ngẫu nhiên) |
| `Serilog__WriteTo__Seq__Args__serverUrl` | Tuỳ chọn gửi log sang Seq |
| `Metrics__Enabled` | Bật/tắt `/metrics` |
| `DevAuth__Enabled` | **Luôn `false` ở production.** Chỉ `true` khi Development + khoá `DEV-ONLY-` + `PhongTot__UseFake=true` (map `/dev/token`) |
| `Swagger__Enabled` / `Hangfire__DashboardEnabled` | `false` ở production |

### Chạy cục bộ bằng docker compose (security S-01, S-14)

| Lệnh | Chế độ |
|---|---|
| `docker compose up -d --build` | **Production** (mặc định an toàn): `/dev/token` tắt, Swagger/Hangfire dashboard tắt, không tự migrate/seed |
| `docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build` | **Development** cục bộ: migrate + seed, `DevAuth__Enabled=true`, `PhongTot__UseFake=true`, Swagger/Scalar, Hangfire dashboard; khoá lấy từ `DEV_JWT_SIGNING_KEY`/`DEV_FILES_URL_SIGNING_KEY` (bắt buộc tiền tố `DEV-ONLY-`) |
| `scripts/dev.ps1` / `scripts/dev.sh` | Development ngoài docker, cùng quy tắc `DEV-ONLY-` (không đọc `JWT_SIGNING_KEY`) |

- Cổng SQL (1433) và API (8080) chỉ bind `127.0.0.1` — không lộ ra LAN/Wi-Fi.
- API dùng `SQL_APP_USER`/`SQL_APP_PASSWORD` (login `chat_app` do dba-sqlserver tạo); để trống thì rơi về `sa` — chỉ chấp nhận trên máy dev cá nhân.

### Quản lý secret (S-15)
- Khoá JWT thật (= `Jwt:Key` của pfr-api), `PhongTot__ServiceToken`, `Files__UrlSigningKey` production **chỉ** nằm trong secret store của máy chủ
  (`/etc/phongtot-chat/env` chmod 600 / biến môi trường App Pool). Không đưa vào `.env`, compose, máy dev dùng chung, log, ticket.
- Không bao giờ chạy Development (hoặc bật `DevAuth`) với khoá thật: `/dev/token` sẽ ký được token hợp lệ cho cả pfr-api.
- Lộ trình dài hạn: SSO chuyển RS256 → chat chỉ giữ public key (JWKS); đề nghị pfr-api bật `ValidateLifetime`.

> Tên khoá `ConnectionStrings:ChatDb`, `Storage:UseXAccelRedirect`, `Files:UrlSigningKey`, `Metrics:Enabled`, `Hangfire:DashboardEnabled`
> là đề xuất của devops — backend-dotnet phải dùng đúng tên này (hoặc báo devops đổi compose/CI/tài liệu).

## 2. Triển khai (giờ vắng)

Chọn khung **01:00–05:00** (ít hội thoại nhất; xem metric `chat_messages_per_minute` để xác nhận).
Client tự kết nối lại SignalR và gọi `GET /api/sync?lastMessageId=` nên **không mất tin** khi API khởi động lại.

1. Thông báo kênh vận hành. Không có CI (D-034): chạy `scripts\publish.cmd` trên máy build — script tự kiểm tra (lint, typecheck,
   stylelint, test frontend; build `-warnaserror`, format, unit test backend; integration test nếu Docker chạy), lỗi là dừng, đạt mới
   publish → thư mục + zip trong `artifacts\`. (VS → Publish → `FolderProfile` không tự kiểm tra.)
2. Sao lưu: `scripts/backup/backup-sql.sh full` (hoặc `.ps1 -Kind Full`).
3. Migration: tạo script idempotent từ máy build rồi chạy trên DB production (không để app tự migrate ở Production):
   ```bash
   dotnet ef migrations script --idempotent -o migrate.sql \
     --project backend/src/PhongTot.Chat.Repository --startup-project backend/src/PhongTot.Chat.Api
   sqlcmd -S <server> -d PhongTotChat -i migrate.sql -b
   ```
4. Publish: `dotnet publish backend/src/PhongTot.Chat.Api -c Release -o /opt/phongtot-chat/releases/<ver>` (tự build giao diện vào `wwwroot/` — chat-web ở `/`, admin ở `/admin/`, ADR-0020; máy build cần Node ≥ 22.12) rồi đổi symlink `current` (Linux) / thả `app_offline.htm` → chép → xoá `app_offline.htm` (IIS).
5. Restart: `systemctl restart phongtot-chat` (Linux) / recycle App Pool (IIS).
6. Kiểm tra: `curl -fsS https://chat.phongtot.com/health/ready`; mở chat-web, gửi 1 tin thử 2 tab.
7. Rollback: trỏ lại release trước + (nếu migration phá vỡ) khôi phục DB theo mục 6.

Unit systemd mẫu (`/etc/systemd/system/phongtot-chat.service`):
```ini
[Unit]
Description=Phong Tot Chat API
After=network.target
[Service]
WorkingDirectory=/opt/phongtot-chat/current
ExecStart=/usr/bin/dotnet /opt/phongtot-chat/current/PhongTot.Chat.Api.dll
EnvironmentFile=/etc/phongtot-chat/env       # chmod 600, chứa secret
Environment=ASPNETCORE_URLS=http://127.0.0.1:5080
User=phongtot-chat
Restart=always
RestartSec=5
KillSignal=SIGINT
TimeoutStopSec=30
[Install]
WantedBy=multi-user.target
```

## 3. Reverse proxy

### nginx — `deploy/nginx/chat.phongtot.com.conf`
- WebSocket: `proxy_set_header Upgrade $http_upgrade; Connection $pt_connection_upgrade`, `proxy_read_timeout 120s` (≥ 100s).
- `client_max_body_size 110m` (video 100MB); `/api/files/tus` (tus, quyết định #9) tắt `proxy_request_buffering`/`proxy_buffering`.
- `/protected-files/` là `internal` + `alias` = `Storage:RootPath`; API trả `X-Accel-Redirect` sau khi kiểm tra chữ ký + quyền thành viên.
- `log_format pt_chat` dùng `$pt_log_uri`: **bỏ query string** của `/hubs/chat` (chứa `access_token`) và `/files` (chứa `sig`).
- Đường chỉ dùng cho dev trả 404: `/dev/` (gồm `/dev/token`), `/swagger`, `/scalar`, `/openapi`, `/hangfire` (security S-01/S-13). `/metrics` chỉ mạng nội bộ.
- `/files/` và `/protected-files/` thêm `Content-Security-Policy: default-src 'none'; sandbox` + `nosniff` (S-08).

### IIS — `deploy/iis/web.config`
- Cài **ASP.NET Core 8 Hosting Bundle**, bật Windows feature **WebSocket Protocol**.
- `maxAllowedContentLength=115343360` (110MB). `requestFiltering` chặn `/dev/` và segment `swagger`, `scalar`, `hangfire`. IIS không có X-Accel-Redirect → `Storage__UseXAccelRedirect=false`.
- **Tắt log query string**: IIS Manager → site → Logging → Select Fields → bỏ `URI Query (cs-uri-query)`, hoặc:
  ```powershell
  Import-Module WebAdministration
  Set-ItemProperty 'IIS:\Sites\chat.phongtot.com' -Name logFile.logExtFileFlags `
    -Value 'Date,Time,ClientIP,UserName,ServerIP,Method,UriStem,HttpStatus,Win32Status,TimeTaken,UserAgent,Referer'
  ```
- Idle timeout App Pool = 0, `Start Mode = AlwaysRunning`, `Preload Enabled = true` (Hangfire chạy liên tục).
- Secret đặt ở biến môi trường App Pool (`appcmd set config -section:system.applicationHost/applicationPools /+"[name='PhongTotChat'].environmentVariables.[name='Jwt__SigningKey',value='...']"`), không ghi vào web.config trong repo.

## 4. Health check

| Endpoint | Kiểm tra | Dùng cho |
|---|---|---|
| `GET /health/live` | Tiến trình còn sống | systemd/IIS/LB liveness |
| `GET /health/ready` | SQL Server, Hangfire, **dung lượng ổ file** (Degraded khi còn < 20%) | LB readiness, giám sát |

Giám sát ngoài (Uptime Kuma / Zabbix …) gọi `/health/ready` mỗi 1 phút; cảnh báo khi `Unhealthy` 2 lần liên tiếp hoặc `Degraded` (ổ đầy).
Kiểm tra tay dung lượng: `df -h /var/lib/phongtot-chat/storage` · `Get-PSDrive E`.

## 5. Log & metrics

- **Serilog** ghi file theo ngày, giữ **30 ngày**: `logs/chat-YYYYMMDD.log` (Linux: `/app/logs` trong container hoặc `/var/log/phongtot-chat`). Tuỳ chọn Seq.
- Mỗi request có `CorrelationId` (header `X-Correlation-Id`, trả lại cho client) — tra cứu: `grep <id> logs/chat-*.log`.
- **Không log**: nội dung tin nhắn, token, query string `/hubs/chat` (cả ở app lẫn nginx/IIS).
- `/metrics` (OpenTelemetry Prometheus, bật/tắt bằng `Metrics__Enabled`): số kết nối SignalR, tin/phút, lỗi 5xx, thời gian request.
  Prometheus scrape từ mạng nội bộ; cảnh báo gợi ý: 5xx > 1%/5 phút, kết nối SignalR giảm > 50% đột ngột.

## 6. Sao lưu & khôi phục

### Sao lưu
| Gì | Lịch | Script |
|---|---|---|
| SQL full | Hằng ngày 02:00 | `scripts/backup/backup-sql.sh full` · `backup-sql.ps1 -Kind Full` |
| SQL log | Mỗi 15 phút | `scripts/backup/backup-sql.sh log` · `backup-sql.ps1 -Kind Log` |
| Thư mục file | Hằng ngày 02:30 | `scripts/backup/backup-files.sh` (rsync) · `backup-files.ps1` (robocopy) |

- DB phải ở `RECOVERY FULL`: `ALTER DATABASE [PhongTotChat] SET RECOVERY FULL;` (rồi chạy 1 bản full).
- Script có `CHECKSUM` + `RESTORE VERIFYONLY`, chép ra máy khác (`REMOTE_TARGET`), giữ cục bộ `RETENTION_DAYS` (14) ngày.
- Thư mục file: chép tăng dần, **không xoá** phía đích (key bất biến).
- Mỗi tháng: diễn tập khôi phục lên máy staging.

### Khôi phục (point-in-time)
```sql
RESTORE DATABASE [PhongTotChat] FROM DISK = N'/backup/PhongTotChat_FULL_20261119T020000Z.bak'
  WITH NORECOVERY, REPLACE;
RESTORE LOG [PhongTotChat] FROM DISK = N'/backup/PhongTotChat_LOG_20261119T021500Z.trn' WITH NORECOVERY;
-- ... lần lượt các file .trn theo thời gian ...
RESTORE LOG [PhongTotChat] FROM DISK = N'/backup/PhongTotChat_LOG_20261119T093000Z.trn'
  WITH STOPAT = '2026-11-19T09:25:00', RECOVERY;
```
Sau đó khôi phục file: `rsync -a backup@host:/backup/phongtot-chat/files/ /var/lib/phongtot-chat/storage/` (hoặc `robocopy ... /E`),
rồi khởi động API và kiểm tra `/health/ready`. Tin trong khoảng mất dữ liệu: client gửi lại theo `ClientMsgId` (không trùng).

## 7. Xoay khoá JWT

Khoá HS256 dùng chung với SSO Phòng Tốt (pfr-api `Jwt:Key`). Quy trình (phối hợp đội pfr-api):
1. Sinh khoá mới (≥ 256 bit): `openssl rand -base64 48`.
2. Nếu API chat hỗ trợ nhiều khoá/issuer (`Jwt:Issuers[]`): thêm khoá mới **bên cạnh** khoá cũ ở chat → restart chat.
3. SSO bắt đầu ký bằng khoá mới.
4. Chờ hết hạn token cũ dài nhất (theo `exp` của SSO), gỡ khoá cũ khỏi chat → restart.
5. Nếu chỉ hỗ trợ 1 khoá: đổi đồng thời SSO + chat trong giờ vắng; client nhận `401`/`forceLogout` → lấy token mới qua phiên Phòng Tốt / bridge `auth:token`.
- Khoá ký URL file (`Files__UrlSigningKey`) xoay độc lập: URL chỉ sống 15 phút, đổi khoá là URL cũ hết hiệu lực (client tự xin lại).
- Khi chuyển RS256: đặt `Jwt__Algorithm=RS256`, `Jwt__Authority=<URL JWKS>`, bỏ `Jwt__SigningKey`.

## 8. Liên thông pfr-api

- Chat **không cấp token**: chỉ validate JWT do SSO Phòng Tốt cấp (HS256, Issuer = Audience = `https://phongtot.com`) và **có** kiểm tra `exp`.
- Gọi pfr-api (`/User/GetProfile`, `/User/SearchUser`, `/Building/Detail`, `/Building/SearchBuilding`) qua `PhongTot__ApiBaseUrl`,
  header `Authorization: Bearer <PhongTot__ServiceToken>`; có timeout/retry/circuit breaker và cache 5 phút. Lỗi → dùng snapshot đã lưu.
- Checklist khi cấu hình môi trường mới:
  1. `PhongTot__UseFake=false`, `PhongTot__ApiBaseUrl` trỏ đúng môi trường (staging ↔ staging, prod ↔ prod).
  2. Từ máy chat: `curl -fsS -H "Authorization: Bearer $PhongTot__ServiceToken" "$PhongTot__ApiBaseUrl/User/GetProfile?userName=<user-test>"` trả `IsSuccess: true`.
  3. Mở firewall máy chat → pfr-api (443). CORS của chat chỉ cho domain web/admin Phòng Tốt.
  4. Token người dùng lấy từ SSO thật gọi `GET /api/conversations` trả 200.

## 9. Giám sát dung lượng

- File: cảnh báo khi ổ `Storage:RootPath` còn < 20% (health `Degraded`), dọn file `Pending` > 24h do Hangfire tự làm.
- SQL: theo dõi kích thước `.ldf` (log backup 15 phút giữ log nhỏ), `chat.Messages` là bảng lớn nhất.
- Khi cần mở rộng file sang MinIO: `docs/MIGRATE_TO_MINIO.md`.
