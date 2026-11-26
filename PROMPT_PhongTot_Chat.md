# PROMPT: Khởi tạo dự án "Phòng Tốt Chat"

> Dán toàn bộ nội dung file này cho AI lập trình. Đính kèm 6 ảnh mockup trong thư mục `design/` (`Main.png`, `MobileChat.png`, `MobileHost.png`, `WebChat.png`, `AdminChat.png`, `AdminNewMessage.png`) và sơ đồ kiến trúc `Architecture.png`. **Giao diện phải giống mockup đến từng chi tiết**: màu, khoảng cách, bo góc, cỡ chữ, thứ tự phần tử.

---

## 0. Vai trò & cách làm việc

Bạn là kỹ sư full-stack senior (.NET + Angular). Hãy tạo **một monorepo hoàn chỉnh, chạy được** cho tính năng nhắn tin dùng chung của hệ sinh thái Phòng Tốt.

Làm việc theo thứ tự:
1. Đọc hết tài liệu này.
2. Liệt kê kế hoạch thành các bước.
3. Tạo cấu trúc thư mục.
4. Viết backend, sau đó database và migration, sau đó frontend, sau đó test.
5. Viết README hướng dẫn chạy.

Quy tắc chung:
- Không bỏ qua phần nào.
- Phần nào chưa rõ thì chọn phương án hợp lý nhất và ghi lại trong `docs/DECISIONS.md`.
- Không tự thêm thư viện ngoài danh sách nếu không cần thiết.

Hệ sinh thái gồm 4 app, mỗi app một vai trò (`AppType`):

| App | Người dùng | AppType |
|---|---|---|
| Phòng Tốt | Khách thuê | `Customer = 1` |
| Phòng Tốt for Pro | Môi giới | `Broker = 2` |
| Phòng Tốt for Host | Chủ nhà | `Host = 3` |
| Phòng Tốt for Work | Admin / nhân viên hỗ trợ | `Admin = 4` |

---

## 1. Công nghệ (bắt buộc)

### Backend
- **.NET 10 (LTS)**, ASP.NET Core. **Không dùng .NET 8**, vì .NET 8 đã hết hỗ trợ từ 10/11/2026.
- **SignalR** cho realtime. Hub tại `/hubs/chat`.
- **SQL Server**: dev dùng image Docker `mcr.microsoft.com/mssql/server:2022-latest`. Dùng **EF Core** (provider `Microsoft.EntityFrameworkCore.SqlServer`) và Migrations. Dùng **Dapper** cho các truy vấn đọc nặng (danh sách hội thoại, đếm tin chưa đọc).
- **Không dùng Redis.**
  - Trạng thái online và typing lưu trong bộ nhớ (`ConcurrentDictionary`).
  - Cache dùng `IMemoryCache`.
  - Code phải viết sao cho sau này thêm `AddStackExchangeRedis()` hoặc Azure SignalR là chạy được, không phải sửa nghiệp vụ.
- **Hangfire**, lưu trên SQL Server (`Hangfire.SqlServer`): gửi push, dọn file mồ côi, gửi thông báo hàng loạt.
- **Xác thực:** JWT do hệ thống Phòng Tốt hiện có cấp (xem mục 5). Chat **không có màn đăng nhập riêng**.
- **Push:** FirebaseAdmin SDK cho .NET (FCM).
- **Upload video lớn:** `tusdotnet` (tải lên từng phần, tải tiếp khi mất mạng).
- **Validation:** FluentValidation. **Log:** Serilog. **API docs:** OpenAPI và Scalar/Swagger.
- **Test:** xUnit, FluentAssertions, Testcontainers (MsSql).

### Frontend
- **Angular, bản ổn định mới nhất**: standalone components, Signals, `ChangeDetectionStrategy.OnPush`, SCSS.
- **Không dùng thư viện UI lớn** (Material, PrimeNG…). Tự viết component theo design token ở mục 7. Chỉ dùng `@angular/cdk` (virtual scroll, overlay, a11y).
- `@microsoft/signalr` cho realtime, bọc thành service trả về RxJS Observable hoặc Signal.
- **Dexie** (IndexedDB) cho hàng đợi gửi tin khi offline.
- API client TypeScript **sinh tự động bằng NSwag** từ OpenAPI của backend.
- Font: **Montserrat** (tiêu đề, logo) và **Helvetica Neue, Helvetica, Arial, sans-serif** (nội dung).

### Mobile (chỉ làm phần hợp đồng tích hợp, không làm app)
- App React Native có sẵn sẽ nhúng chat-web qua `react-native-webview`.
- Bạn cần viết package **`pt-bridge`** (TypeScript, dùng chung cho web và React Native). Package này định nghĩa các sự kiện bridge 2 chiều.
- Viết thêm `docs/MOBILE_INTEGRATION.md` hướng dẫn đội React Native tích hợp.
- **Giai đoạn 1: React Native KHÔNG kết nối SignalR.** Chỉ WebView (chat-web) giữ kết nối SignalR. Native lấy số chưa đọc qua bridge `unread:count` hoặc `GET /api/unread-count`, và nhận tin khi app ở nền qua push FCM.
  - Nếu sau này làm màn chat native thì chuyển kết nối sang React Native (`@microsoft/signalr`, `skipNegotiation` + WebSockets), chuyển tiếp sự kiện vào WebView qua bridge. **Luôn chỉ có 1 kết nối trên mỗi thiết bị.**

---

## 2. Cấu trúc monorepo

```
phongtot-chat/
├─ backend/
│  ├─ PhongTot.Chat.sln
│  ├─ src/
│  │  ├─ PhongTot.Chat.Domain/          # Entity, enum, quy tắc thuần (không phụ thuộc hạ tầng)
│  │  ├─ PhongTot.Chat.Application/     # Use case, ChatPolicy, DTO, validator, interface (IFileStorage, IPushSender...)
│  │  ├─ PhongTot.Chat.Infrastructure/  # EF Core DbContext, Dapper query, LocalDiskStorage, FcmPushSender, Hangfire jobs
│  │  └─ PhongTot.Chat.Api/             # Program.cs, Minimal API endpoints, ChatHub, auth, rate limit, file endpoint
│  └─ tests/
│     ├─ PhongTot.Chat.UnitTests/
│     └─ PhongTot.Chat.IntegrationTests/  # Testcontainers MsSql + SignalR test client
├─ frontend/                              # Angular workspace (Nx hoặc Angular CLI multi-project)
│  ├─ apps/
│  │  ├─ chat-web/        # UI chat dùng chung: web khách + WebView trong 3 app mobile (?app=customer|broker|host)
│  │  └─ admin/           # Phòng Tốt for Work – hộp thư admin, giám sát, nhắn tin mới
│  └─ libs/
│     ├─ chat-core/       # ChatHubService, ConversationStore (signals), OfflineQueue (Dexie), models
│     ├─ chat-ui/         # Component dùng chung: bubble, conversation-item, composer, room-card, appointment-card, deposit-card...
│     ├─ design-tokens/   # _tokens.scss + tokens.ts (mục 7)
│     ├─ api-client/      # Sinh bằng NSwag – KHÔNG sửa tay
│     └─ pt-bridge/       # Hợp đồng bridge WebView ↔ React Native
├─ docker-compose.yml     # sqlserver + api (+ hangfire dashboard)
├─ AGENTS.md              # Quy tắc code cho mọi AI agent (mục 16.2)
├─ CLAUDE.md              # Trỏ tới AGENTS.md + lệnh build/test
├─ .mcp.json              # MCP cho Claude Code (mục 16.1)
├─ .vscode/mcp.json  .cursor/mcp.json  .cursor/rules/*.mdc
├─ .claude/settings.json  # hook tự format sau khi AI sửa file
├─ .editorconfig  Directory.Build.props  Directory.Packages.props
├─ .github/workflows/ci.yml   # hoặc azure-pipelines.yml
└─ docs/ (ARCHITECTURE.md, DECISIONS.md, MOBILE_INTEGRATION.md, API.md, OPERATIONS.md)
```

---

## 2A. Mô hình thiết kế code (bắt buộc tuân thủ)

| Phần | Mô hình |
|---|---|
| Tổng thể hệ thống | **Modular monolith**: 1 dịch vụ, chia module rõ ràng, sẵn sàng tách sau |
| Backend .NET | **Clean Architecture** (4 lớp) + chia thư mục theo tính năng + **CQRS nhẹ** (EF Core để ghi, Dapper để đọc) |
| Frontend Angular | **Kiểu MVVM**: template là View, component + Store (Signals) là ViewModel, DTO NSwag là Model. Tách component xử lý (container) và component hiển thị (presentational). Chia thư mục theo tính năng |

### 2A.1 Backend: Clean Architecture

