# AGENTS.md — Quy tắc chung cho mọi AI agent (Claude Code, Cursor, Copilot) và người

> **Đây là nguồn quy tắc DUY NHẤT.** `CLAUDE.md` và `.cursor/rules/*.mdc` chỉ trỏ về đây.
> Đặc tả gốc: `PROMPT_PhongTot_Chat.md`. Quyết định ghi đè đặc tả: `docs/DECISIONS.md` + `docs/adr/*`.
> Kiến trúc: `docs/ARCHITECTURE.md`. Team & vùng sở hữu file: `docs/TEAM.md`.
> Chủ sở hữu file này: `solution-architect`. Muốn đổi quy tắc → đề xuất qua handoff, không tự sửa.

## 0. Bối cảnh & công nghệ (đã chốt)

| Phần | Công nghệ | Ghi chú |
|---|---|---|
| Backend | **.NET 8** (`net8.0`), ASP.NET Core Minimal API, SignalR `/hubs/chat` | Người dùng yêu cầu .NET 8 để đồng bộ với pfr-api (ghi đè PROMPT “.NET 10”). `TargetFramework` đặt **duy nhất** ở `Directory.Build.props` — lên .NET 10 = đổi 1 dòng. Xem ADR-0002. |
| Dữ liệu | SQL Server, EF Core 8 (ghi) + Dapper (đọc), schema `chat` | Không Redis. `IMemoryCache`, `ConcurrentDictionary` cho online/typing. |
| Job nền | Hangfire (SQL Server) | push, dọn file mồ côi, broadcast |
| Khác | FluentValidation, Serilog, Swashbuckle + Scalar, tusdotnet, FirebaseAdmin, Http.Resilience | Phiên bản NuGet ở `Directory.Packages.props` (Central Package Management) |
| Frontend | **Vue 3.5** (`<script setup lang="ts">`, SFC) + Vite 6 + vue-router 4 + SCSS; `@microsoft/signalr`, Dexie, Vitest, vue-tsc | Workspace nhiều app/lib một `package.json` (không Nx) — **ADR-0026** (thay ADR-0011 Angular) |
| Tài khoản | **Liên thông pfr-api** (`D:\app\pfr-api`, CHỈ ĐỌC) | Dùng chung JWT HS256 của SSO Phòng Tốt; hồ sơ qua `IUserDirectory` → `/User/GetProfile`. Xem ADR-0003. |

## 1. Kiến trúc (PROMPT 2A) — test kiến trúc kiểm tra bằng NetArchTest

