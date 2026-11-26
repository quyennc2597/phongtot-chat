# Kiến trúc — Phòng Tốt Chat

> Bản Mermaid của `design/Architecture.png`, điều chỉnh theo quyết định đã chốt: **.NET 8** (ADR-0002) và **liên thông pfr-api** (ADR-0003).
> Quy tắc code: `AGENTS.md`. Danh sách quyết định: `docs/DECISIONS.md`.

## 1. Tổng thể hệ thống (modular monolith, 1 dịch vụ)

```mermaid
flowchart TB
  subgraph C[1 · Client — UI chat dùng chung Angular chat-web]
    A1[App Phòng Tốt<br/>Khách thuê · RN WebView + pt-bridge]
    A2[Phòng Tốt for Pro<br/>Môi giới · RN WebView + pt-bridge]
    A3[Phòng Tốt for Host<br/>Chủ nhà · RN WebView + pt-bridge]
    A4[Web phongtot.com<br/>nhúng chat-web / &lt;pt-chat&gt;]
    A5[Phòng Tốt for Work<br/>Angular admin]
  end
  GW[nginx / IIS · HTTPS + WebSocket · X-Accel-Redirect<br/>chat.phongtot.com]
  subgraph B[3 · Backend ASP.NET Core .NET 8]
    REST[REST /api/* · Minimal API<br/>FluentValidation · RateLimiter · OpenAPI]
    HUB[SignalR ChatHub /hubs/chat<br/>group conv:id · user:id]
    APP[Application<br/>ChatPolicy · handlers · AutoModerator]
    AUTH[Xác thực JWT pfr-api<br/>HS256 · nameid/app → Participant]
    FILE[/files · IFileStorage · tusdotnet<br/>URL ký HMAC 15 phút]
  end
  subgraph D[4 · Dữ liệu & dịch vụ ngoài]
    SQL[(SQL Server · schema chat<br/>EF Core ghi · Dapper đọc)]
    MEM[IMemoryCache + ConcurrentDictionary<br/>online · typing · cache]
    HF[Hangfire SQL<br/>push · dọn file · broadcast]
    FCM[FCM]
    DISK[(Ổ đĩa máy chủ<br/>chat/yyyy/MM/dd/conv/guid_epoch.ext)]
    PFR[pfr-api Phòng Tốt<br/>/User/GetProfile · /Building/Detail]
  end
  subgraph S[5 · Mở rộng sau]
    RED[Redis backplane / Azure SignalR]
    MINIO[MinIO — giữ nguyên key]
  end
  C -->|HTTPS / WSS| GW
  GW --> REST & HUB & FILE
  REST --> APP
  HUB --> APP
  AUTH --> APP
  APP --> SQL
  APP --> MEM
  APP -->|enqueue| HF --> FCM
  APP -->|Typed HttpClient + Resilience + cache 5'| PFR
  FILE --> DISK
  MEM -.khi > 1 server.-> RED
  DISK -.khi cần.-> MINIO
```

## 2. Sơ đồ lớp (Clean Architecture)

```mermaid
flowchart LR
  Api[PhongTot.Chat.Api<br/>Program.cs · Endpoints/* · Hubs/ChatHub<br/>Auth/* · Middleware · SignalRNotifier]
  Inf[PhongTot.Chat.Infrastructure<br/>ChatDbContext + Configurations · DapperReadDb<br/>LocalDiskStorage · FcmPushSender · Hangfire jobs<br/>PhongTot* gateways / Fake* · PresenceTracker]
  App[PhongTot.Chat.Application<br/>Abstractions · Policies/ChatPolicy<br/>Conversations · Messages · Files · Moderation · Admin]
  Dom[PhongTot.Chat.Domain<br/>Entities · ValueObjects · Enums · DomainException]
  Api --> App --> Dom
  Inf --> App
  Inf --> Dom
  Api -. chỉ Program.cs đăng ký DI .-> Inf
```

| Lớp | Được tham chiếu | Cấm |
|---|---|---|
| Domain | (không gì) | EF Core, SignalR, ASP.NET, mọi project khác |
| Application | Domain, FluentValidation, `Microsoft.Extensions.*.Abstractions` | Infrastructure, Api, EF Core, SignalR, Dapper |
| Infrastructure | Application, Domain, EF Core, Dapper, Hangfire, FirebaseAdmin | Api |
| Api | Application, Domain; Infrastructure **chỉ tại Program.cs** | gọi `DbContext` trực tiếp trong Endpoint/Hub |

Ngoại lệ có kiểm soát: `SignalRNotifier : IRealtimeNotifier` ở **Api** (cần `IHubContext<ChatHub>`, ChatHub ở Api) — ADR-0005.

**Cổng (port) trong `Application/Abstractions`** và nơi hiện thực:

| Port | Hiện thực (giai đoạn 1) | Thay thế sau |
|---|---|---|
| `IChatDbContext` (ghi) | `ChatDbContext` EF Core — Infrastructure | — |
| `IReadDb` (đọc) | `DapperReadDb` — Infrastructure | — |
| `IFileStorage` | `LocalDiskStorage` | `MinioStorage` |
| `IFileUrlSigner` | `HmacFileUrlSigner` | — |
| `IRealtimeNotifier` | `SignalRNotifier` — **Api** | không đổi khi thêm Redis/Azure SignalR |
| `IPresenceTracker` | `InMemoryPresenceTracker` (`ConcurrentDictionary`) | `RedisPresenceTracker` |
| `IBackgroundJobs` | `HangfireBackgroundJobs` | — |
| `IPushSender` | `FcmPushSender` | — |
| `IRoomCatalog`, `IAppointmentGateway`, `IDepositGateway`, `IUserDirectory` | `PhongTot*` (Typed HttpClient → pfr-api) / `Fake*` khi `PhongTot:UseFake=true` | — |
| `ICurrentUser` | `HttpCurrentUser` (claim JWT → `EnsureParticipant`) — Api | — |
| `IClock` | `SystemClock` | — |

## 3. Luồng xác thực với JWT của pfr-api

```mermaid
sequenceDiagram
  autonumber
  participant Cl as Client (web / WebView / admin)
  participant SSO as SSO Phòng Tốt (pfr-api)
  participant Api as Chat Api (JwtBearer)
  participant Cur as ICurrentUser
  participant Ens as EnsureParticipantHandler
  participant Dir as IUserDirectory → pfr-api
  participant DB as ChatParticipants
  Cl->>SSO: /User/Login (ngoài phạm vi chat)
  SSO-->>Cl: JWT HS256 (iss=aud=https://phongtot.com, nameid, given_name, roles, avatar…)
  Cl->>Api: Authorization: Bearer … (+ X-App-Type nếu token không có claim app)<br/>Hub: /hubs/chat?access_token=…&app=…
  Api->>Api: Validate chữ ký, issuer, audience, **exp** (MapInboundClaims=false)
  Api->>Cur: GetActorAsync
  Cur->>Cur: UserId = sub ?? nameid · Tên = name ?? given_name ?? unique_name
  Cur->>Cur: AppType = claim app → X-App-Type/app (kiểm tra role cho phép) → suy từ roles
  Cur->>Ens: (UserId, AppType, tên, avatar, phone)
  Ens->>DB: upsert (UserId, AppType) — UX_Participants_User_App
  alt claim thiếu tên/avatar
    Ens->>Dir: GetProfileAsync(userId) — lỗi/timeout → null, giữ snapshot cũ
  end
  Ens-->>Cur: Actor(ParticipantId, UserId, AppType, DisplayName)
  Cur-->>Api: Actor → truyền vào handler
```

Ánh xạ AppType: `PFR|customer → Customer(1)`, `PFP|broker → Broker(2, cần role Agent)`, `PFH|host → Host(3, cần role Owner)`, `PFW|admin → Admin(4, chỉ role trong Auth:AdminRoles, mặc định Admin|Manager — ADR-0017)`. Customer luôn được. Không khớp role → 403 `app_not_allowed`. Chi tiết: ADR-0003. Participant `Banned` bị từ chối đọc/gửi/tải file (ADR-0016).

Hub: lưu `exp` vào `Context.Items`; mỗi lần gọi method, quá hạn → `Context.Abort()` + `HubException("token_expired")`. Client dùng `accessTokenFactory` lấy token mới nhất (web: phiên Phòng Tốt; WebView: bridge `auth:token`).

## 4. Luồng gửi tin (PROMPT 6.3)

```mermaid
sequenceDiagram
  autonumber
  participant Cl as Client (optimistic UI, clientMsgId)
  participant Hub as ChatHub / POST endpoint
  participant H as SendMessageHandler
  participant Pol as ChatPolicy
  participant Db as IChatDbContext (EF Core)
  participant N as IRealtimeNotifier (SignalR)
  participant J as IBackgroundJobs (Hangfire)
  Cl->>Hub: SendMessage({conversationId, clientMsgId, type, content, payload})
  Hub->>H: HandleAsync(actor, cmd, ct)
  H->>H: Validator (FluentValidation)
  H->>Db: GetConversationAsync (kèm Members)
  H->>Pol: CanRead / CheckSend (locked, restricted, banned) · chặn (IsBlockedEitherWay)
  H->>Db: FindMessageByClientIdAsync → có thì trả tin cũ (idempotent, SAU policy — D-024)
  H->>H: PayloadNormalizer (snapshot phòng/lịch hẹn/cọc) · AutoModerator (FlagReason)
  H->>Db: ExecuteInTransactionAsync: ClearTracking · tải lại + kiểm tra lại policy (ADR-0013) · INSERT Messages · UPDATE Conversations.LastMessage* · UnreadCount += 1
  Note over Db: Trùng ClientMsgId đồng thời → UniqueConstraintViolationException → ClearTracking → trả tin đã có
  H->>N: MessageCreatedAsync (group conv:{id}) — SAU commit
  H->>J: EnqueueMessagePush(messageId) → FCM cho người offline
  H-->>Hub: Result {messageId, clientMsgId, createdAt}
  Hub-->>Cl: ack → ghép theo clientMsgId
```