**Quy tắc phụ thuộc** (kiểm tra bằng test kiến trúc với NetArchTest):
```
Api ──► Application ──► Domain
Infrastructure ──► Application, Domain
Domain: KHÔNG tham chiếu project nào, KHÔNG dùng EF Core/SignalR/ASP.NET
Application: KHÔNG tham chiếu Infrastructure, Api, EF Core, SignalR — chỉ dùng interface
Api: chỉ tham chiếu Infrastructure tại Program.cs để đăng ký DI
```

**Domain** (`PhongTot.Chat.Domain`):
- Entity giàu hành vi, không chỉ là class chứa dữ liệu: `Conversation`, `Message`, `ChatParticipant`, `Attachment`, `MessageReport`, `UserBlock`.
  - Ví dụ: `Conversation.AddMessage(...)`, `Message.Hide(by, reason)`, `ChatParticipant.Restrict()`.
- Value object: `ConversationContext`, `StorageKey`, `PairKey`.
- Enum: `AppType`, `MessageType`, `ConversationType`, `ConversationStatus`…
- Lỗi nghiệp vụ dùng `DomainException` kèm mã lỗi.

**Application** (`PhongTot.Chat.Application`), chia thư mục theo tính năng:
```
Application/
├─ Abstractions/   IChatDbContext, IReadDb (Dapper), IFileStorage, IPushSender,
│                  IRealtimeNotifier, IRoomCatalog, IClock, ICurrentUser
├─ Policies/       ChatPolicy.cs  (ma trận mục 4)
├─ Conversations/  StartConversation.cs · GetMyConversations.cs · ConversationDto.cs
├─ Messages/       SendMessage.cs · MarkRead.cs · SyncMessages.cs · GetMessages.cs · MessageDto.cs
├─ Files/          UploadFile.cs · GetDownloadUrl.cs · CleanupOrphanFiles.cs
├─ Moderation/     ReportMessage.cs · BlockUser.cs · AutoModerator.cs
└─ Admin/          AdminStartConversation.cs · HideMessage.cs · LockConversation.cs ·
                   RestrictParticipant.cs · Broadcast.cs · Templates/*
```
- **Mỗi use case là một file** gồm `Command` hoặc `Query`, `Validator` (FluentValidation), `Handler` (class thường, đăng ký DI) và `Result`.
  - **Không dùng MediatR.** Endpoint và Hub gọi thẳng handler qua DI.
- **Ghi (command):** dùng `IChatDbContext` (EF Core), có transaction. Sau khi commit thì gọi `IRealtimeNotifier` để phát tin và enqueue job push.
- **Đọc (query):** danh sách hội thoại, đếm chưa đọc, giám sát admin dùng `IReadDb` (Dapper + SQL tối ưu). Trả về DTO trực tiếp, không load entity.
- **Kết quả trả về:** dùng `Result<T>` (thành công hoặc lỗi kèm mã), không ném exception cho các lỗi nghiệp vụ thông thường.

**Infrastructure:**
- `ChatDbContext` (EF Core SqlServer) cùng cấu hình Fluent tách file trong `Persistence/Configurations/*`.
- `DapperReadDb`.
- `LocalDiskStorage : IFileStorage`.
- `FcmPushSender`.
- `SignalRNotifier : IRealtimeNotifier`, dùng `IHubContext<ChatHub>`.
- `PhongTotRoomCatalog : IRoomCatalog` (gọi API Phòng Tốt, có cache, xem 3.1).
- Các job Hangfire.

**Api:**
- `Endpoints/*Endpoints.cs`: nhóm Minimal API theo tính năng (`MapGroup("/api/conversations")`).
- `Hubs/ChatHub.cs`: Hub mỏng, chỉ đọc người dùng hiện tại rồi gọi handler. Không viết logic trong Hub.
- `Auth/*`, `Middleware/ExceptionHandler` (trả **ProblemDetails** với `code`), `RateLimiting`, `Program.cs`.

**Quy ước:**
- Async có hậu tố `Async`. Truyền `CancellationToken` ở mọi nơi.
- DTO dạng `record`. Không trả entity ra ngoài Api.
- Thời gian lấy từ `IClock` (UTC).

### 2A.2 Frontend Angular: kiểu MVVM + Store dùng Signals

```
libs/chat-core/      (ViewModel dùng chung – KHÔNG chứa UI)
├─ realtime/chat-hub.service.ts        # kết nối SignalR, chuyển sự kiện vào store
├─ state/conversation.store.ts         # signal store: list, filter, unread, selectedId
├─ state/message.store.ts              # messagesByConv, optimistic send, ghép theo clientMsgId
├─ offline/offline-queue.ts            # Dexie
├─ upload/upload.service.ts            # resize, thumbnail, tus
└─ bridge/bridge.facade.ts             # bọc pt-bridge (web ↔ native)

libs/chat-ui/        (Presentational – chỉ nhận input(), phát output(), KHÔNG inject service)
├─ message-bubble/  conversation-item/  composer/  room-card/  appointment-card/
├─ deposit-card/  date-chip/  role-tag/  avatar/  icon/  typing-indicator/

apps/chat-web/src/app/features/        (Container – inject store, ghép UI)
├─ inbox/          inbox.page.ts
└─ conversation/   conversation.page.ts

apps/admin/src/app/features/
├─ inbox/  conversation/  new-message/  monitor/  flags/  broadcasts/  templates/
```

Quy tắc:
- **Luồng dữ liệu một chiều:** sự kiện từ SignalR hoặc API được đưa vào Store, Store phát ra signal, container đọc signal, truyền xuống presentational component qua `input()`. Thao tác của người dùng đi ngược lên qua `output()` tới container rồi gọi phương thức của Store.
- **Store** dùng `signal`, `computed`, `effect` (hoặc `@ngrx/signals` nếu cần). Không dùng NgRx Store kiểu Redux. Không dùng `BehaviorSubject` cho state.
- **Component:** standalone, `OnPush`, dùng `input()`, `output()`, cú pháp `@if`/`@for` mới. Không viết logic gọi API trong component.
- **Đặt tên:** `*.page.ts` (container theo route), `*.component.ts` (presentational), `*.store.ts`, `*.service.ts`.

### 2A.3 Mobile React Native (vỏ)
Chỉ gồm `ChatScreen` (WebView), `bridge/` (xử lý sự kiện pt-bridge), `push/`, `media/`, `download/`. Nếu sau này có màn native thì dùng component + hook + store (Zustand).

---

## 3. Kiến trúc

```
App Khách / Pro / Host (React Native) ──WebView + pt-bridge──┐
Web khách (Angular) ──nhúng chat-web (module / Angular Elements <pt-chat>)──┤
Admin – for Work (Angular app riêng) ──────────────────────────────┤
                                                                     ▼
             ASP.NET Core (.NET 10): REST /api/*  +  SignalR /hubs/chat
             ChatPolicy (ai được nhắn cho ai) – kiểm tra ở SERVER
        ┌───────────┬──────────────┬───────────────┬───────────────┐
   SQL Server   Hangfire(SQL)   Ổ đĩa máy chủ     FCM            IMemoryCache
  (dữ liệu chat) (job nền)    (IFileStorage)    (push)        (online, typing)
```

Nguyên tắc bắt buộc:
1. **Lưu tin vào SQL Server trước, rồi mới phát qua SignalR.**
2. **Gửi lại không bị trùng tin:** mỗi tin có `ClientMsgId` (GUID do client sinh). Server dùng unique index để chống trùng. Gửi lại cùng `ClientMsgId` thì trả về tin đã có.
3. **Kết nối lại phải đồng bộ:** client gửi `lastMessageId` đã nhận, server trả về tin bị lỡ (`GET /api/sync`).
4. **Phân quyền ở server:** mọi thao tác gửi, đọc, xem đều đi qua `ChatPolicy`.
5. **File không đi qua RAM:** stream thẳng xuống đĩa. Database chỉ lưu `StorageKey`.

### 3.1 Tích hợp hệ thống Phòng Tốt hiện có
- **Đăng nhập:** chat không cấp token, chỉ kiểm tra JWT của Phòng Tốt (mục 5).
- **Dữ liệu phòng, tòa nhà, lịch hẹn, phiếu cọc:** lấy qua `IRoomCatalog`, `IAppointmentGateway`, `IDepositGateway`.
  - Implement bằng HTTP client gọi API Phòng Tốt (Typed HttpClient + `Microsoft.Extensions.Http.Resilience`: timeout, retry, circuit breaker).
  - Lưu cache `IMemoryCache` 5 phút.
