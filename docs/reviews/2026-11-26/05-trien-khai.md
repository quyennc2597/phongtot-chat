# Rà soát 26/11/2026 — 05. Build & triển khai production (một app .NET 8)

- Người viết: devops-engineer · Cơ sở: [ADR-0020](../../adr/0020-mot-app-net8-chua-giao-dien.md), [ADR-0009](../../adr/0009-signalr-khong-redis.md), [OPERATIONS.md](../../OPERATIONS.md)
- Yêu cầu của người dùng: *"đóng gói trên .NET 8; run dự án là chạy cả FE lẫn BE; triển khai cũng chỉ run .NET 8 là chạy cả BE lẫn FE."*
- Kết luận: **Đã đúng mô hình.** Một lệnh `dotnet publish` ra một thư mục có `PhongTot.Chat.Api.dll` và `wwwroot/` (chat-web) + `wwwroot/admin/` (admin). Trên máy chủ chỉ cần ASP.NET Core Runtime 8, **không cần Node, nginx hay IIS phục vụ file tĩnh riêng**. Còn **4 lỗi đóng gói/cấu hình** cần sửa trước go-live (mục 6).

---

## 1. Kết quả kiểm chứng thực tế (26/11/2026, máy dev Windows)

| Bước | Lệnh | Kết quả |
|---|---|---|
| Publish | `dotnet publish backend/src/PhongTot.Chat.Api -c Release -o %TEMP%\pt-publish-test` (PATH có `C:\Program Files\nodejs`, Node v26.13.1) | **Thành công, 12 giây** (`node_modules` có sẵn). Target `PublishFrontend` chạy `npm run build:host`, Angular build production cả chat-web và admin. Chỉ có 1 cảnh báo CommonJS `url-parse` của `tus-js-client`, không ảnh hưởng. |
| Nội dung gói | | `wwwroot/index.html` có (`<base href="./">`) · `wwwroot/admin/index.html` có (`<base href="/admin/">`) · không có `*.map` · có `web.config` do SDK sinh ra |
| Kích thước | `du -sh` | **Tổng 34 MB**: `wwwroot` 1,5 MB (trong đó `admin` 761 KB), `runtimes/` 6,2 MB (native SqlClient cho mọi RID), còn lại là DLL .NET và resource đa ngôn ngữ |
| Chạy thử bản publish | `dotnet PhongTot.Chat.Api.dll` với `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_URLS=http://127.0.0.1:5089`, khoá ngẫu nhiên tạm, `Hangfire__Enabled=false`, Storage ở `%TEMP%` | Khởi động OK. `/` 200 (no-cache) · `/admin`, `/admin/`, `/admin/inbox/123` 200 HTML admin · `/admin/khong-co.js` 404 · `/api/khongco` 404 · `/health/live` 200 · `/health/ready` 200 · `/dev/token`, `/scalar/v1`, `/hangfire` **404** (đúng cho production). **Đã tắt đúng tiến trình của mình (PID 8516)**, không đụng cổng 5080. |
| EF migration bundle | `dotnet tool restore` → `dotnet ef migrations bundle --project backend/src/PhongTot.Chat.Repository --startup-project backend/src/PhongTot.Chat.Api -c Release --self-contained -r win-x64 -o %TEMP%\pt-efbundle\efbundle.exe` | **Thành công.** `efbundle.exe` 139 MB (self-contained). Chưa chạy vào DB nào. |
| Docker image | `docker build -f backend/src/PhongTot.Chat.Api/Dockerfile .` | **Chưa chạy** trong đợt này. Đã đọc Dockerfile: stage `node:22-alpine` chạy `npm ci && npm run build:host`, stage SDK publish với `/p:BuildFrontend=false`, rồi chép `dist/release/*` vào `wwwroot/`. Đúng mô hình 1 app. |