Cấu trúc kiểu cp-pt (D-039 / ADR-0028; trước đó 3 lớp ADR-0019). Solution `Chat.sln` ở gốc repo:
```
1.Core           Core/Hdy.Core.Common      (Hdy.Common)      enum, hằng số, DbTime, AuditUser — không phụ thuộc gì
                 Core/Hdy.Core.Domain      (Hdy.Domain)      Entities, ValueObjects, Exceptions, EntityMaps, Context/ChatDbContext, Seed
                 Core/Hdy.Core.Dto         (Hdy.Dto)         Models (DTO đọc, báo cáo)
                 Core/Hdy.Core.Repository  (Hdy.Repository)  Repositories/<Feature>/I<Feature>Repository + Impl, IUnitOfWork, Storage
2.Business       Business/Hdy.Service      (Hdy.Service)     nghiệp vụ
3.Presentations  Presentations/Chat        (Chat)            Minimal API, Hub, Auth + wwwroot/apps (mã nguồn Vue)
4.Tests          tests/Chat.UnitTests, tests/Chat.IntegrationTests
Chiều phụ thuộc: Chat ──► Hdy.Service ──► Hdy.Repository ──► Hdy.Dto ──► Hdy.Domain ──► Hdy.Common
```
- **Core** (`Hdy.Core.*`): Entities giữ hành vi (`DomainException` + mã), kế thừa `AuditableEntity` (D-035); `ChatDbContext` + EntityMaps; `Models/*` (DTO đọc); `Repositories/<Feature>/I<Feature>Repository` + `<Feature>RepositoryImpl`, `IUnitOfWork`, `Storage/*`. **Mọi SQL / truy vấn EF chỉ nằm trong `*RepositoryImpl`** (ghi EF Core, đọc nặng Dapper). Core không tham chiếu Business / Presentations.
- **Service** (`Hdy.Service`): `I<Feature>Service` + `<Feature>Service` (`sealed partial`, mỗi file một nhóm use case, constructor ở `<Feature>Service.cs`), `ChatPolicy`, Validators, `Common/Result/Actor`, `Abstractions/` (cổng: `IClock`, `IRealtimeNotifier`, `IUserDirectory`…), `Integrations/` (pfr-api, FCM, Hangfire, presence). Chỉ dùng `I*Repository` + `IUnitOfWork` — **không** EF Core, Dapper, SqlClient, SignalR. DI: `services.AddChatService(config, env)` (gọi `AddChatRepository`).
- **Presentations/Chat** (Api): csproj chỉ tham chiếu `Hdy.Service`; inject `I<Feature>Service`. **Không** dùng `ChatDbContext`, Dapper, `SqlConnection`, `I*Repository`. Ngoại lệ có kiểm soát: `SignalRNotifier : IRealtimeNotifier` nằm ở Api vì cần `IHubContext<ChatHub>` (ADR-0005).
- **Method service = một use case cũ**: `<Tên>Async(Actor actor, TCommand cmd, CancellationToken ct)` trả `Result<T>`; record `Command`/`Query` + `Validator` (FluentValidation) giữ trong file của use case. **Không MediatR.**
- **Không viết logic (kể cả logic quyền) trong Hub, Endpoint hay callback hạ tầng** — gồm Hub `Typing`/`JoinConversation`, tus `OnBeforeCreate`/`OnFileComplete`, Hangfire job. Chúng chỉ lấy `Actor` (qua `ICurrentUser`), gọi `I<Feature>Service`, map `Result` → HTTP/ProblemDetails (có `code`) hoặc `HubException`.
- **Mọi thay đổi aggregate nằm TRONG lambda `ExecuteInTransactionAsync`**, lambda bắt đầu bằng `ClearTracking()` + tải lại aggregate + kiểm tra lại policy (an toàn khi retry — ADR-0013).
- **Enum trong JSON là số**; query string nhận số hoặc tên, không phân biệt hoa thường (ADR-0014).
- **Hợp đồng API**: backend (có test) là nguồn sự thật; frontend sửa theo (D-029). Đổi DTO → `npm run gen:api`.
- **Không trả entity ra ngoài Api**. DTO là `record`.
- **Ghi / đọc qua repository**: ghi bằng entity + `I*Repository.Add/Remove` + `IUnitOfWork` (transaction); đọc danh sách/đếm bằng method `Get*Async` của repository (Dapper) trả DTO thẳng.
- **Lưu DB trước, phát SignalR sau** (`IRealtimeNotifier` gọi SAU commit), rồi enqueue push (`IBackgroundJobs`).
- **Idempotent**: mỗi tin có `ClientMsgId`; trùng → trả tin đã có.
- Async có hậu tố `Async`, truyền `CancellationToken` mọi nơi. Thời gian lấy từ `IClock` (UTC), không gọi `DateTime.UtcNow` trong nghiệp vụ.
- Id hội thoại sinh ở app bằng `SequentialGuid` (ADR-0007).

## 2. Bảo mật

- **Mọi thao tác chat (gửi, đọc, xem, tải file, mở hội thoại, báo cáo, chặn, kiểm duyệt) phải qua `ChatPolicy`** — kiểm tra ở SERVER, TRƯỚC mọi truy vấn trả dữ liệu (kể cả tra trùng `ClientMsgId`).
- Trạng thái participant (ADR-0016): `Banned` không đọc/gửi/tải file (403 `participant_banned`); `Restricted` đọc được, không gửi. Admin đọc hội thoại không phải thành viên → audit `monitor_read`.
- Hội thoại admin↔user là của chung đội hỗ trợ (PairKey `0:` — ADR-0012).
- JWT: một scheme, `Jwt:Issuers[]` → `ValidIssuers` (prod: `https://phongtot.com`), HS256/RS256 theo cấu hình, `MapInboundClaims = false`, **luôn validate `exp`** (pfr-api không validate, chat thì PHẢI). UserId = `sub` ?? `nameid`; tên = `name` ?? `given_name` ?? `unique_name`; UserName = `unique_name`. AppType: claim `app` → header `X-App-Type` (query `app` cho Hub) **có kiểm tra role** → suy từ role như pfr-api (ADR-0003). App Admin chỉ cho role trong `Auth:AdminRoles` (ADR-0017).
- Hub: token qua query `access_token` chỉ cho path `/hubs/chat`; `CloseOnAuthenticationExpiration = true`; hết hạn → `forceLogout("token_expired")` → `HubException("token_expired")` → Abort.
- `/dev/token` chỉ khi Development + `DevAuth:Enabled` + `PhongTot:UseFake` + khóa `DEV-ONLY-`, issuer dev riêng (ADR-0015). Không nới điều kiện này.
- Mã HTTP: không phải thành viên → `404` (không lộ sự tồn tại); sai định dạng file `415`, quá cỡ `413`; tạo mới `201`, dùng lại `200`.
- **Không log** nội dung tin nhắn, token, query string của `/hubs/chat`, `PhongTot:ServiceToken`, chữ ký URL file.
- **Không nối chuỗi SQL.** Dapper luôn dùng tham số. EF Core không dùng `FromSqlRaw` với chuỗi nối.
- File: kiểm tra **magic bytes** (jpg, png, webp, heic, mp4, mov, pdf), giới hạn kích thước, tên file do server sinh (GUID), `FileMode.CreateNew`, stream thẳng xuống đĩa (không buffer RAM). Key qua `StorageKey.TryParse`, full path phải nằm trong `Storage:RootPath`. Tải file qua URL ký HMAC (`Files:UrlSigningKey`) gắn `participantId` + kiểm tra thành viên hội thoại (ADR-0006). Upload lớn qua tus ở `/api/files/tus`.
- Bí mật (khóa JWT, ServiceToken, chuỗi kết nối, khóa ký file, Firebase) chỉ từ biến môi trường / user-secrets. **Không commit bí mật**, kể cả trong `.mcp.json`.
- CORS chỉ cho domain web/admin của Phòng Tốt. Endpoint `/dev/token` chỉ bật ở Development.