- **Lưu sẵn dữ liệu hiển thị:** khi gửi thẻ phòng, lịch hẹn hay phiếu cọc, lưu luôn tên, giá, trạng thái vào `Payload`. Khi tạo hội thoại, lưu `ContextTitle`. Nhờ vậy chat vẫn hiển thị đúng khi API Phòng Tốt chậm hoặc lỗi.
- **Hồ sơ người dùng** (tên, avatar): lấy từ claim JWT khi kết nối, cập nhật vào `ChatParticipants`. Thiếu thì gọi API Phòng Tốt.
- **Cấu hình:** `PhongTot:ApiBaseUrl` và `PhongTot:ServiceToken` (token máy-với-máy), đọc từ biến môi trường.
- **Môi trường dev:** cung cấp `FakeRoomCatalog` dùng dữ liệu seed, để chạy được mà không cần hệ thống thật.

### 3.2 Vận hành
- **Tên miền:** `chat.phongtot.com` (API + Hub + `/files`).
  - CORS chỉ cho phép các domain web và admin của Phòng Tốt.
  - WebView chỉ được mở domain chat.
- **Health check:** `/health/live` và `/health/ready`, kiểm tra SQL Server, dung lượng ổ file (cảnh báo khi còn dưới 20%), Hangfire.
- **Log:** Serilog ghi file theo ngày (giữ 30 ngày), tùy chọn gửi sang Seq. Mỗi request có `CorrelationId`. **Không log** nội dung tin nhắn, token, query string của `/hubs/chat`.
- **Theo dõi:** đếm số kết nối SignalR, số tin mỗi phút, lỗi 5xx. Expose qua `/metrics` (OpenTelemetry, có thể tắt).
- **Sao lưu:** script sao lưu SQL Server (full hằng ngày + log) và thư mục file ra máy khác. Ghi hướng dẫn trong `docs/OPERATIONS.md`.
- **Triển khai:** deploy vào giờ vắng. Client tự kết nối lại và gọi `/sync` nên không mất tin. Ghi rõ cấu hình nginx hoặc IIS cho WebSocket (timeout ≥ 100 giây, `proxy_set_header Upgrade`), giới hạn kích thước upload, `X-Accel-Redirect`.

---

## 4. Ma trận quyền nhắn tin (CHỈ chat 1-1, KHÔNG có nhóm)

| Người gửi → | Customer | Broker | Host | Admin (Hỗ trợ) |
|---|---|---|---|---|
| **Customer** | ✗ | ✓ | **✗ (không được nhắn trực tiếp chủ nhà)** | ✓ (hộp thư hỗ trợ) |
| **Broker** | ✓ | ✗ | ✓ | ✓ |
| **Host** | ✗ | ✓ | ✗ | ✓ |
| **Admin** | ✓ | ✓ | ✓ | ✗ |

Quy tắc chi tiết:
- **Hội thoại 1-1 là duy nhất cho mỗi cặp người và mỗi ngữ cảnh.** Dùng `PairKey` (xem mục 6) để chống tạo trùng.
- **Hội thoại hỗ trợ** (`ConversationType = Support`): người dùng nhắn tới "Phòng Tốt Hỗ trợ". Đây là hộp thư chung của đội admin, có trường `AssignedAdminId`. Tin admin gửi đi hiển thị tên **"Phòng Tốt Hỗ trợ"**, có kèm tên nhân viên ở dòng phụ.
- **Admin có thể chủ động mở hội thoại 1-1** với bất kỳ Customer, Broker hoặc Host nào, qua màn "Nhắn tin mới".
- **Admin có quyền giám sát** (chỉ đọc) mọi hội thoại Customer↔Broker và Broker↔Host. Ngoài ra admin có thể: ẩn tin, khóa hội thoại, hạn chế tài khoản, xử lý báo cáo. **Mọi thao tác admin phải ghi `AdminAuditLogs`.**
- **Người bị chặn** (`UserBlocks`) không gửi được tin cho người đã chặn mình.
- Có thể gắn hội thoại với một ngữ cảnh (`ContextType`/`ContextId`): Phòng, Tòa nhà, Lịch hẹn, Phiếu cọc.

---

## 5. Xác thực: dùng chung JWT của Phòng Tốt

Cấu hình đặt trong `appsettings.json` → `Jwt`:

```json
"Jwt": {
  "Issuer": "<issuer hiện tại>",
  "Audience": "<audience hiện tại>",
  "Algorithm": "HS256 | RS256",
  "SigningKey": "<HS256: từ biến môi trường>",
  "Authority": "<RS256: URL có JWKS>"
}
```

Yêu cầu:
- Code hỗ trợ cả HS256 (khóa bí mật dùng chung) lẫn RS256 (JWKS). Chọn bằng cấu hình.
- Đặt `MapInboundClaims = false`. Lấy claim:
  - `sub` → `UserId`,
  - `app` (nếu không có thì dùng `role`) → `AppType`,
  - `name` → tên hiển thị,
  - `exp` → thời hạn.
- **Hỗ trợ nhiều Issuer:** nếu mỗi app cấp token riêng, cấu hình được danh sách `Jwt:Issuers[]` (nhiều scheme, gộp bằng policy).
- **SignalR:** đọc token từ query `access_token`, chỉ áp dụng cho path `/hubs/chat` (trong `JwtBearerEvents.OnMessageReceived`). **Tắt ghi log query string** cho path này.
- **Kiểm tra token hết hạn trong Hub:** lưu `exp` vào `Context.Items`. Mỗi lần gọi phương thức Hub, nếu token đã hết hạn thì `Context.Abort()` và ném `HubException("token_expired")`.
- **Ánh xạ người dùng:** từ `(UserId, AppType)`, upsert một bản ghi `ChatParticipants`.
- **Policy:** `ChatUser` (đã xác thực) và `ChatAdmin` (`role=admin` hoặc `app=work`).
- **Phía client:** `accessTokenFactory` luôn lấy token mới nhất. Trên web lấy từ phiên Phòng Tốt. Trong WebView lấy qua bridge `auth:token`.

---

## 6. Cơ sở dữ liệu: SQL Server

Quy ước chung:
- Schema `chat`.
- Mọi chuỗi dùng `NVARCHAR`. Database dùng collation `Vietnamese_100_CI_AS_SC_UTF8`.
- Thời gian dùng `DATETIME2(3)`, lưu **UTC**.
- Enum lưu dạng `TINYINT`.
- JSON lưu `NVARCHAR(MAX)` kèm `CHECK (ISJSON(col)=1)`.
- Dùng EF Core Fluent API. Tạo migration `InitialCreate`.

### 6.1 Bảng

**`chat.ChatParticipants`**: người tham gia chat (một người có thể có nhiều participant theo từng app)

| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | BIGINT IDENTITY PK | |
| UserId | NVARCHAR(64) NOT NULL | `sub` trong JWT |
| AppType | TINYINT NOT NULL | 1 Customer, 2 Broker, 3 Host, 4 Admin |
| DisplayName | NVARCHAR(150) NOT NULL | |
| AvatarUrl | NVARCHAR(500) NULL | |
| PhoneMasked | NVARCHAR(20) NULL | dạng `090•••• 812` |
| Status | TINYINT NOT NULL DEFAULT 1 | 1 Active, 2 Restricted, 3 Banned |
| LastSeenAt | DATETIME2(3) NULL | |
| CreatedAt | DATETIME2(3) NOT NULL | |

Index: `UX_Participants_User_App (UserId, AppType)` UNIQUE.

**`chat.Conversations`**

| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | UNIQUEIDENTIFIER PK DEFAULT NEWSEQUENTIALID() | dùng trong đường dẫn file |
| Type | TINYINT | 1 Direct, 2 Support |
| PairKey | NVARCHAR(120) NULL | `"{minParticipantId}:{maxParticipantId}:{ContextType}:{ContextId}"`, chỉ cho Direct |
| ContextType | TINYINT NOT NULL DEFAULT 0 | 0 None, 1 Room, 2 Building, 3 Appointment, 4 Deposit |
| ContextId | NVARCHAR(64) NULL | |
| ContextTitle | NVARCHAR(200) NULL | vd. "Suha Home Phú Mỹ · P.402" |
| CreatedByParticipantId | BIGINT FK | |
| AssignedAdminParticipantId | BIGINT NULL FK | cho Support |
| Status | TINYINT DEFAULT 1 | 1 Open, 2 Resolved, 3 Locked |
| LastMessageId | BIGINT NULL | |
| LastMessageAt | DATETIME2(3) NULL | |
| LastMessagePreview | NVARCHAR(200) NULL | |
| IsFlagged | BIT DEFAULT 0 | |
| CreatedAt | DATETIME2(3) | |

Index:
- `UX_Conversations_PairKey (PairKey)` UNIQUE, có filter `WHERE PairKey IS NOT NULL`.
- `IX_Conversations_LastMessageAt (LastMessageAt DESC)`.
- `IX_Conversations_Flagged (IsFlagged, LastMessageAt DESC)` có filter.

**`chat.ConversationMembers`**