Thư mục tạm còn lại (theo yêu cầu không xóa file): `%TEMP%\pt-publish-test`, `%TEMP%\pt-publish-storage`, `%TEMP%\pt-efbundle`. Lần publish và bundle cũng sinh thêm `frontend/dist/release/` và `backend/src/PhongTot.Chat.Api/bin/Release/net8.0/win-x64/` (đều nằm trong `.gitignore`).

---

## 2. Build gói phát hành (máy build / CI)

Yêu cầu máy build: .NET SDK 8.0.x (theo `global.json`), **Node ≥ 22.12** (Angular 20). Máy chủ chạy **không** cần Node.

```bash
# 0) Cổng chất lượng (như CI)
dotnet build backend/PhongTot.Chat.sln -c Release -warnaserror
dotnet test  backend/PhongTot.Chat.sln -c Release
cd frontend && npm ci && npm run lint && npm test && cd ..

# 1) Gói app (BE + FE) — chọn RID của máy chủ để gọn (bỏ runtimes/ của nền khác)
VER=$(git describe --tags --always)
dotnet publish backend/src/PhongTot.Chat.Api -c Release -r linux-x64 --self-contained false \
  -o out/phongtot-chat-$VER            # hoặc -r win-x64 cho IIS
test -f out/phongtot-chat-$VER/wwwroot/index.html && test -f out/phongtot-chat-$VER/wwwroot/admin/index.html

# 2) Migration — chọn MỘT trong hai cách
dotnet tool restore
#  a) Bundle (chạy được trên máy không có SDK)
dotnet ef migrations bundle --project backend/src/PhongTot.Chat.Repository \
  --startup-project backend/src/PhongTot.Chat.Api -c Release --self-contained -r linux-x64 -o out/efbundle-$VER
#  b) Script SQL idempotent (DBA duyệt rồi chạy bằng sqlcmd/SSMS)
dotnet ef migrations script --idempotent -o out/migrate-$VER.sql \
  --project backend/src/PhongTot.Chat.Repository --startup-project backend/src/PhongTot.Chat.Api

# 3) Đóng gói + checksum
tar -czf out/phongtot-chat-$VER.tgz -C out phongtot-chat-$VER && sha256sum out/*.tgz > out/SHA256SUMS
```