## 5. Luồng file (ký URL theo participant — ADR-0006)

```mermaid
sequenceDiagram
  autonumber
  participant Cl as Client
  participant Api as POST /api/files · /api/files/tus
  participant Up as UploadFileHandler
  participant St as IFileStorage (LocalDisk)
  participant Sg as IFileUrlSigner
  participant F as GET /files/{key}?p=&exp=&sig=&dl=
  participant Sv as ServeFileHandler
  Cl->>Api: multipart stream (ảnh đã resize + thumbnail client)
  Api->>Up: Policy CanSend · magic bytes · giới hạn kích thước
  Up->>St: SaveAsync(key, stream, maxBytes) — CreateNew, SHA-256 khi ghi
  Up-->>Cl: {attachmentId, key, thumbKey} (Attachment = Pending)
  Note over Cl,Up: Gửi tin Image/File kèm attachmentId → Attached. Pending > 24h → job Hangfire xoá
  Cl->>Api: lấy MessageDto / GET /api/files/{id}/download-url
  Api->>Sg: CreateSignedUrl(key, participantId người xem, dl)
  Sg-->>Cl: /files/{key}?p=123&exp=…&sig=HMAC(key|p|exp|dl)
  Cl->>F: <img src> (không JWT) hoặc native tải (dl=1)
  F->>Sv: Validate chữ ký + hạn → p là thành viên (ChatPolicy.CanRead)?
  Sv-->>F: PhysicalPath → PhysicalFile/X-Accel-Redirect (Range, Content-Disposition khi dl=1)
```

Key: `chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext}` (UTC) — `conversationId` trong key cho phép kiểm tra thành viên mà không cần tra DB theo key.

## 6. Realtime & đồng bộ

- Kết nối Hub: xác thực → `Actor` → `IPresenceTracker.Connected` → join `user:{participantId}` và mọi `conv:{id}` (từ `IReadDb.GetConversationIdsAsync`).
- Sự kiện server→client: `message`, `messageUpdated`, `read`, `typing`, `conversationUpdated`, `presence`, `forceLogout`.
- Typing: throttle 3 giây (`TryRegisterTyping`). Rate limit 20 tin/10 giây/người (RateLimiter + kiểm tra trong Hub).
- Hội thoại mới: `IRealtimeNotifier.JoinConversationAsync` thêm kết nối của các thành viên vào group (qua `user:` → client gọi lại hoặc server tra connection).
- Mất kết nối: client `withAutomaticReconnect([0,2000,5000,10000,30000])`, `onreconnected` → `GET /api/sync?sinceMessageId=lastId` (tối đa 500). Tin offline nằm trong Dexie, gửi lại cùng `clientMsgId` → không trùng.
- Admin giám sát: `JoinConversation(id)` chỉ đọc (ChatPolicy.CanRead, không CanSend trừ Support).

## 7. Sẵn sàng mở rộng (không phải sửa nghiệp vụ)

| Khi | Làm gì | Code nghiệp vụ |
|---|---|---|
| > 1 máy chủ API | `services.AddSignalR().AddStackExchangeRedis(...)` hoặc `.AddAzureSignalR()`; thay `InMemoryPresenceTracker` bằng bản Redis; sticky session nếu không dùng Azure SignalR | Không đổi — Application chỉ biết `IRealtimeNotifier`, `IPresenceTracker` |
| Cache phân tán | `IDistributedCache` cho gateway pfr-api | Không đổi (cache nằm trong Infrastructure) |
| Lưu file ngoài đĩa | `MinioStorage : IFileStorage`, `mc mirror` giữ nguyên key (`docs/MIGRATE_TO_MINIO.md`); `TryGetPhysicalPath` trả `null` → stream/presigned | Không đổi |
| Nâng .NET 10 | Đổi `TargetFramework` trong `Directory.Build.props` + nâng gói Microsoft.* lên 10.x | Không đổi (ADR-0002) |
| Tách dịch vụ | Mỗi thư mục tính năng trong Application là module độc lập theo port | Không đổi ranh giới |