| Cột | Kiểu | Ghi chú |
|---|---|---|
| ConversationId | UNIQUEIDENTIFIER | PK (ConversationId, ParticipantId) |
| ParticipantId | BIGINT | |
| LastReadMessageId | BIGINT NOT NULL DEFAULT 0 | |
| UnreadCount | INT NOT NULL DEFAULT 0 | cập nhật khi gửi tin hoặc đánh dấu đã đọc |
| MutedUntil | DATETIME2(3) NULL | |
| IsArchived | BIT DEFAULT 0 | |
| JoinedAt | DATETIME2(3) | |

Index: `IX_Members_Participant (ParticipantId) INCLUDE (ConversationId, UnreadCount, LastReadMessageId)`.

**`chat.Messages`**: bảng lớn nhất

| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | BIGINT IDENTITY | PK **NONCLUSTERED** |
| ConversationId | UNIQUEIDENTIFIER NOT NULL | |
| SenderParticipantId | BIGINT NULL | NULL = tin hệ thống |
| ClientMsgId | UNIQUEIDENTIFIER NOT NULL | |
| Type | TINYINT | 1 Text, 2 Image, 3 Video, 4 File, 5 Location, 6 RoomCard, 7 Appointment, 8 Deposit, 9 System |
| Content | NVARCHAR(4000) NULL | |
| Payload | NVARCHAR(MAX) NULL | JSON theo Type (xem 6.2) |
| Status | TINYINT DEFAULT 1 | 1 Sent, 2 HiddenByAdmin, 3 DeletedBySender |
| FlagReason | NVARCHAR(100) NULL | vd. `off_platform_payment`, `abusive_language` |
| CreatedAt | DATETIME2(3) | |
| EditedAt / DeletedAt | DATETIME2(3) NULL | |

Index:
- **`CIX_Messages_Conv_Id (ConversationId, Id)` CLUSTERED.**
- `UX_Messages_Conv_ClientMsg (ConversationId, ClientMsgId)` UNIQUE.
- Full-Text Index trên `Content` (tạo bằng script SQL trong migration).

Phân trang theo keyset: `WHERE ConversationId=@c AND Id < @before ORDER BY Id DESC` (lấy 30 tin mỗi lần). **Cấm dùng OFFSET.**

**`chat.Attachments`**

| Cột | Kiểu | Ghi chú |
|---|---|---|
| Id | BIGINT IDENTITY PK | |
| ConversationId | UNIQUEIDENTIFIER | |
| MessageId | BIGINT NULL | NULL = chưa gắn vào tin (mồ côi) |
| UploaderParticipantId | BIGINT | |
| StorageKey | NVARCHAR(400) UNIQUE | `chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid}_{epochMs}.{ext}` |
| ThumbnailKey | NVARCHAR(400) NULL | |
| ContentType | NVARCHAR(100) | |
| SizeBytes | BIGINT | |
| Width, Height | INT NULL | |
| DurationSec | INT NULL | |
| Sha256 | BINARY(32) | |
| Status | TINYINT | 1 Pending, 2 Attached, 3 Deleted |
| CreatedAt | DATETIME2(3) | |

**`chat.UserBlocks`**: (BlockerParticipantId, BlockedParticipantId) PK, CreatedAt.

**`chat.MessageReports`**: Id, MessageId, ReporterParticipantId, Reason TINYINT (Spam, Abusive, Scam, OffPlatformPayment, Other), Note, Status (Open, Resolved, Rejected), HandledByParticipantId, CreatedAt, HandledAt.

**`chat.DeviceTokens`**: Id, ParticipantId, Platform (iOS, Android, Web), Token NVARCHAR(400) UNIQUE, AppVersion, LastSeenAt.

**`chat.MessageTemplates`**: Id, Title, Body, TargetAppType NULL, IsActive, SortOrder. Seed 3 mẫu: "Nhắc đặt cọc qua app", "Yêu cầu xác minh giấy tờ", "Cập nhật chính sách".

**`chat.Broadcasts`**: Id, Title, Body, TargetAppTypes NVARCHAR(50), ScheduledAt, Status, CreatedByAdmin, SentCount.

**`chat.AdminAuditLogs`**: Id BIGINT, AdminParticipantId, Action NVARCHAR(50), TargetType, TargetId, Data JSON, CreatedAt.

### 6.2 Payload JSON theo loại tin

```jsonc
// Image/Video/File
{ "attachmentId": 123, "key": "...", "thumbKey": "...", "w": 1600, "h": 1200, "durationSec": 42, "size": 345678 }
// Location
{ "lat": 21.02, "lng": 105.76, "accuracy": 12, "address": "...", "source": "room|gps|manual" }
// RoomCard
{ "roomId": "P402", "buildingName": "Suha Home Phú Mỹ - Nam Từ Liêm", "address": "...", "priceFrom": 3500000, "availableRooms": 1, "thumbUrl": "..." }
// Appointment
{ "appointmentId": "...", "time": "2026-11-13T10:30:00Z", "place": "Suha Home Phú Mỹ", "status": "confirmed|pending|cancelled" }
// Deposit
{ "depositId": "...", "roomTitle": "P.402", "amount": 3500000, "status": "waiting_host|paid|refunded", "customerName": "Hoàng Anh" }
```

### 6.3 Gửi tin trong một transaction
1. INSERT `Messages`. Nếu trùng `ClientMsgId` thì trả về tin đã có.
2. UPDATE `Conversations` (LastMessage*).
3. UPDATE `ConversationMembers` SET `UnreadCount += 1` cho những người khác trong hội thoại.
4. Commit.
5. Gửi qua SignalR tới group.
6. Enqueue job Hangfire để gửi push cho người đang offline.

---

## 7. Design system: giống hệt mockup

Tạo `libs/design-tokens/_tokens.scss` (CSS custom properties) và `tokens.ts`:

| Token | Giá trị | Dùng cho |
|---|---|---|
| `--pt-teal` | `#2AC6C5` | màu thương hiệu: nút chính (Gửi, Đặt lịch xem, Đặt cọc, Nhắn tin mới), badge chưa đọc, icon tab đang chọn, viền chip mẫu tin |
| `--pt-teal-dark` | `#0B6B6A` (chữ trên nền teal nhạt), `#1A8F8E` (link) | |
| `--pt-teal-50` | `#E3F7F7` | bong bóng tin của mình, avatar và nhãn chủ nhà, thẻ icon |
| `--pt-teal-25` | `#EEFAFA` / `#F0FBFB` | dòng hội thoại đang chọn, banner ngữ cảnh |
| `--pt-navy` | `#00597F` | sidebar admin, chip lọc đang chọn ở admin, chữ mục menu đang chọn |
| `--pt-navy-dark` | `#003D57` / `#004563` | |
| `--pt-ink` | `#1F2328` | chữ chính; chip "Tất cả" đang chọn ở mobile (nền) |
| `--pt-muted` | `#5B6470` | chữ phụ, thời gian |
| `--pt-muted-2` | `#4B5563` | |
| `--pt-border` | `#E4E7EB` | viền |
| `--pt-divider` | `#F0F1F3` | đường kẻ giữa các dòng |
| `--pt-surface` | `#FFFFFF` | |
| `--pt-bg` | `#F5F6F8` | nền trang web và admin, nền vùng chat mobile |
| `--pt-bg-chat` | `#F8F9FA` | nền vùng tin nhắn trên web và admin |
| `--pt-input` | `#F3F4F6` | ô tìm kiếm, ô nhập tin |
| `--pt-chip-date` | `#E9EBEF` | nhãn ngày, nhãn tin hệ thống |
| `--pt-online` | `#16A34A` | chấm đang hoạt động |
| Nhãn Khách | bg `#DBEAFE` / chữ `#1E40AF` | |
| Nhãn Môi giới | mobile/web: bg `#E3F7F7` / `#0B6B6A`; admin: bg `#FEF3C7` / `#92400E` | |
| Nhãn Chủ nhà | bg `#E3F7F7` / `#0B6B6A` | |
| Nhãn Hỗ trợ | bg `#E6F0F5` / `#2AC6C5` | |
| Cảnh báo | bg `#FEF2F2`, viền `#FCA5A5`, chữ `#991B1B`; badge gắn cờ bg `#FECACA` / `#7F1D1D` | |
| Trạng thái chờ | bg `#FEF3C7` / `#92400E` | |

Typography:

| Phần | Cỡ chữ / độ đậm |
|---|---|
| H1 | Montserrat 22–26px / 700 |
| Tên trong danh sách | 14–15px / 600 |
| Nội dung tin | 14px, line-height 1.45–1.5 |
| Chữ phụ | 12–13px |
| Nhãn vai trò | 11px / 600, padding 2px 7px, bo góc 6px |

Bo góc:

| Phần | Bo góc |
|---|---|
| Card và panel | 14–16px |
| Nút | 10–12px |
| Chip | 16–18px (dạng viên thuốc) |
| Avatar | 50% |
| Bong bóng tin của người khác | `16px 16px 16px 4px` |
| Bong bóng tin của mình | `16px 16px 4px 16px` |

