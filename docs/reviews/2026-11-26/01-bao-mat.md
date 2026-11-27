# Rà soát bảo mật — Phòng Tốt Chat — 26/11/2026

Người review: security-reviewer (AppSec). Chỉ đọc mã, không sửa code. Không chạy pfr-api, không gọi `pfr.phongtot.com`, không đọc `D:\app\pfr-api`.
Phạm vi: `backend/src/**` (3 lớp theo ADR-0019), `Hosting/FrontendHosting.cs` (ADR-0020), `frontend/apps/{chat-web,admin}`, `frontend/libs/{chat-core,chat-ui,chat-feature,pt-bridge}`, `deploy/**`, `docker-compose*.yml`, `.env.example`, `.mcp.json`, `.cursor/`, `.vscode/`, `.claude/`, `scripts/`, `tools/`, `.github/`, `samples/react-native`, `.gitignore`, `.dockerignore`.
Không in giá trị bí mật nào. Đoạn trích chỉ ghi tiền tố hoặc file:dòng.

## 1. Tóm tắt

**Điểm: 8/10.** Không có lỗi Nghiêm trọng (Critical). Có **1 lỗi Cao**: chạy Production vẫn nhận khóa mẫu `DEV-ONLY-…` công khai trong repo. Phân quyền theo hội thoại (IDOR), Hub, file, SQL và bridge đều đạt. Phần lớn phát hiện của đợt 19/11 (S-01 … S-13) đã được sửa. Điểm yếu còn lại tập trung ở lớp hosting mới (ADR-0020): giao diện không có CSP và không chống clickjacking. Ngoài ra chưa có hạn mức dung lượng upload.

| Mức | Số lượng |
|---|---|
| Nghiêm trọng (Critical) | 0 |
| Cao (High) | 1 |
| Trung bình (Medium) | 3 |
| Thấp (Low) | 10 |

### Kết quả quét phụ thuộc
- `dotnet list backend/PhongTot.Chat.sln package --vulnerable --include-transitive`: **không có gói lỗi** ở cả 5 project (Api, Service, Repository, UnitTests, IntegrationTests). S-06 cũ đã xong.
- `npm audit --omit=dev` (frontend): **0 lỗ hổng** (50 gói production).
- `npm audit` đầy đủ, gồm gói dev: 22 lỗ hổng (2 critical: `vitest`/`tinypool` — prototype pollution → RCE; 20 moderate: `glob`, `minimatch`, `@angular/cli` → `pacote`…). Chỉ là công cụ build/test, không vào bản build. Xem L-08.

### Đã kiểm tra và đạt
- **JWT** (`Auth/AuthSetup.cs:36-93`):
  - `MapInboundClaims=false`, `ValidateLifetime=true`, `RequireExpirationTime=true`, ClockSkew ≤ 300 s.
  - `ValidAlgorithms` cố định (HS256 → `HmacSha256` + khóa ≥ 32 byte; RS256 → `RsaSha256` + Authority), nên không nhầm được thuật toán.
  - Ngoài Development, thiếu Issuer/Audience thì không khởi động (`:31-34`).
  - Token qua query `access_token` chỉ nhận cho path `/hubs/chat` (`:82-91`).
- **/dev/token** (`Auth/AuthOptions.cs:29-34`, `Program.cs:233-240`):
  - Chỉ bật khi đủ cả 4 điều kiện: Development + `DevAuth:Enabled` + `PhongTot:UseFake` + khóa bắt đầu bằng `DEV-ONLY-`.
  - Token dev dùng issuer riêng `https://dev.chat.phongtot.local`, issuer này chỉ được thêm vào `ValidIssuers` khi dev bật.
  - Khóa trong `appsettings.Development.json:6,13`, `docker-compose.dev.yml:15-16`, `ci.yml:143-144` đều có tiền tố `DEV-ONLY-`.
  - nginx (`:114-120`) và IIS (`web.config:36-45`) chặn `/dev/`, `/swagger`, `/scalar`, `/hangfire`.