## 3. Database

- **KHÔNG dùng EF migrations** (D-039, giống cp-pt). Mọi thay đổi schema = **script SQL viết tay** đánh số kế tiếp trong `dbchanglog/` (`002_Messages_Add_X.sql`…, chạy lại được, có diễn giải MS_Description nếu là cột mã) **và** sửa entity / EntityMaps cho khớp. **Không sửa script đã chạy ở môi trường thật** — sai thì viết script mới. Hướng dẫn: `docs/database/README.md`.
- Quy ước: schema `dbo`; mọi bảng có `CreatedBy/CreatedDate/UpdatedBy/UpdatedDate/IsDeleted` (khai báo một chỗ ở `AuditableEntity`, D-035); cột trạng thái `StatusId`, cột loại `TypeId` + MS_Description (D-037); `NVARCHAR`; giờ lưu = giờ máy chủ, code dùng UTC (`DbTime`); enum `TINYINT`; JSON `NVARCHAR(MAX)` + `CHECK (ISJSON(col)=1)`.
- Danh sách dùng **keyset** (`WHERE Id < @before ORDER BY Id DESC`), **cấm OFFSET**.
- **Không gọi DB trong vòng lặp (N+1)** — gom bằng `IN`/TVP/JOIN.
- Chỉ `dba-sqlserver` sửa `Core/Hdy.Core.Domain/Context/**`, `Core/Hdy.Core.Domain/EntityMaps/**`, `Core/Hdy.Core.Repository/Repositories/**`, `dbchanglog/**`. Đối chiếu script với model: `dotnet ef dbcontext script --project Core/Hdy.Core.Domain --startup-project Presentations/Chat` (sau `dotnet tool restore`). Dev / integration test: DB trống → app tự tạo schema từ entity (`EnsureCreated`).

## 4. Frontend

- Chỉ dùng màu/khoảng cách/bo góc/cỡ chữ từ `libs/design-tokens` (`var(--pt-*)`). **Không viết mã hex trong component** (stylelint chặn).
- MVVM: template = View; trang `XxxPage.vue` + Store (signals của chat-core) = ViewModel; DTO NSwag = Model. Luồng một chiều: SignalR/API → Store → signal → trang → props → presentational; thao tác → emit → trang → Store.
- **Component presentational (`libs/chat-ui`, `PtXxx.vue`) không inject service.** Chỉ `defineProps`/`defineEmits` (khai báo theo kiểu), slot, `defineExpose`.
- State dùng `signal`/`computed`/`effect` của `libs/chat-core/src/reactivity.ts` (chạy trên reactivity Vue) trong store; `ref`/`computed` của Vue cho state cục bộ component. Service lấy bằng `inject()` của `chat-core/di.ts`. Không Pinia/Vuex, không RxJS.
- **Không dùng `any`.** Mọi đăng ký sự kiện huỷ khi unmount (`onUnmounted`/`effect` trong setup tự dừng). Không gọi API trong component presentational.
- Không thư viện UI lớn (Vuetify, Element Plus, PrimeVue…). Phần chat dùng chung đặt ở `libs/chat-feature` (`PtChatThread`) — sửa một chỗ, mọi app được sửa.
- Trong WebView token lấy qua `pt-bridge` (`auth:token`), không đọc từ URL, không lưu localStorage.
- Ranh giới lib bằng `no-restricted-imports` trong `Presentations/Chat/wwwroot/apps/eslint.config.js` (ADR-0026): chat-ui không import chat-core/api-client/pt-bridge; chat-core không import chat-ui/app/`.vue`; design-tokens không import gì; chat-web không import `apps/admin`.