Kích thước:
- Vùng chạm tối thiểu **44px**.
- Avatar: 52px (danh sách mobile), 44px (header và danh sách web), 40px (header mobile và admin), 32px (trong tin).

Icon:
- Dùng SVG nét (stroke-width 2, round cap và join), lấy đúng path trong mockup. Đóng gói thành `pt-icon` component.
- **Không dùng emoji.**

Accessibility:
- Dùng đúng thẻ `<button>`, `<a>`, `<input>` + `<label>`.
- Có `aria-label` cho nút chỉ có icon.
- Đáp ứng chuẩn tương phản WCAG AA cho chữ thường.

---

## 8. Màn hình (đối chiếu từng ảnh mockup)

### 8.1 `chat-web` – Mobile (390×844), app Khách (`Main.png`)

1. **Header** (padding 20px 16px 12px):
   - H1 "Tin nhắn".
   - Nút soạn tin tròn 44px, nền `#E3F7F7`, icon teal.
2. **Ô tìm kiếm:** cao 44px, bo góc 12px, nền `#F3F4F6`, placeholder "Tìm theo tên, tòa nhà...".
3. **Chip lọc** (cao 36px):
   - "Tất cả" đang chọn: nền `#1F2328`, chữ trắng.
   - "Chưa đọc · 3" và "Hỗ trợ": nền trắng, viền `#E4E7EB`.
4. **Mỗi dòng hội thoại** (padding 12px 16px, kẻ dưới `#F0F1F3`):
   - Avatar 52px chữ cái đầu, có chấm online 12px nếu đang hoạt động.
   - Dòng 1: tên 15/600, nhãn vai trò, thời gian căn phải.
   - Dòng 2: icon nhà 13px kèm tên tòa nhà (12px, xám).
   - Dòng 3: tin cuối 14px (đậm nếu chưa đọc), badge số chưa đọc 20px nền teal.
   - Danh sách dùng virtual scroll.
5. **Tab bar dưới** gồm 5 mục: Trang chủ, Tìm phòng, **Tin nhắn** (đang chọn: teal, 700), Đã lưu, Tài khoản.
   - Khi nhúng trong app thật, **ẩn tab bar** (`?embed=1`), vì app native đã có tab bar riêng.

### 8.2 Mobile – Chat (`MobileChat.png`)

1. **Header trắng:**
   - Nút quay lại 44px (gửi `nav:back` qua bridge), avatar 40px.
   - Tên 16/600, dòng trạng thái: chấm xanh + "Môi giới Phòng Tốt · Đang hoạt động".
   - Icon gọi điện màu teal (gửi `nav:call`).
2. **Thẻ phòng ghim** (card trắng, viền, bo 14px):
   - Ảnh 64px, tên tòa nhà 14/600, địa chỉ 12px.
   - Giá "từ **3.500.000đ**" màu teal đậm, "· Còn 1 phòng".
   - Link "Xem" (gửi `nav:room`).
3. **Danh sách tin:**
   - Nhãn ngày "Hôm nay".
   - Bong bóng người khác: nền trắng có viền. Bong bóng của mình: nền `#E3F7F7`, căn phải.
   - Thời gian 11px. Có trạng thái "· Đã xem".
   - Lưới ảnh 2 cột, ô "+3" phủ nền tối 55%.
4. **Thẻ lịch hẹn:** icon lịch trên nền `#E3F7F7`, tiêu đề "Lịch xem phòng đã xác nhận", nút "Đổi giờ" (viền) và "Chỉ đường" (nền teal).
5. **Composer:**
   - Hàng câu hỏi nhanh: chip 32px viền xám.
   - Nút "+", nút ảnh, ô nhập dạng viên thuốc cao 44px nền `#F3F4F6`, nút gửi tròn 44px nền teal.

### 8.3 Mobile – Chủ nhà (`MobileHost.png`)

Dùng chung component với 8.2, nhưng là **hội thoại 1-1 Môi giới ↔ Chủ nhà** (mockup có hiển thị dạng nhóm, nhưng phải làm thành 1-1):
- Banner `#E3F7F7` với nội dung "Đặt cọc và thanh toán qua Phòng Tốt để được bảo vệ quyền lợi."
- Thẻ "Yêu cầu xem phòng" có 2 nút "Đề xuất giờ khác" và "Xác nhận".
- Tin video có nút play, thời lượng, **thanh tiến trình upload** ở cạnh dưới.

### 8.4 Web khách (1440, `WebChat.png`)

1. **Header 64px:**
   - Logo chữ "Phòng tốt" (Montserrat 22/700, `#1FA9A8`).
   - Menu: Hồ Chí Minh, Hà Nội, Căn hộ mini, Cẩm nang.
   - Bên phải: "Phòng đã lưu", "Tin nhắn" (teal) kèm badge, avatar 36px.
2. **Bố cục 3 cột** (gap 16px, max-width 1360px):
   - **Cột trái:** danh sách hội thoại 360px.
   - **Cột giữa:** khung chat co giãn.
     - Header có nút "Gọi" (viền) và "Đặt lịch xem" (nền teal).
     - Lưới ảnh 3 cột, thẻ lịch hẹn, dòng typing "Tuấn đang nhập..." (3 chấm).
     - Composer: icon đính kèm, icon ảnh, ô nhập "Nhập tin nhắn, Enter để gửi", nút "Gửi".
   - **Cột phải** 320px:
     - "Phòng đang trao đổi": ảnh 170px, tên 17/700, địa chỉ.
     - 3 tag: "Nội thất hiện đại", "Vị trí trung tâm", "Chỉ còn 1 phòng trống" (nhấn mạnh).
     - Giá 20/700 teal.
     - Nút "Xem chi tiết" (viền) và **"Đặt cọc"** (nền `#2AC6C5`, **chữ trắng 700**).
     - Lưới "Ảnh và tệp đã gửi" 4 cột, link "Báo cáo cuộc trò chuyện".
3. **Responsive:** trên điện thoại chỉ hiện 1 cột (danh sách → chat). Cột phải chuyển thành drawer.

### 8.5 Admin – Hộp thư (`AdminChat.png`)

1. **Sidebar** 220–240px, nền `#00597F`:
   - Logo "Phòng tốt" trắng (Montserrat), dòng "for Work · Quản trị" màu `#9FE3E2`.
   - Menu: Tổng quan, **Tin nhắn** (đang chọn: nền trắng, chữ navy, badge teal "4"), Bị gắn cờ (badge đỏ "3"), Thông báo, Người dùng, Quản lý phòng.
   - Mục không chọn có chữ `#D6ECF2`.
2. **Thanh trên:**
   - H1 "Tin nhắn".
   - Segmented tab: **"Hộp thư của tôi · 12"** (đang chọn) | "Giám sát hội thoại · 1.284".
   - Bên phải: nút "Thông báo hàng loạt" (viền) và **"+ Nhắn tin mới"** (nền teal, mở màn 8.6).
3. **Cột danh sách:**
   - Ô tìm kiếm "Tên, SĐT, mã tòa nhà...".
   - Chip lọc: Tất cả (navy) | Khách hàng | Môi giới | Chủ nhà.
   - Mỗi dòng: avatar 40px, tên, nhãn vai trò, giờ, dòng ngữ cảnh, tin cuối, badge chưa đọc.
4. **Khung chat 1-1** (ví dụ với chủ nhà Chị Lan):
   - Header: avatar, tên, nhãn, trạng thái, nút "Gọi" và "Đánh dấu đã xử lý".
   - Banner ngữ cảnh `#EEFAFA`: "Liên quan: Phòng P.402 · Suha Home Phú Mỹ…", link "Xem phòng".
   - Nhãn hệ thống "Phòng Tốt Hỗ trợ bắt đầu cuộc trò chuyện · 16:55".
   - Tin admin căn phải, nền `#E3F7F7`, dòng trên "Bạn · Thu Hà (Phòng Tốt Hỗ trợ)".
   - **Thẻ phiếu đặt cọc:** số tiền, trạng thái "Chờ chủ nhà xác nhận" (vàng), nút "Xem phiếu".
   - Composer: hàng "Mẫu tin:" (chip viền teal), icon đính kèm, icon thẻ phòng, ô nhập "Nhắn cho … với tư cách Phòng Tốt Hỗ trợ...", nút "Gửi" teal.
5. **Cột phải:**
   - Hồ sơ người đang nhắn (avatar 56px, "Xem hồ sơ").
   - "Nhắn riêng cho người liên quan": danh sách người kèm nút "Nhắn" viền teal. Bấm vào thì mở hoặc tạo hội thoại 1-1.
   - "Thao tác": Chuyển cho nhân viên khác, **Hạn chế tài khoản** (viền đỏ).
   - "Phòng liên quan".
