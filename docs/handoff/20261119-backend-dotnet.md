# Handoff — backend-dotnet — 19/11/2026

## Đã làm

### A. Application (mỗi use case 1 file: Command/Query + Validator + Handler + Result)
- `Moderation/ReportMessage.cs` (dùng `ChatPolicy.CanReport`), `Moderation/BlockUser.cs` (Block + Unblock; Block cần `conversationId` của hội thoại Direct chung → `ChatPolicy.CanBlock`).
- `Devices/RegisterDevice.cs` (Register + Unregister; token chuyển chủ khi đăng nhập lại cùng máy).
- `Notifications/SendMessagePush.cs` (job: push cho thành viên khác người gửi, offline, không mute; xoá token chết) + `PushDispatcher` (chia lô 500 token, dùng chung với broadcast).
- `Participants/SearchParticipants.cs` (DB local + `IUserDirectory.SearchAsync`, gộp theo UserId+AppType, local ưu tiên).
- `Admin/`: `AdminStartConversation`, `HideMessage`, `LockConversation`, `ResolveConversation` (+ unflag), `AssignConversation`, `RestrictParticipant` (+ forceLogout; Banned luôn forceLogout), `ResolveReport` (+ ẩn tin), `MonitorConversations` (+ `WatchConversationHandler` ghi audit `conversation.view`), `GetAdminCounts`, `Broadcast` (Create + `RunBroadcastHandler` duyệt keyset theo lô 500), `Templates/GetTemplates`, `Templates/SaveTemplate`, `AdminAudit.cs` (`AdminAuditWriter`, `AdminActions`, `AuditTargets`, `AdminGuard`). MỌI thao tác ghi của admin đều ghi `AdminAuditLogs` (cùng SaveChanges với thay đổi).
- `Common/PhongTotApps.cs` (PFR/PFP/PFH/PFW ↔ AppType, FromRoles/AllowedApps như pfr-api, parse claim `roles` JSON), `Common/ValidationExtensions.cs`.
- `DependencyInjection.cs`: `AddApplication(IConfiguration)` — quét class public kết thúc `Handler`, + ConversationOpener/ParticipantResolver/PayloadNormalizer/PushDispatcher/AdminAuditWriter (scoped), AutoModerator (singleton), validators, Options `Moderation`, `Files`.

### Quyết định Tech Lead vòng 1 (decisions-1) + #13 + #17
1. `ChatPolicy.CheckSend(actor, sender, conversation)` → `Error?` (policy_denied / conversation_locked / participant_restricted). `CheckStartDirect` từ chối người nhận Banned (`target_unavailable`).
2. Direct do admin mở = của chung đội admin: `Conversation.IsAdminShared` (Direct có AssignedAdminParticipantId). Admin khác gửi được, KHÔNG thêm thành viên; `Conversation.AddMessage` cho phép admin không phải thành viên khi IsAdminShared.
3. `ChatPolicy.CanReport/CanBlock/CanModerate/CanMonitor`, dùng trong ReportMessage/BlockUser/AdminGuard.
4. SendMessage: kiểm tra trùng ClientMsgId SAU CanRead/CanSend.
5. `ChatParticipant.UserName` (claim `unique_name`); `Create(userId, userName, appType, …)`, `UpdateProfile(userName, displayName, avatar, phone)`. `EnsureParticipantCommand` thêm `UserName`. `ParticipantDto.UserName`.
6. JWT: MỘT scheme, `Jwt:Issuer` + `Jwt:Issuers[]` → ValidIssuers; HS256 (`SigningKey`) / RS256 (`Authority`).
7. `SignFileUrls`: tối đa 100 key và 20 hội thoại khác nhau (`too_many_conversations`). `LocalDiskStorage` kiểm tra full path nằm trong RootPath (ngoài `StorageKey.TryParse`).
8. #13: `PairKey.CreateForSupportTeam(targetId, ctx)` = `"0:{targetId}:{ctxType}:{ctxId}"`; `Conversation.StartDirect` (creator admin) và `ConversationOpener` (sender admin) dùng khóa này → mọi admin dùng lại một hội thoại. `StartDirect` ném nếu target là admin.
9. #17: `SendMessageHandler` — lambda trong `ExecuteInTransactionAsync` gọi `ClearTracking()`, tự tải lại conversation/sender/attachment, kiểm tra lại `CheckSend`, rồi mới AddMessage/Save (kết quả qua `SendOutcome`). Không handler nào khác dùng `ExecuteInTransactionAsync`.