- **AppType / admin**:
  - Header `X-App-Type`/`?app=` luôn được kiểm role.
  - App Admin chỉ cho role trong `Auth:AdminRoles` (mặc định Admin, Manager — `ChatIdentity.cs:89-109`).
  - Role Work khác không còn được làm admin (S-03 đã sửa).
- **IDOR / ChatPolicy**: mọi use case đọc/gửi đều gọi `ChatPolicy` trước khi truy vấn dữ liệu.
  - `GetConversation.cs:15-19`, `GetConversationRoom.cs:79-83`, `GetMessages.cs:116-120`, `SendMessage.cs:39-61`: kiểm `ClientMsgId` trùng SAU `CanRead`/`CanSend`. `replyTo` phải cùng hội thoại (`:69-76`).
  - `MarkRead.cs:145-151`: chỉ thành viên. `NotifyTyping.cs:184-188`: dùng `CanSend`.
  - File: `GetDownloadUrl.cs:246-262`, `SignFileUrls` (`:298-313`), `ServeFile.cs:18-68`. ServeFile kiểm HMAC, rồi participant bị Banned, rồi `CanRead`, rồi attachment còn hiển thị.
  - Người ngoài nhận 404.
  - Admin endpoints: group `/api/admin` có `RequireAuthorization(ChatAdmin)` (`AdminEndpoints.cs:15-16`), và mọi handler admin gọi lại `AdminGuard`.
  - Customer → Host bị chặn (`ChatPolicy.cs:18-26`, `StartConversation.cs:95-100`). `ParticipantResolver` kiểm tài khoản đích thật sự có vai trò đó qua pfr-api.
- **Banned** (S-02 đã sửa):
  - `EnsureParticipant.cs:196-199` trả `participant_banned`.
  - `CanRead`/`CanSend` xét `IsBanned`.
  - Khi cấm: `ForceLogoutAsync` xoá cache Actor rồi `registry.AbortAll` (`SignalRNotifier.cs:114-118`).
- **Hub** (`Hubs/ChatHub.cs`):
  - `[Authorize(ChatUser)]`. Group `conv:*` chỉ gồm hội thoại của chính mình (`:60-65`).
  - `JoinConversation` qua `WatchConversationAsync` (admin + audit).
  - Mọi method gọi `EnsureActiveAsync`, gồm kiểm hạn token và rate limit (`:139-163`).
  - `CloseOnAuthenticationExpiration=true` (`Program.cs:225`). `EnableDetailedErrors` chỉ bật ở Development. Tin tối đa 64 KB.