6. **Tab "Giám sát hội thoại":** cùng bố cục nhưng chỉ đọc.
   - Tin bị gắn cờ: khung đỏ, dòng "Hệ thống phát hiện: có thể giao dịch ngoài nền tảng", nút "Ẩn tin nhắn" và "Bỏ qua".
   - Nút "Xuất lịch sử".

### 8.6 Admin – Nhắn tin mới (`AdminNewMessage.png`)

Modal 640px trên nền tối 45%. Tiêu đề "Nhắn tin mới", phụ đề "Nhắn riêng 1-1 với tư cách Phòng Tốt Hỗ trợ", nút đóng.

1. **Gửi tới:** radiogroup 3 thẻ (Khách hàng / Môi giới / Chủ nhà). Thẻ đang chọn có viền 2px teal, nền `#EEFAFA`.
2. **Chọn người nhận:** ô tìm kiếm (placeholder đổi theo loại người nhận), danh sách radio (chấm tròn, avatar, tên, mô tả, SĐT đã che). **Chỉ chọn 1 người.**
3. **Gắn với phòng** (không bắt buộc): dropdown.
4. **Nội dung:** chip mẫu tin và textarea. Nội dung mẫu đổi theo loại người nhận.
5. **Footer** nền `#F8F9FA`: "Gửi tới: **Tên (Loại)**", nút "Hủy" và **"Bắt đầu trò chuyện"** (nền teal).
   - Khi bấm: gọi `POST /api/admin/conversations`. Nếu đã có hội thoại 1-1 thì dùng lại hội thoại đó. Gửi tin đầu tiên, rồi điều hướng sang hội thoại.

---

## 9. API & SignalR contract

### REST (`/api`, đều yêu cầu JWT)

| Method | Path | Mô tả |
|---|---|---|
| GET | `/conversations?cursor=&filter=all\|unread\|support&role=` | Danh sách hội thoại của tôi (keyset theo LastMessageAt, Id) |
| POST | `/conversations` | Mở hoặc tạo hội thoại 1-1 `{ targetParticipantId \| targetUserId+appType, contextType, contextId }`. Kiểm tra ChatPolicy |
| GET | `/conversations/{id}/messages?before=&limit=30` | Phân trang keyset |
| POST | `/conversations/{id}/read` | `{ lastMessageId }` |
| GET | `/unread-count` | Tổng số tin chưa đọc (cho badge của app native) |
| GET | `/sync?sinceMessageId=` | Tin bị lỡ của mọi hội thoại (tối đa 500) |
| POST | `/files` | Upload ảnh hoặc file nhỏ (stream, không buffer). Trả `{ attachmentId, key, thumbKey }` |
| * | `/files/tus` | Upload video lớn (tusdotnet) |
| GET | `/files/{**key}?exp=&sig=&dl=` | Phát file có chữ ký HMAC (hạn 15 phút), kiểm tra người xem là thành viên hội thoại. Hỗ trợ Range. `dl=1` thì trả `Content-Disposition: attachment` |
| GET | `/files/{attachmentId}/download-url` | Lấy URL tải có chữ ký cho mobile (xem 12.2) |
| POST | `/messages/{id}/report` | Báo cáo tin |
| POST / DELETE | `/blocks/{participantId}` | Chặn / bỏ chặn |
| POST | `/devices` | Đăng ký FCM token |
| GET | `/participants/search?appType=&q=` | (Admin) tìm người nhận |
| GET | `/admin/monitor/conversations?flagged=&pair=` | (Admin) giám sát |
| POST | `/admin/conversations` | (Admin) nhắn tin mới 1-1 với bất kỳ ai |
| POST | `/admin/messages/{id}/hide` | Ẩn tin |
| POST | `/admin/conversations/{id}/lock` · `/resolve` · `/assign` | |
| POST | `/admin/participants/{id}/restrict` | |
| GET / POST / PUT | `/admin/templates` | Mẫu tin |
| POST | `/admin/broadcasts` | Thông báo hàng loạt (Hangfire) |

### SignalR Hub `/hubs/chat`

**Client gọi server** (đều trả kết quả):

| Phương thức | Trả về |
|---|---|
| `SendMessage({ conversationId, clientMsgId, type, content, payload })` | `{ messageId, clientMsgId, createdAt }` |
| `MarkRead(conversationId, lastMessageId)` | |
| `Typing(conversationId)` | throttle 3 giây |
| `JoinConversation(conversationId)` | dùng cho admin giám sát (chỉ đọc) |

**Server gọi client:**
- `message`
- `messageUpdated` (ẩn hoặc xoá)
- `read`
- `typing`
- `conversationUpdated`
- `presence`
- `forceLogout`

Group:
- `conv:{conversationId}`: khi kết nối, tự join tất cả hội thoại của người dùng.
- `user:{participantId}`: dùng cho thông báo riêng.

Rate limit: 20 tin / 10 giây / người (ASP.NET Core RateLimiter + kiểm tra trong Hub).

---

## 10. File: lưu trên ổ đĩa máy chủ (chuyển MinIO sau)

- `IFileStorage { SaveAsync, OpenReadAsync, DeleteAsync, ExistsAsync }`. Hiện tại implement **`LocalDiskStorage`**. Để sẵn interface cho `MinioStorage` sau này.
- `Storage:RootPath` đặt **ngoài wwwroot**, nên là ổ hoặc phân vùng riêng.
- **Key:** `chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext}`, dùng thời gian **UTC**. Builder đặt ở `FileKeyBuilder`.
- Kiểm tra định dạng thật bằng magic bytes. Chỉ cho phép jpg, png, webp, heic, mp4, mov, pdf.
- Giới hạn kích thước: ảnh 10MB, file 20MB, video 100MB (cấu hình được).
- Đặt tên file bằng GUID do server sinh. Ghi stream bằng `FileMode.CreateNew`. Tính SHA-256 trong lúc ghi.
- **Không xử lý ảnh hay video trên server.** Client gửi kèm ảnh thu nhỏ (thumbnail).
- Job Hangfire hằng ngày: xoá Attachment ở trạng thái `Pending` quá 24 giờ.
- Viết sẵn script `docs/MIGRATE_TO_MINIO.md` (`mc mirror`, giữ nguyên key).

---

## 11. Frontend chi tiết

- **`ChatHubService` (chat-core):**
  - `connect()` với `withAutomaticReconnect([0, 2000, 5000, 10000, 30000])`.
  - Trong `onreconnected`, gọi `/sync?sinceMessageId=lastId`.
  - Expose các signals: `conversations`, `messagesByConv`, `connectionState`.
- **`OfflineQueue` (Dexie):**
  - Tin gửi khi mất mạng được lưu với `clientMsgId`. Có mạng lại thì gửi theo thứ tự.
  - Giao diện hiện trạng thái "Đang gửi…", "Gửi lỗi – Thử lại".
- **Tin hiển thị ngay khi bấm gửi** (optimistic UI). Khi server trả về thì ghép lại theo `clientMsgId`.
- **Upload file:**
  - Resize ảnh trên client về cạnh dài 1600px, chất lượng 0.8.
  - Tạo thumbnail 320px. Xoá EXIF và GPS.
  - Có thanh tiến trình. Video dùng `tus-js-client`.
- **chat-web chạy được 3 chế độ:**
  - Web độc lập.
  - Angular Elements `<pt-chat app="customer">`.
  - Trong WebView. Build với `--base-href ./` và **HashLocationStrategy**, để sau này đóng gói thành mini app.
- **Trong WebView, token lấy qua `pt-bridge`.** Không đọc token từ URL, không lưu vào localStorage.
- **Admin app** là app Angular riêng, dùng chung `chat-core` và `chat-ui`, có route:
  - `/inbox`
  - `/monitor`
  - `/flags`
  - `/broadcasts`
  - `/templates`
- **Định dạng hiển thị:** tiền `3.500.000đ` (vi-VN). Thời gian: "16:40", "Hôm qua", "T5", "28/10".

---

## 12. Hợp đồng `pt-bridge` (WebView ↔ React Native)