### B. Infrastructure (ngoài Persistence/ReadDb)
- `Storage/LocalDiskStorage.cs` (CreateNew, SHA-256 khi ghi, vượt max → xoá file dở + `FileTooLargeException`, chống traversal 2 lớp), `Storage/HmacFileUrlSigner.cs` (khóa `Files:UrlSigningKey` ≥32 byte, so sánh hằng thời gian), `Storage/StorageOptions.cs`.
- `Push/FcmPushSender.cs` + `NoopPushSender` (khi chưa cấu hình `Firebase:CredentialsPath|CredentialsJson`).
- `Realtime/InMemoryPresenceTracker.cs`, `Time/SystemClock.cs` (làm tròn ms).
- `PhongTot/PfrApiClient.cs` (typed HttpClient + `AddStandardResilienceHandler`, parse lỏng ReturnResult, không log query), `PfrUserDirectory` (GetProfile?userName= / SearchUser), `PfrRoomCatalog` (/Apartment/Detail?id=, /Building/Detail?id=) + cache 5 phút, `PfrAppointmentGateway`/`PfrDepositGateway` (trả null + TODO), `FakePhongTot.cs` (Fake* khớp id seed của dba: `seed-*`, `suha-phu-my-p402`, `seed-apt-p402`, `seed-dep-p402`…).
- `Jobs/ChatJobs.cs`: `ChatJobs` (push, broadcast, cleanup), `HangfireBackgroundJobs`, `InProcessBackgroundJobs` (khi `Hangfire:Enabled=false`), recurring `cleanup-orphan-files` (cron `0 20 * * *` UTC = 03:00 VN).
- `DependencyInjection.cs`: `AddInfrastructure(IConfiguration, IHostEnvironment)` gọi `AddChatPersistence`; `IServiceProvider.UseChatRecurringJobs()`.

