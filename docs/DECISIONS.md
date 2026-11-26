# DECISIONS — Nhật ký quyết định

> Mỗi dòng là một quyết định; chi tiết ở `docs/adr/`. Quyết định **ghi đè PROMPT** được đánh dấu ⚠.
> Thêm thư viện mới: thêm vào `Directory.Packages.props` **và** một dòng ở mục "Thư viện" bên dưới.
> Agent khác muốn thêm quyết định: ghi vào handoff, `solution-architect` cập nhật file này.

## Quyết định kiến trúc

| ID | Ngày | Quyết định | ADR | Ghi đè PROMPT |
|---|---|---|---|---|
| D-001 | 2026-11-19 | Backend **.NET 8** (`net8.0`) theo yêu cầu người dùng, đồng bộ pfr-api. `TargetFramework` chỉ ở `Directory.Build.props`. **Rủi ro: .NET 8 EOL 10/11/2026** — nâng cấp = đổi 1 dòng + gói 10.x | [0002](adr/0002-dotnet8-thay-dotnet10.md) | ⚠ mục 1 (.NET 10) |
| D-002 | 2026-11-19 | Modular monolith, Clean Architecture 4 lớp, CQRS nhẹ, không MediatR | [0001](adr/0001-modular-monolith-clean-architecture.md) | — |
| D-003 | 2026-11-19 | Liên thông pfr-api: JWT HS256 `iss=aud=https://phongtot.com`, validate `exp`; UserId=`sub`??`nameid`, tên=`name`??`given_name`??`unique_name`; AppType từ claim `app` → `X-App-Type`/query `app` có kiểm tra role → suy từ role; `IUserDirectory` gọi `/User/GetProfile` | [0003](adr/0003-lien-thong-pfr-api.md) | ⚠ mục 5 (claim `sub`/`app`/`name`) |
| D-004 | 2026-11-19 | `IChatDbContext` không lộ `DbSet`/`IQueryable` — Application không tham chiếu EF Core | [0004](adr/0004-ichatdbcontext-khong-lo-dbset.md) | — |
| D-005 | 2026-11-19 | `SignalRNotifier` đặt ở **Api** (cần `IHubContext<ChatHub>`) | [0005](adr/0005-signalrnotifier-o-api.md) | ⚠ mục 2A.1 (vị trí file) |
| D-006 | 2026-11-19 | URL file `/files/{key}?p=&exp=&sig=&dl=` — HMAC trên `key\|p\|exp\|dl`, hạn 15 phút, kiểm tra thành viên theo `p` | [0006](adr/0006-url-file-ky-theo-participant.md) | ⚠ mục 9 (thêm `p`) |
| D-007 | 2026-11-19 | `Conversation.Id` sinh bằng `SequentialGuid` phía app (`ValueGeneratedNever`) | [0007](adr/0007-conversation-id-sequentialguid.md) | ⚠ mục 6.1 (`DEFAULT NEWSEQUENTIALID()` chỉ còn là dự phòng) |
| D-008 | 2026-11-19 | `libs/api-client` sinh bằng NSwag từ spec Swashbuckle (`gen:api`); chưa sinh được vì máy dev chưa có node | [0008](adr/0008-api-client-nswag.md) | — |
| D-009 | 2026-11-19 | SignalR một máy chủ, presence in-memory, sẵn sàng Redis/Azure SignalR | [0009](adr/0009-signalr-khong-redis.md) | — |
| D-010 | 2026-11-19 | File trên ổ đĩa máy chủ (`LocalDiskStorage`), sẵn sàng MinIO giữ nguyên key | [0010](adr/0010-file-o-dia-may-chu.md) | — |
| D-011 | 2026-11-19 | Frontend: **Angular CLI multi-project (không Nx)**, Angular 20; ranh giới lib bằng `no-restricted-imports` | [0011](adr/0011-frontend-angular-cli-workspace.md) | ⚠ 16.3 (`@nx/enforce-module-boundaries` → ESLint) |
| D-012 | 2026-11-19 | Hội thoại admin↔user của **chung đội hỗ trợ**: PairKey `0:{targetId}:{ctxType}:{ctxId}`; admin gửi được vào Support hoặc Direct có thành viên Admin, không thêm thành viên vào Direct (TL #2, #13) | [0012](adr/0012-pairkey-chung-doi-admin.md) | ⚠ 6.1 (công thức PairKey) |
| D-013 | 2026-11-19 | Transaction an toàn khi retry: mọi thay đổi aggregate trong lambda, bắt đầu `ClearTracking()` + tải lại + kiểm tra lại policy (TL #17) | [0013](adr/0013-transaction-an-toan-khi-retry.md) | — |
| D-014 | 2026-11-19 | Enum trong JSON body là **số**; query string nhận số hoặc tên không phân biệt hoa thường (TL #20) | [0014](adr/0014-enum-json-dang-so.md) | — |
| D-015 | 2026-11-19 | `/dev/token` chỉ bật khi Development + `DevAuth:Enabled` + `PhongTot:UseFake` + khóa `DEV-ONLY-`; issuer dev riêng `https://dev.chat.phongtot.local` (TL #26) | [0015](adr/0015-dev-token-cung-hoa.md) | ⚠ 15 (thêm điều kiện) |
| D-016 | 2026-11-19 | Banned không đọc/gửi/tải file (403 `participant_banned`); Restricted đọc được, không gửi; `CheckSend`, `CanReport/CanBlock/CanModerate/CanMonitor`; Hub `CloseOnAuthenticationExpiration`; audit `monitor_read` (TL #1, #3, #25, #27, #29, #30) | [0016](adr/0016-quyen-theo-trang-thai-participant.md) | — |
| D-017 | 2026-11-19 | App Admin chỉ cho role trong `Auth:AdminRoles` (mặc định `Admin`, `Manager`) — TẠM, chờ Q-04 (TL #28) | [0017](adr/0017-admin-roles.md) | ⚠ 5 (`role=admin`) |
| D-018 | 2026-11-19 | `.cs` dùng LF (`.editorconfig` + `.gitattributes`); tooling commit npm ở gốc (husky, lint-staged, commitlint, prettier) (TL #10) | [0018](adr/0018-xuong-dong-lf-va-tooling-commit.md) | — |

## Quyết định vận hành / hợp đồng (Tech Lead vòng 1 — `docs/handoff/20261119-tech-lead-decisions-1.md`)

| ID | TL # | Quyết định | Ghi chú |
|---|---|---|---|
| D-019 | 9 | Upload tus ở **`/api/files/tus`** (theo PROMPT), không dùng `/api/uploads` | devops sửa nginx/compose |
| D-020 | 11 | Máy dev **có** runtime .NET 8.0.34 — không cần `DOTNET_ROLL_FORWARD` (briefing ghi sai) | AGENTS.md đã cập nhật |
| D-021 | 12 | Tên cấu hình: `ConnectionStrings:ChatDb`, `Storage:RootPath`, `Storage:UseXAccelRedirect`, `Files:UrlSigningKey`, Swagger `/swagger/v1/swagger.json`, `gen:api` đọc env `OPENAPI_URL` | ADR-0006/0008 đã chỉnh |
| D-022 | 5 | Thêm `ChatParticipants.UserName NVARCHAR(100) NULL` (claim `unique_name`); `IUserDirectory.GetProfileAsync(string? userId, string? userName, ct)` — có userName → `/User/GetProfile?userName=`, không thì tra Autocomplete/SearchUser; lỗi → null | ⚠ 6.1 (thêm cột) |
| D-023 | 6 | JWT: MỘT scheme JwtBearer; `Jwt:Issuers[]` → `ValidIssuers`; `Algorithm=HS256` dùng `SigningKey`, `RS256` dùng `Authority` (JWKS). Không làm nhiều scheme | ⚠ 5 (gộp multi-scheme thành ValidIssuers) |
| D-024 | 4 | SendMessage kiểm tra trùng `ClientMsgId` SAU `CanRead`/`CanSend` | — |
| D-025 | 7 | SignFileUrls: tối đa 100 key và 20 hội thoại khác nhau/lần; `StorageKey.TryParse` whitelist ký tự, cấm `..`/`\`; `LocalDiskStorage` kiểm tra full path nằm trong `RootPath` | — |
| D-026 | 15, 16 | pt-bridge: web xin token bằng `auth:expired`, native trả `auth:token` (2 lần liên tiếp → native làm mới qua SSO); `media:pick` thêm `conversationId?` (tương thích ngược) | ⚠ 12 (thêm trường tuỳ chọn) |
| D-027 | 18 | `RoomInfo` thêm `BrokerUserName`/`HostUserName`; `ParticipantResolver` tra `UserId` (nameid) qua `GetProfileAsync(null, userName)` trước khi tạo participant | vòng sửa; liên quan Q-06/Q-07 |
| D-028 | 19 | Ẩn tin cuối → `LastMessagePreview` = "Tin nhắn đã bị ẩn" | — |
| D-029 | 21 | Lệch hợp đồng FE/BE: **backend (có test) là nguồn sự thật**, frontend sửa theo; presence dùng field `isOnline`; logic quyền của Hub `Typing` và tus `OnBeforeCreate` chuyển vào handler Application | AGENTS.md mục 1 |
| D-030 | 22 | Tương phản WCAG vs mockup: tạm giữ mockup, chờ người dùng | — |
| D-031 | 23, 24 | Mã HTTP: tạo hội thoại mới `201`, dùng lại `200`; upload sai định dạng `415`, quá cỡ `413`; download-url của người ngoài hội thoại `404` (không lộ sự tồn tại) | AGENTS.md mục 2 |
| D-032 | 25 | Token hết hạn trong Hub: gửi `forceLogout("token_expired")` → ném `HubException("token_expired")` → Abort; client xử lý cả hai | ADR-0016 |
| D-033 | 31 | Nâng OpenTelemetry lên bản vá tương thích net8 (1.9.0 có lỗ hổng); chạy `dotnet list package --vulnerable --include-transitive` | backend-dotnet sửa `Directory.Packages.props` |

## Thư viện (ngoài danh sách PROMPT mục 1 hoặc cần lưu ý)

| Gói | Phiên bản | Lý do |
|---|---|---|
| `Microsoft.Data.SqlClient` | 5.2.2 | Kết nối cho Dapper (`DapperReadDb`) |
| `Swashbuckle.AspNetCore` | 6.9.0 | .NET 8 không có trình sinh OpenAPI built-in; cần spec cho NSwag + Scalar (ADR-0008) |
| `Microsoft.AspNetCore.OpenApi` | 8.0.11 | Metadata `WithOpenApi()` cho Minimal API (không sinh document trên net8) |
| `AspNetCore.HealthChecks.SqlServer`, `.Hangfire` | 8.0.x | `/health/ready` kiểm tra SQL Server, Hangfire (PROMPT 3.2) |
| `OpenTelemetry.*` | 1.9.0 → **phải nâng** (D-033) | `/metrics` (PROMPT 3.2) |
| npm gốc: `husky`, `lint-staged`, `@commitlint/*`, `prettier` | 9 / 15 / 19 / 3 | Hook commit + Conventional Commits (PROMPT 16.3) — ADR-0018 |
| `OpenTelemetry.Exporter.Prometheus.AspNetCore` | **1.9.0-beta.2** | Bản prerelease duy nhất của exporter này; có cờ tắt `/metrics`. Rủi ro thấp, theo dõi bản ổn định |
| `NetArchTest.Rules` | 1.3.2 | Test kiến trúc (PROMPT 16.3) |
| `SonarAnalyzer.CSharp`, `Meziantou.Analyzer` | — | Analyzer bắt buộc (PROMPT 16.3) |
| `Microsoft.Extensions.*.Abstractions`, `Options` | 8.0.x | Application dùng `ILogger`, `IOptions`, đăng ký DI mà không tham chiếu hạ tầng |
| `Microsoft.Extensions.Options.ConfigurationExtensions` | 8.0.0 | (backend-dotnet) `AddApplication(IConfiguration)` bind `Moderation`/`Files` vào Options; không kéo theo hạ tầng |
| `Hangfire.AspNetCore` (thêm vào Infrastructure) | 1.8.14 | (backend-dotnet) `AddInfrastructure` tự đăng ký `AddHangfire`/`AddHangfireServer`; gói đã có trong CPM |