- **Audit admin đọc hội thoại** (S-05 đã sửa): `MonitorReadAuditor` ghi `monitor_read` cho GetConversation, GetMessages và download.
- **File**:
  - Magic bytes + whitelist brand MP4 (`FileSignature.cs:94-142`, S-08). Thumbnail cũng đi qua `StoreAsync` + nhận dạng.
  - `StorageKey.TryParse` dùng whitelist ký tự, cấm `..` và `\` (`StorageKey.cs:31-51`). `LocalDiskStorage.Resolve` kiểm full path nằm trong root. Ghi file bằng `FileMode.CreateNew`.
  - HMAC-SHA256 trên `key|p|exp|dl`, so sánh bằng `FixedTimeEquals` (`HmacFileUrlSigner.cs:51-74`).
  - `/files/*` có `nosniff` + `CSP: default-src 'none'; sandbox` (`FileEndpoints.cs:167-169`, nginx `:92-112`). Content-Type ánh xạ cố định. Content-Disposition tạo qua `SetHttpFileName`.
  - tus: chủ upload gắn vào `OnCreateComplete`/`OnAuthorize`, tắt concatenation (`TusEndpoints.cs:312-363`, S-10).
- **SQL**:
  - Dapper chỉ ghép các đoạn SQL hằng (`ConversationRepository.cs:164-219`, `AdminRepository.cs:36-47`). Mọi giá trị là tham số. LIKE có `ESCAPE` (`RepositoryBase.cs:31-66`).
  - Không có `FromSqlRaw`/`ExecuteSqlRaw`.
  - Gọi pfr-api: base URL lấy từ cấu hình, tham số qua `Uri.EscapeDataString` → không có SSRF.
- **XSS**:
  - Không có `innerHTML`, `bypassSecurityTrust*`, `DomSanitizer`, `eval` trong `apps/` và `libs/`. Nội dung tin, preview và `replyTo` render bằng interpolation Angular. `[href]`/`[src]` đi qua sanitizer của Angular.
  - `window.open` luôn có `noopener` và tham số có `encodeURIComponent`.
  - Tin bị ẩn được che cả `Content`, `Payload`, `ReplyTo` (`MessageDto.cs:40-50`). Preview reply của tin gốc đã ẩn → `Unavailable` (`MessageRepository.cs:156-165`).
- **pt-bridge / WebView**:
  - Token chỉ giữ trong closure (`pt.ts:197-219`). Không có localStorage/sessionStorage. Không đọc token từ URL: `launch-options.ts` chỉ đọc `app`/`embed`.
  - `isTrustedMessageEvent` từ chối `source` khác window và kiểm origin (`bridge.ts:170-177`).
  - RN sample: `originWhitelist=[CHAT_ORIGIN]`, `onMessage` kiểm `nativeEvent.url` (`useChatBridge.ts:94`).
  - `dev-session.ts` chỉ được import khi `isDevMode()` (`main.ts` của cả hai app). Bản build production (`build:host`) không có bảng chọn người dùng mẫu và không có sourcemap.
- **ProblemDetails**: `ChatExceptionHandler` chỉ trả `title/code/traceId`, không có stack trace hay message ngoại lệ (`Middleware/ChatExceptionHandler.cs:115-147`).
- **Log**:
  - Request log chỉ ghi `RequestPath`. `Microsoft.AspNetCore` để mức Warning.
  - Log pfr-api cắt query. Không log nào ghi nội dung tin hay token. nginx cắt query của `/hubs/chat` và `/files/`.
  - Đã quét `backend/src/PhongTot.Chat.Api/logs/*.log` (10 file): không có `access_token=`, JWT hay `sig=`.
- **Bí mật**:
  - `appsettings.json` (production) để trống các khóa.
  - `.mcp.json`, `.cursor/mcp.json`, `.vscode/mcp.json` không chứa bí mật. DAB đọc `@env('SQL_DEV_CONN')`, chỉ đọc, tắt create/update/delete/execute.
  - CI dùng khóa `DEV-ONLY-ci-…` và mật khẩu `Ci_Only_…`. Script backup/dev đọc từ biến môi trường.
  - `docker-compose.yml` dùng `:?` để bắt buộc khai báo khóa, mặc định Production, bind `127.0.0.1`.
- **CORS**: chỉ các origin cụ thể, không có `*` (`Program.cs:96-102`). Xác thực bằng Bearer, không dùng cookie.
- **ForwardedHeaders**: chỉ tin proxy được khai báo (`Program.cs:105-124`). Rate limit theo user hoặc IP thật.

---

## 2. Bảng phát hiện (xếp theo mức độ)

| ID | Mức | Tiêu đề | Vị trí chính |
|---|---|---|---|
| H-01 | **Cao** | Production chấp nhận khóa JWT/HMAC mẫu `DEV-ONLY-…` công khai trong repo → giả mạo token Admin | `.env.example:25,41`; `docker-compose.yml:52,61,72`; `Auth/AuthSetup.cs:66-76`; `HmacFileUrlSigner.cs:32-36` |
| M-01 | Trung bình | Giao diện `/` và `/admin/` không có CSP và không chống clickjacking (`frame-ancestors`/`X-Frame-Options`) | `Hosting/FrontendHosting.cs:76-94`; `deploy/nginx/chat.phongtot.com.conf:54-56`; `deploy/iis/web.config:49-55` |
| M-02 | Trung bình | Không có hạn mức dung lượng upload / không kiểm chỗ trống trước khi ghi → một tài khoản làm đầy đĩa | `Endpoints/RateLimitPolicies.cs:36-38`; `FileEndpoints.cs:69-73`; `TusEndpoints.cs:293-297`; `Options/ApiStorageOptions.cs:22` (không dùng khi ghi) |
| M-03 | Trung bình | Khóa HS256 dùng chung với pfr-api (pfr-api không kiểm `exp`) — rủi ro kiến trúc còn mở (S-15) | `Auth/AuthSetup.cs:66-76`; ADR-0003 |
| L-01 | Thấp | `/health/ready` ẩn danh lộ thông tin đĩa; `/metrics` ẩn danh khi không đi qua nginx (IIS/Kestrel trực tiếp) | `Program.cs:204-214`; `Middleware/StorageHealthCheck.cs:20-25,41-53`; `docker-compose.yml:76`; `web.config` (không chặn `/metrics`) |
| L-02 | Thấp | Chạy docker sau nginx: `KnownProxies=127.0.0.1` không khớp IP bridge Docker → mọi request `/files` dùng chung một bucket rate limit, IP log sai | `appsettings.json:89-93`; `RateLimitPolicies.cs:39-41` |
| L-03 | Thấp | `.gitignore` chưa chặn `.env.*` (`.env.production`, `.env.staging`), `appsettings.Production.json`/`Staging.json`, `*.pfx`/`*.pem`/`*.key` | `.gitignore:20-25`; `.dockerignore` tương tự |
| L-04 | Thấp | `isChatApiRequest` so khớp theo tiền tố chuỗi (S-16 còn mở) | `frontend/libs/chat-core/src/auth/auth-token.provider.ts:39-44` |
| L-05 | Thấp | Font Google tải từ CDN ngoài, không có SRI; gây khó khi siết CSP và lộ Referer/IP người dùng cho bên thứ ba | `frontend/apps/chat-web/src/index.html:9-11`; `frontend/apps/admin/src/index.html:8-10` |
| L-06 | Thấp | Container: mã ứng dụng thuộc sở hữu user runtime (`--chown=app:app`) → tiến trình bị chiếm có thể sửa DLL/wwwroot | `backend/src/PhongTot.Chat.Api/Dockerfile:39` |
| L-07 | Thấp | Compose Production: mặc định CORS `localhost:4200/4300` + `AllowCredentials`; mặc định login `sa` (S-14 còn một phần) | `docker-compose.yml:56,78-79`; `appsettings.Development.json:3` |
| L-08 | Thấp | Gói dev có lỗ hổng: `vitest`/`tinypool` (critical, RCE qua prototype pollution), `glob`/`minimatch`/`pacote` (moderate) | `frontend/package-lock.json` (kết quả `npm audit`) |
| L-09 | Thấp | MCP `@playwright/mcp@latest`, `@angular/cli` qua `npx -y` không ghim phiên bản (rủi ro chuỗi cung ứng trên máy dev) | `.mcp.json:17`; `.cursor/mcp.json`; `.vscode/mcp.json` |
| L-10 | Thấp | `AllowedHosts: "*"` ở production | `appsettings.json:78` |

---

## 3. Chi tiết

### H-01 — Cao — Production chấp nhận khóa mẫu `DEV-ONLY-…` công khai trong repo
- **CWE**: CWE-798 (khóa cứng), CWE-1188 (cấu hình mặc định không an toàn), CWE-287.
- **Đường đi nguồn → điểm nguy hiểm**:
  1. Giá trị mẫu cho chế độ "Production cục bộ" nằm sẵn trong repo:
     - `.env.example:25`: `JWT_SIGNING_KEY=DEV-ONLY-place…` (≥ 32 byte).
     - `.env.example:41`: `FILES_URL_SIGNING_KEY=DEV-ONLY-place…`.
     - Hướng dẫn ở dòng 1-6 là `cp .env.example .env` rồi `docker compose up`.
  2. `docker-compose.yml:52` đặt `ASPNETCORE_ENVIRONMENT: Production`. Các dòng `:61`, `:72` nạp các khóa đó: `:?` chỉ bắt buộc khóa KHÁC RỖNG, không chặn khóa mẫu.
  3. `Auth/AuthSetup.cs:66-76` chỉ kiểm `key.Length >= 32`. `HmacFileUrlSigner.cs:32-36` cũng vậy. Không chỗ nào ngoài Development từ chối khóa có tiền tố `DEV-ONLY-`: `DevAuthOptions.RequiredKeyPrefix` chỉ được dùng để BẬT `/dev/token`, không dùng để CHẶN ở Production.
- **Khai thác**:
  - Ai đó dựng staging hoặc production từ `.env.example` mà không đổi khóa (rất dễ xảy ra, vì compose khởi động "xanh").
  - Kẻ tấn công lấy khóa mẫu từ repo, tự ký JWT HS256 với `iss=aud=https://phongtot.com`, `nameid` bất kỳ, `roles=["Admin"]`, `exp` tương lai. Gửi kèm `X-App-Type: admin` (hoặc `?app=admin` cho Hub).
  - Kết quả: toàn quyền admin chat. Đọc mọi hội thoại riêng tư, tải mọi file, cấm người dùng, gửi broadcast tới toàn bộ thiết bị.
  - Cùng khóa đó, kẻ tấn công còn ký được URL `/files` cho bất kỳ `participantId`.
- **Bản vá đề xuất**:
  1. Trong `AddChatAuthentication` và `AddChatService`: nếu `!environment.IsDevelopment()` thì ném lỗi khi khởi động khi `Jwt:SigningKey` hoặc `Files:UrlSigningKey` bắt đầu bằng `DEV-ONLY-` hoặc chứa `placeholder`/`ChangeMe`. Có thể so thêm với SHA-256 của các khóa mẫu đã biết.
  2. `.env.example`: để TRỐNG `JWT_SIGNING_KEY`, `FILES_URL_SIGNING_KEY` (compose `:?` sẽ buộc phải nhập), kèm hướng dẫn `openssl rand -base64 48`.
  3. Thêm integration test: khởi động ở Production với khóa `DEV-ONLY-…` thì phải thất bại.
- **Người sửa**: backend-dotnet (1, 3), devops-engineer (2).

### M-01 — Trung bình — Giao diện không có CSP, không chống clickjacking
- **CWE**: CWE-1021 (clickjacking), CWE-693.
- **Vị trí**:
  - `Hosting/FrontendHosting.cs:76-94`: `OnPrepareResponse` chỉ đặt `nosniff` + Cache-Control.
  - nginx `:54-56`: chỉ có HSTS, nosniff, Referrer-Policy.
  - IIS `web.config:49-55`: chỉ có nosniff, HSTS.
  - Theo ADR-0020, `/admin/` giờ được phục vụ công khai cùng origin với API.
- **Khai thác**:
  - Trang lạ nhúng `https://chat.phongtot.com/admin/` trong iframe vô hình và dụ admin đang đăng nhập bấm vào nút khóa hội thoại, cấm tài khoản hoặc gửi broadcast.
  - Rủi ro tăng khi có `webSessionTokenUrl` dùng cookie (hiện vẫn là `null`, xem `app.config.ts`).
  - Thiếu CSP nghĩa là nếu sau này xuất hiện một lỗi XSS, mã độc lấy được token trong bộ nhớ và gọi API tùy ý.
- **Bản vá**: trong `StaticOptions` (cho `*.html`) và cho fallback `/admin/{*path}` thêm:
  - `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src https://fonts.gstatic.com; img-src 'self' data: blob: <miền ảnh pfr>; media-src 'self' blob:; connect-src 'self' wss://chat.phongtot.com; frame-ancestors 'none'; base-uri 'self'; object-src 'none'`
  - `/admin/`: `frame-ancestors 'none'` + `X-Frame-Options: DENY`.
  - `/` (chat-web): `frame-ancestors` chỉ gồm các domain Phòng Tốt được phép nhúng.
  - Thêm `Permissions-Policy` (geolocation=(self), camera=()…).
  - Đặt ở middleware để áp dụng cả khi chạy sau IIS.
- **Người sửa**: backend-dotnet (FrontendHosting), devops-engineer (nginx/IIS), frontend-angular (rà inline style/script để CSP không làm vỡ giao diện).

### M-02 — Trung bình — Không có hạn mức dung lượng upload
- **CWE**: CWE-400, CWE-770.
- **Đường đi**:
  - `POST /api/files` (`FileEndpoints.cs:69-73`) cho phép thân request tới `MaxVideoBytes + 2MB`, khoảng 102 MB.
  - Rate limit `Upload` là 120 request/phút/người (`RateLimitPolicies.cs:36-38`). tus giữ file tạm 24 h (`TusEndpoints.cs:293-297`). File chưa gắn tin chỉ được dọn sau `OrphanHours=24`.
  - `MinFreeSpaceRatio` chỉ được health check đọc, không được dùng khi ghi file.
- **Khai thác**: một tài khoản bất kỳ có hội thoại Support của chính mình có thể upload liên tục, lý thuyết khoảng 12 GB/phút, làm đầy `Storage:RootPath`. Hệ quả là upload của mọi người dùng lỗi, và nếu chung ổ thì log/SQL cũng bị ảnh hưởng.
- **Bản vá**:
  - Hạn mức theo participant: ví dụ ≤ 1 GB/ngày và ≤ N attachment `Pending`.
  - Trước khi ghi, từ chối (507/503) khi chỗ trống < `MinFreeSpaceRatio`.
  - Hạ rate limit upload (ví dụ 20/phút). Rút `OrphanHours` và hạn tus xuống vài giờ.
- **Người sửa**: backend-dotnet.

### M-03 — Trung bình — Khóa HS256 dùng chung với pfr-api (rủi ro kiến trúc)
- **Vị trí**: `Auth/AuthSetup.cs:66-76`, ADR-0003. Theo ghi nhận, pfr-api không kiểm `exp`.
- **Nội dung**:
  - Dịch vụ chat giữ khóa đủ để TẠO token cho toàn hệ Phòng Tốt. Lộ khóa từ chat (biến môi trường, dump tiến trình, H-01) đồng nghĩa với chiếm toàn hệ.
  - Đây là rủi ro đã được chấp nhận theo ADR, nhưng phải có kế hoạch xử lý.
- **Bản vá**:
  - Lộ trình chuyển SSO sang RS256/JWKS (code chat đã hỗ trợ `Jwt:Algorithm=RS256`).
  - Ngắn hạn: khóa chỉ nằm trong secret store của máy chủ. Báo chủ pfr-api bật `ValidateLifetime`.
- **Người sửa**: Tech Lead / chủ hệ SSO.

### L-01 — Thấp — Health/metrics ẩn danh
- `/health/ready` (`Program.cs:205-209`) trả `freeBytes/totalBytes/freeRatio` cùng mô tả từng check.
- `/metrics` (`:211-214`) bật ở `docker-compose.yml:76`. nginx giới hạn IP (`:123-128`), nhưng IIS và truy cập thẳng Kestrel thì không.
- **Sửa**: `/health/ready` chỉ trả status khi không phải mạng nội bộ (hoặc `RequireHost`/policy theo IP). `/metrics` thêm `.RequireHost("localhost")` hoặc policy IP. IIS thêm `ipSecurity` cho `/metrics`.

### L-02 — Thấp — KnownProxies không khớp khi chạy docker
- `appsettings.json:89-93` chỉ tin `127.0.0.1`. Khi nginx trên host proxy vào container (cổng `127.0.0.1:8080`), IP nguồn là gateway Docker (172.x). Header X-Forwarded-For bị bỏ qua, nên partition `ip:*` của `/files` (600/phút, `RateLimitPolicies.cs:39-41`) dùng chung cho toàn bộ người dùng.
- **Sửa**: compose đặt `ForwardedHeaders__KnownNetworks__0=172.16.0.0/12` (hoặc subnet của network compose). Ghi rõ trong OPERATIONS.

### L-03 — Thấp — `.gitignore` còn hở
- Chỉ chặn `.env`, `*.env.local`, `appsettings.*.local.json` (`.gitignore:20-25`). Đã kiểm bằng `git check-ignore`: `.env.production`, `backend/.../appsettings.Production.json`, `*.pfx` KHÔNG bị chặn.
- **Sửa**: thêm `.env.*` + `!.env.example`, `appsettings.Production.json`, `appsettings.Staging.json`, `*.pfx`, `*.p12`, `*.pem`, `*.key`, `secrets*.json`. Thêm tương tự vào `.dockerignore`. Cân nhắc thêm gitleaks vào husky/CI.

### L-04 — Thấp — `isChatApiRequest` theo tiền tố
- `auth-token.provider.ts:39-44`: `url.startsWith(config.apiBaseUrl)`. Nếu sau này đặt `apiBaseUrl='https://chat.phongtot.com'` thì URL `https://chat.phongtot.com.evil.tld/...` cũng được gắn Bearer.
- Hiện tại `apiBaseUrl=''` (cùng origin) nên chưa khai thác được.
- **Sửa**: so khớp bằng `new URL(url, location.href).origin === new URL(apiBaseUrl).origin` và path bắt đầu bằng `/api/`.

### L-05 — Thấp — Font từ CDN ngoài
- `index.html` của cả hai app nạp `fonts.googleapis.com` (chat-web `:9-11`, admin `:8-10`).
- **Sửa**: tự host Montserrat trong `design-tokens`/assets (CSP gọn hơn, không phụ thuộc bên thứ ba).

### L-06 — Thấp — Quyền sở hữu file trong image
- `Dockerfile:39` `COPY --from=build --chown=app:app /app/publish .`
- **Sửa**: để root sở hữu `/app` (chỉ đọc). Chỉ `chown` `/var/lib/phongtot-chat/storage` và `/app/logs`, như đã làm ở dòng 37.

### L-07 — Thấp — Mặc định compose
- `docker-compose.yml:78-79` mặc định CORS `http://localhost:4200/4300` ngay cả ở Production.
- `:56` mặc định `User Id=sa` khi không đặt `SQL_APP_USER`.
- `appsettings.Development.json:3` dùng `sa` với mật khẩu dev mẫu (chỉ dev, không phải bí mật thật).
- **Sửa**: mặc định CORS rỗng ở Production (ADR-0020 đã cùng origin). Bắt buộc `SQL_APP_USER` (`:?`). dba cung cấp script tạo `chat_app`.

### L-08 — Thấp — Phụ thuộc dev có lỗ hổng
- `npm audit` (đủ gói): `vitest` và `tinypool` critical, cùng 20 gói moderate (`glob`, `minimatch`, `@angular/cli` → `pacote`, `sigstore`…). Không nằm trong bản build production (`--omit=dev`: 0 lỗ hổng).
- **Sửa**: nâng `vitest`/`@vitest/*` lên bản đã vá, `npm audit fix`. CI chạy `npm audit --omit=dev --audit-level=high` và `dotnet list package --vulnerable` (fail khi có lỗi).

### L-09 — Thấp — MCP không ghim phiên bản
- `.mcp.json:17` `@playwright/mcp@latest`. `npx -y @angular/cli mcp` cũng không ghim phiên bản (lặp lại ở `.cursor/mcp.json`, `.vscode/mcp.json`).
- **Sửa**: ghim phiên bản cụ thể.

### L-10 — Thấp — `AllowedHosts: "*"`
- `appsettings.json:78`. URL file dùng `PublicBaseUrl` hoặc đường dẫn tương đối nên hiện chưa có điểm nào bị Host header poisoning.
- **Sửa**: đặt `AllowedHosts=chat.phongtot.com;localhost` ở production.

### Ghi chú thiết kế (chưa phải lỗ hổng)
- `PayloadNormalizer.NormalizeAppointmentAsync`/`NormalizeDepositAsync` (`PayloadNormalizer.cs:139-178`) lấy lịch hẹn/phiếu cọc chỉ theo id, KHÔNG kiểm người gửi có liên quan.
  - Hiện gateway thật trả `null` (`PfrRoomCatalog.cs:188-206`) nên chưa khai thác được.
  - Khi nối API pfr thật: phải kiểm phiếu cọc/lịch hẹn thuộc người gửi hoặc người nhận. Nếu không, đây sẽ là IDOR lộ `customerName`/`amount`.
- `SignFileUrlsAsync` không ghi `monitor_read` khi admin ký key của hội thoại không phải thành viên. Rủi ro thấp, vì để có key admin phải đọc tin trước, và bước đó đã được audit.

---

## 4. Đối chiếu đợt 19/11

| Mục cũ | Trạng thái |
|---|---|
| S-01 `/dev/token` | Đã sửa (4 điều kiện + issuer riêng + nginx/IIS chặn) |
| S-02 Banned | Đã sửa |
| S-03 Role Work = admin | Đã sửa (`Auth:AdminRoles`) |
| S-04 Hub hết hạn | Đã sửa (`CloseOnAuthenticationExpiration`) |
| S-05 Audit admin đọc | Đã sửa (`monitor_read`) |
| S-06 NuGet lỗi | Đã sửa (0 gói lỗi) |
| S-07 Issuer rỗng | Đã sửa |
| S-08 Polyglot ftyp + CSP `/files` | Đã sửa |
| S-09 File của tin đã ẩn | Đã sửa (`AttachmentAccess`) |
| S-10 tus không gắn chủ | Đã sửa |
| S-11 Payload location 500 | Đã sửa |
| S-12 Rate limit / ForwardedHeaders | Phần lớn đã sửa; còn L-02 (docker) |
| S-13 nginx tus + dev paths | Đã sửa |
| S-14 Compose `sa`/0.0.0.0 | Bind 127.0.0.1 đã sửa; `sa` mặc định còn (L-07) |
| S-15 Khóa dùng chung | Còn mở (M-03) |
| S-16 `isChatApiRequest` | Còn mở (L-04) |

---

## 5. Phải sửa trước khi lên production

1. **H-01**: ngoài Development, từ chối khởi động khi `Jwt:SigningKey`/`Files:UrlSigningKey` có tiền tố `DEV-ONLY-` hoặc là giá trị mẫu. Xoá giá trị khóa mẫu khỏi phần "Production" của `.env.example`. Tạo khóa thật ngẫu nhiên ≥ 48 byte trong secret store.
2. **M-01**: thêm CSP + `frame-ancestors` (admin: `'none'`) + `X-Frame-Options` cho HTML ở `/` và `/admin/` (FrontendHosting, cùng nginx/IIS).
3. **M-02**: hạn mức upload theo người dùng + kiểm chỗ trống trước khi ghi. Rút hạn file mồ côi và file tus tạm.
4. **L-01 / L-02 / L-07 / L-10** (cấu hình triển khai):
   - Chặn `/metrics` và rút gọn `/health/ready` cho người ngoài.
   - Khai báo `KnownNetworks` đúng hạ tầng.
   - CORS production rỗng hoặc đúng domain.
   - Login SQL riêng (`chat_app`), không dùng `sa`.
   - `AllowedHosts` cụ thể.
5. **L-03**: bổ sung `.gitignore`/`.dockerignore` trước khi có file cấu hình production thật trên máy dev.
6. Thống nhất với chủ SSO về **M-03**: lộ trình lên RS256 và pfr-api bật kiểm `exp`.