### C. Api
- `Program.cs`: Serilog (console + file theo ngày giữ 30, Seq nếu `Serilog:WriteTo:Seq:Args:serverUrl`/`Serilog:SeqUrl`; `Microsoft.AspNetCore`/`System.Net.Http.HttpClient` ≥ Warning để không log URL có `access_token`/`sig`; request log chỉ path), CorrelationId (`X-Correlation-Id`), ProblemDetails, RateLimiter, CORS `Cors:AllowedOrigins[]`, health `/health/live` `/health/ready` (sqlserver, storage <20% → Degraded, hangfire), OpenTelemetry `/metrics` khi `Metrics:Enabled`, Swagger `/swagger/v1/swagger.json` + Scalar `/scalar/v1` khi `Swagger:Enabled` (mặc định Dev), Hangfire dashboard `/hangfire` (chỉ local, `Hangfire:DashboardEnabled`), Dev: `InitializeChatDatabaseAsync(seedDevData)` của dba (lỗi SQL → log, vẫn chạy), `/dev/token`.
- `Auth/`: `JwtOptions`, `AuthSetup` (JwtBearer, MapInboundClaims=false, `access_token` query CHỈ cho `/hubs/chat`, policy ChatUser/ChatAdmin), `ChatIdentityReader` (claim pfr-api + `app` claim → `X-App-Type`/`?app=` có kiểm tra role → FromRoles), `ActorResolver` (cache 5 phút) + `HttpCurrentUser`, `DevTokenEndpoint`.
- `Hubs/ChatHub.cs`: SendMessage/MarkRead/Typing/JoinConversation/LeaveConversation (tên method client giữ nguyên qua `[HubMethodName]`), exp trong Context.Items → Abort + `HubException("token_expired")`, auto join `user:*`/`conv:*`, presence, rate limit 20 tin/10s; lỗi nghiệp vụ → `HubException(<code>)`.
- `Realtime/SignalRNotifier.cs` (+ `ConnectionRegistry`, tên group/sự kiện), `Realtime/ChatMetrics.cs` (+ `HubSendRateLimiter`).
- `Endpoints/`: `ConversationEndpoints`, `AccountEndpoints`, `FileEndpoints` (multipart stream thủ công, `GET /files/{**key}` Range + Content-Disposition `filename*=UTF-8''` hoặc `X-Accel-Redirect`), `TusEndpoints` (`/api/files/tus` + `GET /api/files/tus-result/{fileId}`), `AdminEndpoints`, `Contracts`, `ResultHttp`, `RateLimitPolicies`.
- `Middleware/`: `ChatExceptionHandler` (ErrorKind/DomainException/SqlException… → ProblemDetails có `code`), `CorrelationIdMiddleware`, `StorageHealthCheck` + `HealthResponseWriter`. `Options/ApiStorageOptions.cs` (Api không tham chiếu Infrastructure ngoài Program.cs).
- `appsettings.json` (không bí mật), `appsettings.Development.json` (khóa DEV ghi rõ `DEV-ONLY…NOT-FOR-PRODUCTION`), `Properties/launchSettings.json` (http://localhost:5080).

## Bảng REST (đều dưới JWT trừ `/files/**`)
`GET/POST /api/conversations`, `GET /api/conversations/{id}`, `GET|POST /api/conversations/{id}/messages`, `POST /api/conversations/{id}/read`, `GET /api/unread-count`, `GET /api/sync`, `POST /api/messages/{id}/report`, `POST|DELETE /api/blocks/{participantId}` (POST cần `?conversationId=`), `POST /api/devices`, `POST /api/devices/unregister`, `POST /api/files` (multipart: các trường → `thumbnail` → `file` CUỐI), `POST /api/files/sign`, `GET /api/files/{attachmentId}/download-url`, `* /api/files/tus`, `GET /api/files/tus-result/{fileId}`, `GET /files/{**key}?p=&exp=&sig=&dl=`, `GET /api/participants/search` (admin), `/api/admin/{monitor/conversations, counts, conversations, conversations/{id}/(watch|lock|resolve|assign), messages/{id}/hide, participants/{id}/restrict, reports/{id}/resolve, templates (GET/POST), templates/{id} (PUT), broadcasts}`.
JSON: camelCase, enum dạng chuỗi camelCase (REST + SignalR). `MessageDto.payload` là chuỗi JSON; request gửi tin nhận `payload` là object.

## Thay đổi interface / hợp đồng (báo Tech Lead, dba, frontend, QA)
- `IUserDirectory.GetProfileAsync(string userId, string? userName, CancellationToken)` (thêm userName).
- Domain: `ChatParticipant.UserName`; `ChatParticipant.Create(userId, userName, appType, displayName, avatar, phone, now)`; `UpdateProfile(userName, displayName, avatar, phone)`; `Conversation.IsAdminShared`; `PairKey.CreateForSupportTeam`; `Conversation.StartDirect` ném khi target là admin; `AddMessage` cho admin không là thành viên khi IsAdminShared.
- Application: `ChatPolicy.CheckSend/CanReport/CanBlock/CanModerate/CanMonitor`; `CanSend` thêm nhánh IsAdminShared. (TL đề xuất tham số `counterparts` cho CheckSend — không cần vì suy được từ `AssignedAdminParticipantId`.) `EnsureParticipantCommand(UserId, UserName, AppType, …)`; `ParticipantDto.UserName`; `SignFileUrlsHandler.MaxConversations = 20`; `BlockUserCommand(ParticipantId, ConversationId)`.
- Không đổi `IChatDbContext`, `IReadDb`, `Ports.cs` ngoài IUserDirectory.

## Lệnh đã chạy & kết quả
- `dotnet build PhongTot.Chat.sln --no-incremental` → **0 lỗi, 0 cảnh báo** (cả Persistence/ReadDb của dba).
- `dotnet format --verify-no-changes`: sạch phần của tôi; còn ENDOFLINE (CRLF) ở `Application/Abstractions/IChatDbContext.cs` và `Application/Messages/PayloadNormalizer.cs` (không do tôi sửa — chủ sở hữu chạy `dotnet format`).
- Chạy API (runtime .NET 8, `Hangfire__Enabled=false`, KHÔNG có SQL Server): khởi động OK; `/health/live` 200; `/health/ready` báo sqlserver Unhealthy, storage Healthy; `/swagger/v1/swagger.json` 200 (29 path); `/dev/token` OK; `/hubs/chat/negotiate?app=PFR` 200; `/api/unread-count` → 503 `database_unavailable` (không có DB); `/api/admin/counts` với token khách + `X-App-Type: PFW` → 403; `/files/...` chữ ký sai → 403 `invalid_signature`; `/metrics` 200.
- `dotnet test`: chưa có test (QA).
- CHƯA chạy: luồng end-to-end với SQL Server (không có docker/SQL), Hangfire với SQL, FCM thật, tus thật.

## Việc còn lại / rủi ro
- **pfr-api định danh**: chat dùng `nameid` (Id số) làm UserId; `/User/Autocomplete` không trả Id → dùng `/User/SearchUser` và bỏ bản ghi thiếu Id. `RoleType` (TypeId) cho môi giới tạm = 2 (Nhân viên) — cần xác nhận. `/Building/Detail` / `/Apartment/Detail` chỉ trả UserName (Manager/UserName) cho môi giới/chủ nhà → `RoomInfo.BrokerUserId/HostUserId` đang là **UserName**, không khớp nameid → "Nhắn môi giới từ trang phòng" với pfr-api thật cần endpoint trả Id (Fake thì khớp). Lịch hẹn/phiếu cọc: chưa có API (trả null → thẻ bị từ chối khi không dùng Fake).
- HS256 của pfr-api: .NET 8 yêu cầu khóa ≥ 256 bit; nếu `Jwt:Key` của pfr-api ngắn hơn sẽ không validate được → cần xác nhận.
- Broadcast hiện chỉ gửi push FCM (không tạo tin trong hội thoại).
- Tus: chưa hỗ trợ thumbnail kèm (client có thể tải ảnh thu nhỏ qua `POST /api/files` riêng); tus temp hết hạn 24h nhưng chưa có job gọi `RemoveExpiredFilesAsync`.
- Presence/ConnectionRegistry/HubSendRateLimiter trong bộ nhớ → một máy chủ (mở rộng: Redis).
- `LastMessagePreview` vẫn giữ nội dung tin sau khi admin ẩn tin (Domain chưa cập nhật preview).
- Banned/Restricted vẫn đọc được (Actor không mang Status); gửi bị chặn bởi CheckSend.

## Cần ai làm gì
- **qa-test-engineer**: unit test `PairKey.CreateForSupportTeam` (định dạng `0:{target}:{ctx}:{id}`; target ≤0 ném; hai admin khác nhau mở cùng target+ngữ cảnh → cùng khóa; khác `PairKey.Create`), `ChatPolicy.CheckSend/CanReport/CanBlock`, `Conversation.AddMessage` với admin không thành viên (IsAdminShared), `PhongTotApps` (Parse/FromRoles/AllowedApps/ParseRoles), `HmacFileUrlSigner` (hết hạn, sai p/dl), `LocalDiskStorage` (vượt max xoá file, key traversal), SendMessage retry (#17). Integration: 15 mục PROMPT; token dev qua `/dev/token?userId=seed-…&app=…` + header `X-App-Type`/`?app=`; hub nhận lỗi qua `HubException` message = code.
- **frontend-angular**: Hub method names giữ nguyên; enum JSON camelCase string; gửi `X-App-Type` (REST) và `?app=` (Hub); upload multipart: trường trước, `thumbnail`, `file` cuối; tus metadata `conversationId, filename, width, height, durationSec`, chunk ≤ 5MB, kết quả ở `/api/files/tus-result/{fileId}`.
- **devops**: tên cấu hình đã khớp (`ConnectionStrings:ChatDb`, `Storage:RootPath|UseXAccelRedirect|XAccelPrefix`, `Files:UrlSigningKey`, `Hangfire:Enabled|DashboardEnabled`, `Metrics:Enabled`, `Cors:AllowedOrigins`, `Swagger:Enabled`, `Database:MigrateOnStartup|SeedDevData`). Swagger chỉ bật khi Development hoặc `Swagger__Enabled=true` (CI api-client chạy Development → OK). Tus ở `/api/files/tus` (sửa nginx từ `/api/uploads`).
- **dba-sqlserver**: đã dùng `InitializeChatDatabaseAsync`; Hangfire dùng schema `hangfire` trên cùng `ChatDb`.
- **solution-architect**: đã ghi 2 dòng gói vào `docs/DECISIONS.md`; CRLF ở 2 file Application nói trên.

---

## Vòng sửa 1 (20/11/2026)

### ĐÃ xong
- **Quyết định #20 / C-02**: JSON enum GHI ra SỐ, ĐỌC nhận số hoặc tên (`Api/Json/NumericEnumConverter.cs`, REST + SignalR); query `filter` nhận `all|unread|support|0|1|2` không phân biệt hoa thường (`EnumQuery`), sai → 400 `invalid_filter`.
- **H-03**: group SignalR `admins` (admin tự join khi kết nối); `IRealtimeNotifier.AdminInboxUpdatedAsync` phát `conversationUpdated {conversationId}` cho mọi admin khi có tin ở Support hoặc Direct của đội admin, và khi mở Support mới.
- **H-06**: `Admin/DismissMessageFlag.cs` + `POST /api/admin/messages/{id}/dismiss-flag` (204, audit `message.dismiss_flag`; bỏ cờ hội thoại nếu 200 tin gần nhất không còn tin gắn cờ).
- **M-01**: `presence` gửi `{participantId, isOnline}`.
- **M-02 / BUG-003**: `Messages/NotifyTyping.cs` (throttle + CanSend), Hub không còn `IChatDbContext`; `IRealtimeNotifier.TypingAsync` (GroupExcept mọi kết nối của người gõ).
- **M-03 / M-04 / BUG-002**: `Files/AuthorizeUpload.cs` (CanRead + CheckSend + chặn) dùng cho `POST /api/files` và tus `OnBeforeCreate`; endpoint chỉ map Result.
- **M-05**: `canSend` của chi tiết hội thoại xét khóa / hạn chế / chặn.
- **M-06 / #19**: `Conversation.OnMessageHidden` → preview "Tin nhắn đã bị ẩn" (HideMessage, ResolveReport) + `conversationUpdated`.
- **#18**: `RoomInfo.BrokerUserName/HostUserName`, `ParticipantRef(…, UserName)`, `ParticipantResolver` tra UserId qua `GetProfileAsync(null, userName)`; Pfr/Fake cập nhật.
- **D-022**: `IUserDirectory.GetProfileAsync(string? userId, string? userName, ct)` (ít nhất một có giá trị).
- **L-01** broadcast + audit trong một transaction; **L-02** lỗi enqueue push không làm hỏng gửi tin; **L-03** tin đầu lỗi vẫn trả hội thoại + `firstMessageError`; **L-06** Fake lịch hẹn dùng `IClock`.
- **BUG-001**: thêm từ khóa ("chuyển khoản tiền cọc trực tiếp", "cọc trực tiếp"…) + quy tắc cụm (cụm chuyển tiền + cụm ngoài nền tảng trong cùng tin).
- **BUG-004 / #23**: `POST /api/admin/conversations` → 201 + Location khi tạo mới, 200 khi dùng lại.
- **BUG-005 / #24**: `unsupported_file_type` → 415, `file_too_large` → 413. download-url người ngoài GIỮ 404.
- **BUG-006 / #25**: token hết hạn → gửi `forceLogout {reason:"token_expired"}` cho Caller, ném `HubException("token_expired")`, ngắt sau 500 ms.
- **#26 (S-01)**: `/dev/token` chỉ map khi Development + `DevAuth:Enabled=true` + `PhongTot:UseFake=true` + `Jwt:SigningKey` bắt đầu `DEV-ONLY-`; token dev dùng issuer `https://dev.chat.phongtot.local` (chỉ thêm vào ValidIssuers khi DevAuth bật).
- **#27 (S-02)**: `Actor.Status`; `EnsureParticipant` trả 403 `participant_banned` khi Banned; `CanRead/CanSend` từ chối Banned; ServeFile 403 `participant_banned`; forceLogout xoá cache Actor + Abort mọi kết nối Hub phía server (`ConnectionRegistry.AbortAll`).
- **#28 (S-03)**: `Auth:AdminRoles` (mặc định Admin, Manager). Xin app Admin mà thiếu role → 403 `app_not_allowed`; suy từ role Work khác → Customer.
- **#29 (S-04)**: `MapHub(…, CloseOnAuthenticationExpiration = true)`.
- **#30 (S-05)**: `MonitorReadAuditor` ghi `monitor_read` (≤1/admin/hội thoại/giờ) ở GetMessages, GetConversation, GetDownloadUrl khi admin không là thành viên.
- **#31 (S-06)**: OpenTelemetry Hosting 1.15.3 / AspNetCore 1.15.2 / Prometheus 1.15.3-beta.1 (OpenTelemetry.Api ≥ 1.15.3 đã vá); `Microsoft.AspNetCore.SignalR.Client` 8.0.34.
- **Devops bổ sung**: `UseForwardedHeaders` (`ForwardedHeaders:KnownProxies|KnownNetworks`), `/files` thêm `Content-Security-Policy: default-src 'none'; sandbox` + `nosniff`, rate limit `/files` theo IP; Swagger tôn trọng `Swagger:Enabled`.
- **Security thấp**: S-07 (ngoài Development thiếu issuer/audience → không khởi động), S-08 (whitelist brand MP4), S-09 (không ký / phát tệp đã xoá hoặc thuộc tin bị ẩn, trừ admin), S-10 (tus: chỉ người tạo PATCH/HEAD/DELETE; tắt concatenation), S-11 (payload location sai kiểu → không 500), S-12 (rate limit mọi Hub method; bucket riêng 60/10s).

### CHƯA xong / cần người khác
- **Testcontainers** vẫn 3.10.0 (SSH.NET High chỉ trong IntegrationTests): bản vá ≥ 4.14 làm `new MsSqlBuilder()` obsolete → lỗi build `-warnaserror` trong `tests/…/TestDatabase.cs` (của QA). **QA**: đổi sang `new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")` rồi nâng `Testcontainers.MsSql` lên 4.17.0.
- **M-07** (hộp thư admin gồm Direct của đội admin) — dba (ReadDb). **M-08** (`/api/admin/participants/rooms`) và **L-04** (số điện thoại thật) — chờ product-analyst.
- Interface đổi trong vòng này: `IRealtimeNotifier.TypingAsync`, `IRealtimeNotifier.AdminInboxUpdatedAsync`, `IUserDirectory.GetProfileAsync(string?, string?, ct)`, `RoomInfo.BrokerUserName/HostUserName`, `ParticipantRef.UserName`, `Actor.Status`, `AdminStartConversationResult.FirstMessageError`, `ChatIdentityReader.Read(user, http, adminRoles)` (giữ overload cũ).

### Lệnh đã chạy & kết quả
- `dotnet build PhongTot.Chat.sln -warnaserror` → 0 lỗi, 0 cảnh báo. `dotnet format --verify-no-changes` → sạch.
- `dotnet list package --vulnerable --include-transitive` (khi thử Testcontainers 4.17): sạch; với 3.10.0 còn SSH.NET (chỉ test).
- `dotnet test`: **UnitTests 250/250 pass. IntegrationTests 39/41 pass**, 2 đỏ:
  1. `FileTests.IT8_download_url_cua_nguoi_ngoai_tra_403_theo_US064` mong 403. Code trả 404 theo **quyết định #24** → QA sửa test.
  2. `HubTests.IT6_token_het_han…` nhận `InvalidOperationException` (kết nối đã đóng). Nguyên nhân: **#29** `CloseOnAuthenticationExpiration` đóng kết nối ngay khi token hết hạn, nên lời gọi lúc 5s không còn kết nối để nhận `HubException`. Hai quyết định #25 và #29 xung đột với kịch bản test này → Tech Lead chọn: giữ #29 và đổi test (client nhận `forceLogout`/đóng kết nối), hoặc bỏ #29 và dùng timer đóng kết nối sau `exp` + ân hạn.

### Bảng endpoint cuối (cho frontend)
Như bảng ở trên, thêm `POST /api/admin/messages/{id}/dismiss-flag` (204). `POST /api/admin/conversations` → 201/200, body `{conversation, created, firstMessage, firstMessageError}`. Enum trong JSON là SỐ. Sự kiện `presence {participantId, isOnline}`, `conversationUpdated {conversationId}` (cả cho group admins).