```ts
// Native → Web
type NativeToWeb =
 | { type: 'auth:token'; token: string; appType: 'customer'|'broker'|'host' }
 | { type: 'chat:open'; conversationId?: string; roomId?: string; targetUserId?: string }
 | { type: 'media:picked'; attachmentId: number; key: string; kind: 'image'|'video'; thumbKey?: string }
 | { type: 'location:result'; lat: number; lng: number; accuracy: number }
 | { type: 'file:progress'; id: string; percent: number }
 | { type: 'file:done'; id: string; localPath: string; savedTo: 'gallery'|'files' }
 | { type: 'file:error'; id: string; reason: 'permission_denied'|'network'|'expired_url'|'storage_full'|'unknown' }
 | { type: 'app:foreground' } | { type: 'app:background' };
// Web → Native
type WebToNative =
 | { type: 'auth:expired' }
 | { type: 'media:pick'; kind: 'image'|'video'; max?: number }
 | { type: 'location:request' }
 | { type: 'unread:count'; count: number }
 | { type: 'nav:room'; roomId: string; buildingId?: string }      // mở màn Chi tiết phòng NATIVE
 | { type: 'nav:deposit'; depositId: string }                     // mở màn phiếu cọc / thanh toán NATIVE
 | { type: 'nav:call'; phone: string }
 | { type: 'nav:back' } | { type: 'nav:close' }
 | { type: 'file:download'; id: string; url: string; fileName: string; mime: string; kind: 'image'|'video'|'document'; sizeBytes?: number }
 | { type: 'file:open'; id: string; localPath: string; mime: string }   // mở bằng trình xem của máy
 | { type: 'file:share'; id: string; localPath: string; mime: string }; // bảng Chia sẻ của hệ điều hành
```

Yêu cầu:
- Export các hàm tiện ích: `pt.getToken()`, `pt.chooseImage()`, `pt.getLocation()`, `pt.openRoom()`, `pt.openDeposit()`, `pt.downloadFile()`, `pt.openFile()`, `pt.setUnreadBadge()`.
- Khi không chạy trong WebView thì tự fallback sang API web:
  - chọn file bằng input file, lấy vị trí bằng geolocation,
  - `openRoom` mở trang `/phong/{id}` của phongtot.com,
  - `downloadFile` tải bằng thẻ `<a download>`.

### 12.1 Mở lại màn phòng native từ trong chat
- **Thẻ phòng ghim, thẻ phòng trong tin nhắn, nút "Xem"** đều gọi `pt.openRoom(roomId)`. Native nhận `nav:room` rồi điều hướng sang **màn Chi tiết phòng có sẵn của app**, dùng deep link `phongtot://room/{id}` hoặc navigation của React Navigation.
- **WebView chat không bị huỷ** khi chuyển màn: giữ trong stack, hoặc giữ mount ẩn. Bấm Back từ màn phòng thì quay lại **đúng cuộc chat và vị trí đang cuộn**.
- **Chiều ngược lại:** ở màn phòng native, bấm "Nhắn môi giới" thì mở ChatScreen và gửi `chat:open { roomId, targetUserId }`. Web mở hoặc tạo hội thoại 1-1 gắn ngữ cảnh phòng đó.
- **Phiếu cọc** gọi `pt.openDeposit(depositId)`, vì thanh toán làm ở màn native.

### 12.2 Tải file qua WebView
- **Lý do phải làm ở native:** WebView không tự tải file được. Android bỏ qua link tải, iOS mở file đè lên màn chat. Vì vậy mọi thao tác "Tải về" hoặc "Lưu ảnh" đều chuyển sang native.
- **Backend:** thêm `GET /api/files/{attachmentId}/download-url`. Endpoint kiểm tra người gọi là thành viên hội thoại, trả về URL `/files/{key}?exp=&sig=&dl=1` hạn 15 phút, header `Content-Disposition: attachment; filename*=UTF-8''<tên gốc>`, có hỗ trợ Range.
- **Web:**
  1. Bấm "Tải về" thì lấy URL tải.
  2. Gọi `pt.downloadFile({ id, url, fileName, mime, kind })`.
  3. Hiện tiến trình trên bong bóng tin theo `file:progress`.
  4. Khi `file:done` thì hiện nút "Mở" (`file:open`) và "Chia sẻ" (`file:share`).
  5. Khi `file:error` thì hiện thông báo lỗi tương ứng. Nếu lỗi là `expired_url` thì tự xin URL mới và tải lại.
- **Native:** viết vào `MOBILE_INTEGRATION.md`:
  - Tải bằng `react-native-blob-util`, có tiến trình, có thể tải tiếp.
  - Ảnh và video lưu vào Thư viện ảnh (`@react-native-camera-roll/camera-roll`, xin quyền). Tài liệu lưu vào thư mục của app.
  - Mở file bằng `react-native-file-viewer`. Chia sẻ bằng `react-native-share`.
- **Xem ảnh toàn màn hình** vẫn làm trên web. Chỉ tải và lưu mới gọi native.
- `MOBILE_INTEGRATION.md` phải ghi rõ các việc phía React Native:
  - `originWhitelist`,
  - `injectedJavaScriptBeforeContentLoaded`,
  - `allowsInlineMediaPlayback`,
  - nút back Android,
  - preload WebView,
  - push FCM rồi `chat:open`,
  - quyền camera, ảnh, vị trí.

---

## 13. Kiểm duyệt & yêu cầu store

- **Màn chat của cả 3 app** phải có menu "…" gồm **Báo cáo** và **Chặn người này** (bắt buộc theo App Store Guideline 1.2).
- **Bộ lọc tự động** (chạy khi lưu tin, quy tắc cấu hình được):
  - Phát hiện số điện thoại, số tài khoản, từ khóa "chuyển khoản riêng", "cọc ngoài" → đặt `FlagReason=off_platform_payment`, `Conversations.IsFlagged=1`.
  - Từ ngữ xúc phạm → `abusive_language`.
- **Mọi thao tác admin** đều ghi `AdminAuditLogs`.

---

## 14. Dữ liệu mẫu (seed): dùng đúng tên trong mockup

- **Participants:**

  | Tên | Vai trò |
  |---|---|
  | Nguyễn Minh Tuấn (MT) | Broker |
  | Trần Thu Hà (TH) | Broker |
  | Lê Văn Nam (LN) | Broker |
  | Phạm Quốc Bảo (QB) | Broker |
  | Hoàng Anh (HA) | Customer |
  | Ngọc Mai (NM) | Customer |
  | Đức Huy | Customer |
  | Nguyễn Thị Lan (CL, "Chị Lan") | Host |
  | Phòng Tốt Hỗ trợ / Thu Hà | Admin |

- **Tòa nhà:**
  - Suha Home Phú Mỹ - Nam Từ Liêm (P.402, từ 3.500.000đ, còn 1 phòng)
  - Friends Team Quan Nhân - Thanh Xuân
  - TA Home Trần Điền - Thanh Xuân
  - BP Home Mỹ Đình - Nam Từ Liêm
- **Hội thoại và tin nhắn:** tái hiện đúng nội dung trong 6 mockup, gồm cả tin bị gắn cờ "Vậy em chuyển khoản tiền cọc trực tiếp cho chị nhé…".

---

## 15. Chạy & kiểm thử

- `docker compose up` khởi động SQL Server và API. API tự chạy migration và seed khi ở môi trường Development.
- **Có endpoint dev `/dev/token?userId=&app=`** để sinh JWT test bằng khóa dev. Chỉ bật trong môi trường Development.
- **Integration test bắt buộc:**
  1. Gửi trùng `ClientMsgId` chỉ tạo 1 tin.
  2. Customer không tạo được hội thoại với Host.
  3. Admin tạo được hội thoại với cả 3 vai trò.
  4. Bị chặn thì không gửi được.
  5. `/sync` trả đủ tin bị lỡ.
  6. Token hết hạn thì Hub ngắt kết nối.
  7. Upload sai định dạng hoặc quá kích thước bị từ chối.
  8. Người không phải thành viên hội thoại không tải được file.
  9. Test kiến trúc (NetArchTest): Domain và Application không phụ thuộc Infrastructure, EF Core, SignalR (mục 2A.1).
- **README** ghi rõ:
  - cách chạy backend, `npm run gen:api` (NSwag), `nx serve chat-web`, `nx serve admin`,
  - cách đổi cấu hình JWT thật,
  - cách chuyển sang MinIO, Redis hoặc Azure SignalR khi mở rộng.

**Hoàn thành khi:**
- Toàn bộ test pass.
- `dotnet build` không có cảnh báo, `dotnet format --verify-no-changes`, `nx lint`, `stylelint` đều sạch. CI (mục 16.4) chạy xanh.
- 6 màn hình hiển thị giống ảnh mockup.
- Gửi và nhận tin realtime giữa 2 tab trình duyệt (Customer ↔ Broker, Admin ↔ Host) hoạt động.

---

## 16. MCP cho AI agent & quy tắc đảm bảo code chuẩn

Mục tiêu:
- AI agent (Claude Code, Cursor, Copilot) **tra cứu đúng tài liệu, đúng thiết kế, đúng database** qua MCP thay vì đoán.
- **Mọi quy tắc code phải được máy kiểm tra** (analyzer, lint, test kiến trúc, CI), không chỉ viết ra cho người đọc.

### 16.1 MCP server cho môi trường phát triển

Tạo `.mcp.json` (Claude Code). Tạo bản tương đương ở `.cursor/mcp.json` (khóa `mcpServers`) và `.vscode/mcp.json` (khóa `servers`).