## 5. Test

- Use case mới → **unit test** (`tests/Chat.UnitTests`).
- Endpoint hoặc Hub mới → **integration test** (Testcontainers MsSql + SignalR client).
- Sửa bug → kèm test tái hiện bug.
- `ArchitectureTests` (NetArchTest) phải luôn xanh.
- `chat-core` coverage ≥ 80%.

## 6. Định nghĩa "XONG" — AI PHẢI tự chạy trước khi báo hoàn thành

Chuẩn bị môi trường (máy dev hiện tại: `dotnet` KHÔNG có trong PATH; có SDK 11 và runtime .NET 8.0.34 — **không cần** `DOTNET_ROLL_FORWARD`, D-020):

```bash
# bash (Git Bash)
export PATH="/c/Program Files/dotnet:$PATH"
```
```powershell
# PowerShell
$env:PATH = "C:\Program Files\dotnet;$env:PATH"
```

Backend (chạy từ gốc repo):
```bash
dotnet build Chat.sln -warnaserror
dotnet format Chat.sln --verify-no-changes
dotnet test Chat.sln
```
- Integration test cần Docker (Testcontainers). Máy không có Docker → chạy tối thiểu `dotnet test tests/Chat.UnitTests` và **ghi rõ “integration test chưa chạy (thiếu Docker)”** trong handoff.

Frontend (chạy trong `Presentations/Chat/wwwroot/apps/`):
```bash
npm run lint && npm run typecheck && npm test && npm run build     # Vue + Vite (ADR-0026) — thay cho "nx run-many" của PROMPT
npm run stylelint
npm run gen:api                               # sau mọi thay đổi API (env OPENAPI_URL, API phải đang chạy); KHÔNG sửa tay libs/api-client
```
Gốc repo: `npm run format:check` (prettier) — hook husky/lint-staged/commitlint chạy khi commit (ADR-0018). File `.cs` dùng LF.
- Máy không có node/npm → ghi rõ “frontend chưa chạy” trong handoff. Không có CI (D-034): cổng cuối là chạy đủ lệnh kiểm tra trên máy trước khi publish.
- Đổi giao diện → chụp Playwright so với mockup tương ứng trong `design/`.

Không báo “xong” khi còn lệnh đỏ. Lệnh nào không chạy được do môi trường → ghi lý do cụ thể.

## 7. Cấm

- Thêm thư viện ngoài danh sách PROMPT mục 1 mà **không** ghi lý do vào `docs/DECISIONS.md` (NuGet thêm ở `Directory.Packages.props`, không ghi `Version` trong csproj).
- Tắt rule lint/analyzer để cho qua (`#pragma warning disable`, `eslint-disable`, `<NoWarn>`) mà không có comment giải thích. Tắt rule theo path trong `.editorconfig` kèm lý do.
- Sửa file sinh tự động (`Presentations/Chat/wwwroot/apps/libs/api-client`).
- Đặt `TargetFramework` trong từng csproj (phải để ở `Directory.Build.props`).
- Sửa repo `D:\app\pfr-api` (chỉ đọc).
- Sửa file ngoài vùng sở hữu của mình (xem `docs/TEAM.md`) — cần sửa chéo thì ghi vào handoff cho chủ sở hữu.
- Commit git khi người dùng chưa yêu cầu.

## 8. Giao tiếp

- Kết thúc mỗi lượt: `docs/handoff/<yyyyMMdd>-<agent>[-<story>].md` gồm **Đã làm · File thay đổi · Lệnh đã chạy & kết quả · Việc còn lại · Cần ai làm gì**.
- Lỗi → `docs/bugs/<id>.md`; review → `docs/reviews/*`; quyết định kiến trúc → `docs/adr/NNNN-*.md` (Architect) + 1 dòng ở `docs/DECISIONS.md`.
- Viết tài liệu, comment, thông báo lỗi người dùng bằng **tiếng Việt**; tên code bằng tiếng Anh.