- Muốn build BE mà không build giao diện (ví dụ job chỉ test backend): thêm `/p:BuildFrontend=false`. **Không dùng cờ này cho gói phát hành**, vì gói sẽ thiếu giao diện.
- Target `PublishFrontend` chỉ chạy `npm ci` khi **chưa có** `frontend/node_modules`. Trên agent CI dùng lại workspace, phải chạy `npm ci` trước để không đóng gói bằng dependency cũ (xem lỗi #4).
- App **không tự migrate ở Production** (`Program.cs` chỉ migrate khi `IsDevelopment()`), nên bước 2 là bắt buộc trước mỗi lần deploy có migration mới.

---

## 3. Cấu hình production bắt buộc

Đặt bằng **biến môi trường** (systemd `EnvironmentFile` chmod 600 / IIS `applicationHost.config` / Docker `env_file` hoặc secret). **Không** ghi secret vào `appsettings*.json` hay `web.config` trong gói.

| Biến | Giá trị production | Ghi chú |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Bắt buộc. Development sẽ bật migrate/seed, Swagger, và đọc giao diện từ `frontend/dist`. |
| `ASPNETCORE_URLS` | `http://127.0.0.1:5080` (Linux sau nginx) · Docker: `ASPNETCORE_HTTP_PORTS=8080` · IIS: bỏ trống | Kestrel chỉ nghe loopback, TLS kết thúc ở nginx/IIS. |
| `ConnectionStrings__ChatDb` | `Server=…;Database=PhongTotChat;User Id=chat_app;Password=…;Encrypt=True;TrustServerCertificate=False` | Login riêng của app, **không** dùng `sa`. Lần chạy đầu Hangfire tự tạo schema `hangfire` (`PrepareSchemaIfNecessary=true`), nên app cần quyền DDL lúc đó, hoặc DBA tạo trước. |
| `Jwt__Algorithm`, `Jwt__Issuer`, `Jwt__Audience` | `HS256`, `https://phongtot.com`, `https://phongtot.com` | Khớp SSO Phòng Tốt / pfr-api. |
| `Jwt__SigningKey` | = `Jwt:Key` của pfr-api (≥ 32 byte) | Secret. Với RS256: `Jwt__Algorithm=RS256` + `Jwt__Authority=<URL JWKS>`. |
| `PhongTot__ApiBaseUrl` | `https://api.phongtot.com` | |
| `PhongTot__ServiceToken` | token máy-với-máy | Secret. |
| `PhongTot__UseFake` | `false` | |
| `Files__UrlSigningKey` | ≥ 32 byte ngẫu nhiên (`openssl rand -base64 48`) | Secret. Đổi khoá thì mọi URL `/files` đã ký sẽ hết hiệu lực. |
| `Storage__RootPath` | Linux `/var/lib/phongtot-chat/storage` · Windows `E:\PhongTotChat\storage` | **Bắt buộc đặt tuyệt đối, nằm ngoài thư mục release.** Mặc định `../../storage/files` là đường tương đối với ContentRoot nên mỗi lần đổi release có thể "mất" file. |
| `Storage__TusTempPath` | Linux `/var/lib/phongtot-chat/tus-temp` | Mặc định là `<cha của RootPath>/tus-temp`. Trong Docker thư mục này **không nằm trong volume**, nên upload dở bị mất khi tạo lại container. |
| `Storage__UseXAccelRedirect` | `true` với nginx · `false` với IIS và Docker không có nginx đọc chung volume | |
| `Cors__AllowedOrigins__0..n` | `https://phongtot.com`, `https://www.phongtot.com`, `https://work.phongtot.com`, `https://chat.phongtot.com` | chat-web/admin cùng origin nên không cần CORS. Danh sách này phục vụ web Phòng Tốt nhúng widget. **Mặc định trong `appsettings.json` đã đúng.** Chỉ đặt biến khi cần thay **toàn bộ** danh sách (xem lỗi #3). |
| `ForwardedHeaders__KnownProxies__0` / `ForwardedHeaders__KnownNetworks__0` | `127.0.0.1` (nginx cùng máy) · Docker: dải bridge, ví dụ `172.16.0.0/12` | Sai giá trị thì IP thật và `https` bị bỏ qua, rate limit `/files` dồn mọi người dùng vào **một** IP. |
| `Serilog__FilePath` | `/var/log/phongtot-chat/chat-.log` · `E:\PhongTotChat\logs\chat-.log` | Mặc định `<ContentRoot>/logs` nằm **trong** thư mục release. |
| `Serilog__WriteTo__Seq__Args__serverUrl` | URL Seq (tuỳ chọn) | |
| `Swagger__Enabled`, `Hangfire__DashboardEnabled`, `DevAuth__Enabled` | `false` | Mặc định đã `false`. nginx/IIS vẫn chặn thêm một lớp. |
| `Metrics__Enabled` | `true` nếu có Prometheus | `/metrics` chỉ cho mạng nội bộ (nginx `allow`). |
| `Firebase__CredentialsPath`, `Firebase__ProjectId` | đường file service account (ngoài release, chmod 600) | Push FCM. |

---

## 4. Ba cách triển khai

### 4.1. Windows Server + IIS

1. **Cài đặt một lần:**
   - Bật Windows feature: `Web-Server`, **`Web-WebSockets`** (bắt buộc cho SignalR), `Web-Mgmt-Console`.
     ```powershell
     Install-WindowsFeature Web-Server, Web-WebSockets, Web-Mgmt-Console
     ```
   - Cài **ASP.NET Core 8.0 Hosting Bundle** (bản mới nhất 8.0.x), rồi `net stop was /y; net start w3svc`.
   - Tạo thư mục: `E:\PhongTotChat\releases\`, `E:\PhongTotChat\storage`, `E:\PhongTotChat\logs`. Cấp **Modify** cho `IIS AppPool\PhongTotChat` trên `storage` và `logs`.
2. **App Pool `PhongTotChat`:** .NET CLR version = **No Managed Code**, Pipeline Integrated, Start Mode `AlwaysRunning`, Idle Time-out = `0` (để Hangfire và kết nối SignalR không bị dừng), tắt Recycling theo giờ cố định (hoặc đặt vào giờ vắng).
3. **Site `chat.phongtot.com`:** binding HTTPS 443 + chứng chỉ (SNI), physical path trỏ vào release hiện tại, ví dụ `E:\PhongTotChat\current` (junction).
4. **Biến môi trường**: lưu trong `applicationHost.config` (không bị ghi đè khi chép release mới):
   ```powershell
   $appcmd = "$env:windir\system32\inetsrv\appcmd.exe"
   & $appcmd set config "chat.phongtot.com" -section:system.webServer/aspNetCore /+"environmentVariables.[name='ConnectionStrings__ChatDb',value='…']" /commit:apphost
   # lặp lại cho Jwt__SigningKey, PhongTot__ServiceToken, Files__UrlSigningKey, Storage__RootPath, Serilog__FilePath …
   ```
5. **web.config:** dùng `deploy/iis/web.config` (đã có `webSocket`, `requestLimits` 110 MB, `hiddenSegments` chặn swagger/scalar/hangfire/`/dev/`, HSTS). **Bản publish hiện chỉ có web.config mặc định của SDK** (lỗi #1), nên phải chép đè hoặc sửa csproj. Bỏ 4 `environmentVariable` mẫu trong file (đặt ở bước 4 thay thế).
6. **Tắt log query string** (`/hubs/chat?access_token=…`, `/files?sig=…`): IIS Manager → site → Logging → Select Fields → bỏ `URI Query (cs-uri-query)`.
7. **Deploy một phiên bản:**
   ```powershell
   Copy-Item app_offline.htm E:\PhongTotChat\current\          # IIS dừng app, nhả file DLL
   .\efbundle-<ver>.exe --connection $env:MIGRATION_CONN       # nếu có migration
   # chép bản publish mới vào releases\<ver>, chép deploy\iis\web.config đè lên, rồi đổi junction:
   cmd /c rmdir E:\PhongTotChat\current; cmd /c mklink /J E:\PhongTotChat\current E:\PhongTotChat\releases\<ver>
   Remove-Item E:\PhongTotChat\current\app_offline.htm -ErrorAction SilentlyContinue
   Invoke-WebRequest https://chat.phongtot.com/health/ready -UseBasicParsing
   ```
8. IIS không hỗ trợ X-Accel-Redirect, nên `Storage__UseXAccelRedirect=false` (API tự stream file).

### 4.2. Linux + systemd + nginx

1. **Cài đặt:** `apt install aspnetcore-runtime-8.0 nginx` (repo packages.microsoft.com hoặc Ubuntu 24.04). Tạo user `phongtot-chat` (nologin). Tạo thư mục `/opt/phongtot-chat/releases`, `/var/lib/phongtot-chat/{storage,tus-temp}`, `/var/log/phongtot-chat`, `/etc/phongtot-chat/env` (chmod 600, chủ sở hữu root, chứa secret).
2. **Quyền cho X-Accel:** nginx (`www-data`) cần **đọc** được `storage`: `chown -R phongtot-chat:www-data /var/lib/phongtot-chat/storage && chmod -R g+rX …` (thư mục setgid `g+s` để file mới kế thừa group).
3. **systemd:** dùng unit mẫu trong `OPERATIONS.md` mục 2 (đã có `KillSignal=SIGINT`, `Restart=always`, `EnvironmentFile`). Thêm `Environment=DOTNET_PRINT_TELEMETRY_MESSAGE=false` và hardening: `NoNewPrivileges=true`, `ProtectSystem=full`, `ReadWritePaths=/var/lib/phongtot-chat /var/log/phongtot-chat`.
4. **nginx:** `deploy/nginx/chat.phongtot.com.conf` → `/etc/nginx/conf.d/`. File đã có:
   - `/hubs/chat`: `proxy_http_version 1.1`, `Upgrade $http_upgrade`, `Connection $pt_connection_upgrade`, `proxy_read_timeout 120s` (≥ 100s), `proxy_buffering off`.
   - `client_max_body_size 110m`, `/api/files/tus` tắt `proxy_request_buffering`.
   - `/protected-files/` `internal` + `alias /var/lib/phongtot-chat/storage/` (phải **khớp** `Storage__RootPath`).
   - `log_format pt_chat` bỏ query string `/hubs/chat` và `/files`. Chặn `/dev`, `/swagger`, `/scalar`, `/openapi`, `/hangfire`.
   - Mọi đường khác (`/`, `/admin/`) proxy về Kestrel, vì giao diện do app .NET phục vụ, nginx không cần `root`.
   - TLS: chứng chỉ Let's Encrypt (`certbot --nginx`) hoặc chứng chỉ công ty tại `/etc/ssl/phongtot/`.
5. **Env:** `ASPNETCORE_URLS=http://127.0.0.1:5080`, `Storage__UseXAccelRedirect=true`, `ForwardedHeaders__KnownProxies__0=127.0.0.1` (mặc định).
6. **Deploy:**
   ```bash
   tar -xzf phongtot-chat-$VER.tgz -C /opt/phongtot-chat/releases/
   set -a; . /etc/phongtot-chat/env; set +a
   ./efbundle-$VER --connection "$MIGRATION_CONN"            # nếu có migration (login db_owner riêng)
   ln -sfn /opt/phongtot-chat/releases/phongtot-chat-$VER /opt/phongtot-chat/current
   systemctl restart phongtot-chat && sleep 5 && curl -fsS http://127.0.0.1:5080/health/ready
   nginx -t && systemctl reload nginx                         # chỉ khi đổi cấu hình nginx
   ```

### 4.3. Docker (1 container app + SQL Server)

`backend/src/PhongTot.Chat.Api/Dockerfile` (build context = gốc repo) đã build giao diện ở stage node và chép vào `wwwroot/`, nên **image API là app hoàn chỉnh**. Không có container frontend/nginx riêng.

```bash
docker build -f backend/src/PhongTot.Chat.Api/Dockerfile -t registry.example/phongtot-chat:$VER .
docker push registry.example/phongtot-chat:$VER
```

`docker-compose.yml` trong repo dành cho máy dev/kiểm thử (ghi rõ ở đầu file). Production nên dùng file riêng, ví dụ `docker-compose.prod.yml` (chưa tạo, cần người dùng đồng ý):

```yaml
name: phongtot-chat
services:
  sqlserver:                       # bỏ service này nếu dùng SQL Server có sẵn của công ty
    image: phongtot-chat/sqlserver-fts:2022   # build từ deploy/sqlserver (cần Full-Text)
    environment:
      ACCEPT_EULA: "Y"
      MSSQL_PID: ${MSSQL_PID:?Express hoặc product key — KHÔNG dùng Developer ở production}
      MSSQL_SA_PASSWORD: ${MSSQL_SA_PASSWORD:?}
    volumes: [ "sqldata:/var/opt/mssql", "/srv/backup/sql:/backup" ]
    restart: unless-stopped
  app:
    image: registry.example/phongtot-chat:${VER:?}
    depends_on: { sqlserver: { condition: service_healthy } }
    env_file: /etc/phongtot-chat/env          # secret ngoài repo, chmod 600
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      Storage__RootPath: /var/lib/phongtot-chat/storage
      Storage__TusTempPath: /var/lib/phongtot-chat/storage/.tus-temp
      Storage__UseXAccelRedirect: "false"
      Serilog__FilePath: /app/logs/chat-.log
      ForwardedHeaders__KnownNetworks__0: 172.16.0.0/12
      # KHÔNG đặt Cors__AllowedOrigins__* trừ khi thay toàn bộ danh sách
    ports: [ "127.0.0.1:8080:8080" ]          # nginx/IIS ARR trên host làm TLS + WebSocket
    volumes: [ "chatfiles:/var/lib/phongtot-chat/storage", "chatlogs:/app/logs" ]
    restart: unless-stopped
volumes: { sqldata: {}, chatfiles: {}, chatlogs: {} }
```

- Migration: chạy bundle Linux từ máy build, hoặc `docker run --rm --network phongtot-chat_default -v $PWD/out:/m mcr.microsoft.com/dotnet/runtime-deps:8.0 /m/efbundle-$VER --connection "…"`.
- Healthcheck container: image `aspnet:8.0` không có `curl`. Giám sát `/health/ready` từ nginx/host, hoặc thêm `HEALTHCHECK` dùng `wget` từ image có công cụ.
- Muốn dùng X-Accel với nginx trên host: bind-mount `chatfiles` ra đường dẫn host (ví dụ `/var/lib/phongtot-chat/storage`), đặt `Storage__UseXAccelRedirect=true` và `alias` trỏ vào cùng chỗ.

---

## 5. Vận hành

- **HTTPS**: TLS kết thúc ở nginx/IIS. HSTS có trong cả `chat.phongtot.com.conf` và `web.config`. App nhận scheme qua `X-Forwarded-Proto` (ForwardedHeaders, chỉ tin proxy đã khai báo). WebView mobile bắt buộc `https`/`wss`.
- **Health check**: `/health/live` (process sống, không chạm DB) cho liveness/restart. `/health/ready` (SQL, Hangfire, dung lượng ổ file, Degraded khi < 20%) cho LB và giám sát mỗi phút. Thêm kiểm tra HTTP `GET /` và `GET /admin/` trả 200 để phát hiện gói thiếu giao diện.
- **Sao lưu**: `scripts/backup/backup-sql.{sh,ps1}` (full hằng ngày 02:00, log 15 phút) và `backup-files.{sh,ps1}` (rsync/robocopy `Storage__RootPath` 02:30). Lịch và khôi phục point-in-time: `OPERATIONS.md` mục 6. File và DB phải cùng mốc thời gian: chạy file **sau** SQL full, giữ ≥ 30 ngày, có bản off-site. Diễn tập khôi phục mỗi quý.
- **Nhiều instance (scale out)**: **hiện chưa hỗ trợ, chạy 1 instance và scale dọc.** Lý do (ADR-0009): presence/typing (`InMemoryPresenceTracker`), registry trong `SignalRNotifier`, rate limiter đều nằm trong bộ nhớ, và chưa có backplane. Khi cần > 1 máy:
  1. `AddSignalR().AddStackExchangeRedis(...)` (hoặc Azure SignalR) + `RedisPresenceTracker` + ADR mới.
  2. Sticky session (nginx `ip_hash` / ARR affinity) nếu client có thể rơi về SSE/long polling.
  3. `Storage__RootPath` trên ổ dùng chung (NFS/SMB) hoặc chuyển MinIO (`MIGRATE_TO_MINIO.md`).
  4. Hangfire đã dùng SQL nên chạy nhiều máy được ngay.
- **Rollback**:
  - Chỉ code: trỏ `current` (symlink/junction) hoặc tag image về bản trước, rồi restart. Mất < 1 phút, client SignalR tự reconnect và `/api/sync` bù tin.
  - Có migration: migration EF chỉ tiến. Hoặc (a) viết migration "đảo" và chạy bundle bản trước với `efbundle <TênMigrationCũ>`, hoặc (b) khôi phục DB từ bản sao lưu ngay trước deploy (mất dữ liệu từ lúc deploy). Vì vậy mỗi migration phải **tương thích ngược ít nhất 1 phiên bản** (thêm cột nullable trước, xoá cột ở bản sau).
- **Giờ deploy**: 01:00–05:00 (OPERATIONS mục 2).

---

## 6. Lỗi đóng gói / cấu hình phát hiện

| # | Mức | Lỗi | Bằng chứng | Cách sửa (file thuộc devops/backend; chưa sửa trong đợt này) |
|---|---|---|---|---|
| 1 | **Cao (IIS)** | Gói publish **không mang** `deploy/iis/web.config`. SDK tự sinh web.config tối giản: không có `requestLimits`, nên IIS giữ mặc định **30.000.000 byte (~28,6 MB)**, upload video 100 MB bị **404.13**. Cũng không có `hiddenSegments` chặn `/swagger`, `/hangfire`, không có header bảo mật. | `%TEMP%\pt-publish-test\web.config` chỉ có `handlers` + `aspNetCore`. | Chép `deploy/iis/web.config` (bỏ các `environmentVariable` mẫu) vào `backend/src/PhongTot.Chat.Api/web.config`. SDK sẽ dùng file này và chỉ cập nhật `processPath`/`arguments`. Hoặc thêm `<None Include="..\..\..\deploy\iis\web.config" CopyToPublishDirectory="Always" />`. |
| 2 | Trung bình | `appsettings.Development.json` **bị đóng gói vào bản Release**. File chứa chuỗi kết nối `sa` + mật khẩu dev, khoá `DEV-ONLY-`, `DevAuth.Enabled=true`. Chỉ được nạp khi ai đó đặt nhầm `ASPNETCORE_ENVIRONMENT=Development` trên máy chủ, nhưng khi đó sẽ lộ Swagger, migrate/seed dữ liệu mẫu vào DB thật. | Có trong thư mục publish. | Trong `PhongTot.Chat.Api.csproj`: `<Content Update="appsettings.Development.json" CopyToPublishDirectory="Never" />`. |
| 3 | **Cao (Docker)** | `docker-compose.yml` đặt `Cors__AllowedOrigins__0/1` mặc định `http://localhost:4200/4300`. Biến môi trường **ghi đè theo chỉ số**, nên thay mất `https://phongtot.com`, `https://www.phongtot.com` của `appsettings.json`. Chạy compose "Production" thì web Phòng Tốt nhúng chat bị CORS chặn. Đây cũng là tàn dư mô hình tách 4200/4300. | dòng 78–79 | Xoá 2 dòng (danh sách production đã nằm trong `appsettings.json`). Dev hot reload đã có CORS trong `appsettings.Development.json`. |
| 4 | Thấp | `PublishFrontend` chỉ `npm ci` khi **chưa có** `node_modules`. Trên máy build dùng lại thư mục, `package-lock.json` đổi mà `node_modules` cũ vẫn được dùng, gói có thể sai phiên bản. Ngoài ra `build:host` không có `--configuration production` tường minh (đang dựa vào `defaultConfiguration: production` của angular.json). | csproj dòng `Exec Command="npm ci" … Condition="!Exists(...node_modules)"` | Khi `Configuration=Release`, luôn `npm ci`, hoặc so dấu thời gian `package-lock.json` với `node_modules/.package-lock.json`. Thêm `-c production` vào script `build:host`. |
| 5 | Thấp (Docker) | `ForwardedHeaders:KnownProxies` mặc định chỉ có `127.0.0.1`. Trong Docker, nginx trên host kết nối qua gateway bridge (172.x), nên IP thật bị bỏ qua và mọi người dùng chung 1 bucket rate limit `/files`. `Storage:TusTempPath` mặc định nằm ngoài volume. | `appsettings.json`, `TusEndpoints.cs:64` | Đặt `ForwardedHeaders__KnownNetworks__0` và `Storage__TusTempPath` trong compose production (mục 4.3). |
| 6 | Thông tin | Gói chứa `runtimes/` của 6 RID (6,2 MB) và `PhongTot.Chat.Api.exe`. Bản web component `chat-web-element` chưa được đóng gói (ADR-0020 đã ghi). | | Publish với `-r linux-x64` / `-r win-x64 --self-contained false`. |

Không phát hiện lỗi nào làm **hỏng mô hình 1 app**: publish ra đủ BE + FE, chạy bằng một lệnh `dotnet PhongTot.Chat.Api.dll`, không fallback toàn cục (API sai đường vẫn 404), header cache đúng.

---

## 7. Checklist trước go-live

**Hạ tầng**
- [ ] Máy chủ: ASP.NET Core Runtime 8.0.x mới nhất (Linux) / Hosting Bundle 8.0.x (IIS). IIS đã bật WebSocket Protocol, app pool No Managed Code, AlwaysRunning, Idle Time-out 0.
- [ ] DNS `chat.phongtot.com`. Chứng chỉ TLS hợp lệ, có lịch tự gia hạn. HTTP → HTTPS 301.
- [ ] Ổ riêng cho `Storage__RootPath` (đủ ≥ 6 tháng dữ liệu, cảnh báo < 20%). Thư mục log ngoài release.
- [ ] SQL Server 2022 **có Full-Text Search**, bản quyền đúng (không dùng Developer). Login `chat_app` quyền tối thiểu, login migration riêng.

**Gói & DB**
- [ ] CI xanh trên commit phát hành (build -warnaserror, format, test, quét lỗ hổng, gen:api, migration).
- [ ] Gói có `wwwroot/index.html` + `wwwroot/admin/index.html`, **không** có `appsettings.Development.json` (lỗi #2), web.config đúng bản `deploy/iis` (lỗi #1, IIS).
- [ ] Đã sao lưu DB trước deploy. Đã chạy efbundle hoặc script idempotent thành công. Hangfire đã tạo schema `hangfire`.

**Cấu hình / bảo mật**
- [ ] `ASPNETCORE_ENVIRONMENT=Production`. `DevAuth__Enabled`, `Swagger__Enabled`, `Hangfire__DashboardEnabled` = false. `PhongTot__UseFake=false`.
- [ ] Secret (`Jwt__SigningKey`, `PhongTot__ServiceToken`, `Files__UrlSigningKey`, chuỗi kết nối, Firebase) chỉ nằm trong biến môi trường hoặc kho secret, chmod 600. Không có trong repo hay gói.
- [ ] CORS đúng danh sách domain Phòng Tốt (lỗi #3 nếu dùng compose). ForwardedHeaders đúng IP proxy.
- [ ] Từ Internet: `/dev/token`, `/swagger`, `/scalar`, `/hangfire`, `/metrics` trả 404/403.
- [ ] Access log không chứa `access_token=` hay `sig=` (`grep` log sau smoke test).

**Kiểm thử khói sau deploy**
- [ ] `GET /health/ready` = Healthy. `GET /` và `GET /admin/` = 200, `index.html` có `Cache-Control: no-cache`.
- [ ] Đăng nhập SSO thật trên web và 1 app mobile (WebView). Mở hội thoại, gửi tin 2 chiều realtime (WebSocket, không rơi về long polling: tab Network thấy `101 Switching Protocols`).
- [ ] Upload ảnh và video ~90 MB (tus). Tải file qua URL ký. Push FCM tới thiết bị thật.
- [ ] Admin: inbox, deep link `/admin/inbox/{id}` (F5 không 404).
- [ ] Giữ kết nối > 2 phút không thao tác, không bị proxy cắt (timeout ≥ 100s).

**Vận hành**
- [ ] Job sao lưu SQL (full + log) và thư mục file chạy, có bản off-site. Đã thử khôi phục 1 lần.
- [ ] Giám sát `/health/ready` mỗi phút + cảnh báo. Log Serilog tới Seq/file, xoay 30 ngày.
- [ ] Ghi lại bản release trước + lệnh rollback. Thông báo khung giờ 01:00–05:00.
- [ ] Chạy **1 instance** (chưa có backplane SignalR, ADR-0009).