```json
{
  "mcpServers": {
    "angular-cli": {
      "command": "npx",
      "args": ["-y", "@angular/cli", "mcp"]
    },
    "microsoft-learn": {
      "type": "http",
      "url": "https://learn.microsoft.com/api/mcp"
    },
    "figma": {
      "type": "http",
      "url": "https://mcp.figma.com/mcp"
    },
    "playwright": {
      "command": "npx",
      "args": ["-y", "@playwright/mcp@latest"]
    },
    "sql-dev": {
      "command": "dab",
      "args": ["start", "--mcp-stdio", "role:anonymous", "--config", "tools/mcp/dab-config.dev.json"]
    }
  }
}
```

| MCP | Dùng để | Quy định |
|---|---|---|
| **angular-cli** | Tra tài liệu angular.dev, lấy Angular Best Practices (`get_best_practices`), liệt kê project, chạy build/test/lint | Trước khi viết component mới, **phải gọi `get_best_practices`** |
| **microsoft-learn** | Tra tài liệu chính thức .NET 10, ASP.NET Core, SignalR, EF Core SqlServer | Gặp API .NET không chắc chắn thì tra ở đây, không đoán |
| **figma** | Đọc thiết kế từ file Figma "Phòng Tốt Chat Mockup" (`B0dvTIVBrkPqzWv2invwiQ`) để lấy màu, khoảng cách, cỡ chữ | Ảnh mockup đính kèm là chuẩn cuối cùng. Figma dùng để đo chi tiết |
| **playwright** | Mở `chat-web` và `admin` trên trình duyệt, chụp màn hình, so với ảnh mockup | Mỗi màn hình làm xong **phải chụp so sánh** với mockup tương ứng |
| **sql-dev** | Xem schema, đọc dữ liệu **database dev** qua SQL MCP Server (Data API builder) | **Chỉ trỏ vào database dev**. Cấu hình `tools/mcp/dab-config.dev.json` chỉ cấp quyền `read` cho các bảng `chat.*` (`"permissions": [{ "role": "anonymous", "actions": ["read"] }]`). **Cấm** cấp quyền ghi, cấm dùng với staging/production. Connection string lấy từ biến môi trường `SQL_DEV_CONN` |

Không commit token hay connection string vào các file MCP. Viết hướng dẫn cài `dab` CLI và đăng nhập Figma trong `docs/AI_TOOLING.md`.

### 16.2 Quy tắc cho AI agent: `AGENTS.md`

`AGENTS.md` ở thư mục gốc là **nguồn duy nhất**. `CLAUDE.md` và `.cursor/rules/*.mdc` chỉ tham chiếu tới nó và thêm lệnh build/test. Nội dung tối thiểu:

1. **Kiến trúc** (mục 2A):
   - Không phá quy tắc phụ thuộc giữa các lớp.
   - Mỗi use case một file.
   - Không viết logic trong Hub hay Endpoint.
   - Không trả entity ra ngoài Api.
2. **Bảo mật:**
   - Mọi thao tác chat phải qua `ChatPolicy`.
   - Không log nội dung tin nhắn, token, query `/hubs/chat`.
   - Không nối chuỗi SQL. Dapper luôn dùng tham số.
   - File phải kiểm tra magic bytes và quyền thành viên hội thoại.
3. **Database:**
   - Mọi thay đổi schema phải qua EF Core migration, kèm tên có nghĩa.
   - Không sửa migration đã merge.
   - Truy vấn danh sách dùng keyset, không dùng OFFSET.
   - Không gọi DB trong vòng lặp (N+1).
4. **Frontend:**
   - Chỉ dùng màu và khoảng cách từ `design-tokens`. Không viết mã hex trong component.
   - Component presentational không inject service.
   - Không dùng `any`.
   - Mọi subscription phải tự huỷ (`takeUntilDestroyed`) hoặc dùng signal.
5. **Test:**
   - Use case mới phải có unit test.
   - Endpoint hoặc Hub mới phải có integration test.
   - Sửa bug phải kèm test tái hiện bug đó.
6. **Định nghĩa "xong"** (AI phải tự chạy trước khi báo hoàn thành):
   - `dotnet build -warnaserror`
   - `dotnet format --verify-no-changes`
   - `dotnet test`
   - `npx nx run-many -t lint test build`
   - `npx stylelint "**/*.scss"`
   - chụp Playwright so với mockup nếu có đổi giao diện
7. **Cấm:**
   - Thêm thư viện ngoài danh sách mục 1 mà không ghi lý do vào `docs/DECISIONS.md`.
   - Tắt rule lint hoặc analyzer để cho qua (`#pragma warning disable`, `eslint-disable`) mà không có comment giải thích.
   - Sửa file sinh tự động (`libs/api-client`).

### 16.3 Công cụ tự kiểm tra (bắt buộc cấu hình)

**Backend .NET**
- `Directory.Build.props` áp dụng cho mọi project:
  ```xml
  <Nullable>enable</Nullable>
  <ImplicitUsings>enable</ImplicitUsings>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <AnalysisLevel>latest-recommended</AnalysisLevel>
  <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  <GenerateDocumentationFile>true</GenerateDocumentationFile>
  ```
- Analyzer bổ sung: `SonarAnalyzer.CSharp`, `Meziantou.Analyzer`. Quản lý phiên bản tập trung bằng `Directory.Packages.props` (Central Package Management).
- `.editorconfig`:
  - Quy ước đặt tên: `_camelCase` cho field private, `Async` cho hàm bất đồng bộ.
  - Dùng file-scoped namespace.
  - Mức độ cảnh báo (severity) cho các rule quan trọng: CA2007 tắt cho ASP.NET, CA1848 dùng LoggerMessage…
- **Test kiến trúc** (NetArchTest) trong `UnitTests/ArchitectureTests.cs`:
  - Domain không phụ thuộc gì.
  - Application không tham chiếu Infrastructure, EF Core, SignalR.
  - Handler phải kết thúc bằng `Handler`.
  - Endpoint không gọi trực tiếp `DbContext`.

**Frontend Angular**
- TypeScript `strict: true`, `noUncheckedIndexedAccess`, `noImplicitOverride`. Angular bật `strictTemplates`, `strictInjectionParameters`.
- **ESLint** (`angular-eslint` + `typescript-eslint` strict). Các rule bắt buộc:
  - `@angular-eslint/prefer-on-push-component-change-detection`
  - `@angular-eslint/prefer-standalone`
  - `@typescript-eslint/no-explicit-any`
  - `no-console` (trừ `warn`/`error`)
- **Ranh giới giữa các thư viện** bằng `@nx/enforce-module-boundaries`, gắn tag:
  - `type:ui` (chat-ui) chỉ được import `type:tokens`, `type:util`.
  - `type:data` (chat-core) không được import `type:ui`.
  - `type:feature` được import tất cả.
  - `scope:admin` không được import vào `chat-web`.
- **Prettier** cho TS, HTML, SCSS, JSON.
- **Stylelint**: `color-no-hex` và `declaration-property-value-disallowed-list` cho màu, áp dụng cho mọi file trừ `libs/design-tokens/**`. Bắt buộc dùng `var(--pt-*)`.
- Unit test bằng Vitest hoặc Jest. Ngưỡng độ phủ (coverage) ≥ 80% cho `chat-core`.

**Commit**
- `husky` + `lint-staged`: chạy prettier, eslint, `dotnet format` trên file thay đổi trước khi commit.
- `commitlint` theo Conventional Commits (`feat(chat): ...`, `fix(admin): ...`).

**Hook cho Claude Code** (`.claude/settings.json`): sau mỗi lần AI sửa file (PostToolUse cho `Edit`/`Write`), tự chạy `prettier --write` với file `.ts/.html/.scss` và `dotnet format --include <file>` với file `.cs`.

### 16.4 CI (GitHub Actions hoặc Azure DevOps), chạy cho mọi Pull Request

1. **Backend:**
   - `dotnet restore`
   - `dotnet build -warnaserror`
   - `dotnet format --verify-no-changes`
   - `dotnet test` (Testcontainers SQL Server, gồm cả test kiến trúc)
   - `dotnet list package --vulnerable`
2. **Kiểm tra API client:** sinh lại bằng NSwag từ OpenAPI. Nếu có khác biệt so với `libs/api-client` thì **fail**, nghĩa là quên chạy `gen:api`.
3. **Frontend:**
   - `npm ci`
   - `nx affected -t lint test build`
   - `stylelint`
   - `npm audit --audit-level=high`
4. **Migration:** `dotnet ef migrations has-pending-model-changes` phải trả về không có thay đổi chưa tạo migration.
5. **(Tùy chọn) So sánh giao diện:** chạy Playwright chụp 6 màn hình bằng dữ liệu seed, so với ảnh chuẩn trong `tests/visual/` (sai lệch ≤ 1%).
6. **Bảo vệ nhánh:** không merge khi CI chưa xanh và chưa có ít nhất 1 người review.

