# Handoff 20/11/2026 — Backend 3 lớp kiểu pfr-api: tầng Business + nối lại Api

Người làm: backend-dotnet. Cơ sở: ADR-0019. Tầng Data (`PhongTot.Chat.Repository`) do Tech Lead làm trước; phần này chuyển handler sang `I<X>Service`, bỏ `IChatDbContext` và `IReadDb`, rồi nối lại Api.
Hợp đồng REST/SignalR (route, body, mã HTTP, tên sự kiện, JSON) **giữ nguyên**. Nghiệp vụ giữ nguyên, không thêm/bớt tính năng.

## 1. Cấu trúc mới — `backend/src/PhongTot.Chat.Service`

Mỗi nghiệp vụ có `I<X>Service` + `<X>Service` (`public sealed partial class`). Constructor (primary constructor) nằm trong `<X>Service.cs`. Mỗi file use case cũ vẫn giữ record Command/Query, Validator và phần `partial` chứa method.
Tham số: `(Actor actor, TCommand cmd, CancellationToken ct)` → `Result<T>`. Riêng job và các method không có actor giữ nguyên chữ ký cũ.

| Interface (thư mục) | Method |
|---|---|
| `IParticipantService` (Participants/) | `EnsureParticipantAsync(cmd, ct)`, `SearchAsync(actor, query, ct)` |
| `IConversationService` (Conversations/) | `StartAsync`, `GetMyAsync`, `GetAsync`, `GetMyConversationIdsAsync(actor, ct)` *(mới, thay `IReadDb.GetConversationIdsAsync` mà ChatHub gọi khi kết nối)* |
| `IMessageService` (Messages/) | `SendAsync`, `MarkReadAsync`, `GetMessagesAsync`, `SyncAsync`, `GetUnreadCountAsync`, `NotifyTypingAsync` |
| `IFileService` (Files/) | `UploadAsync`, `AuthorizeUploadAsync`, `GetDownloadUrlAsync`, `SignFileUrlsAsync`, `ServeFileAsync(query, ct)`, `CleanupOrphanFilesAsync(cmd, ct)` → `int` |
| `IModerationService` (Moderation/) | `ReportAsync`, `BlockAsync`, `UnblockAsync` |
| `IDeviceService` (Devices/) | `RegisterAsync`, `UnregisterAsync` |
| `INotificationService` (Notifications/) | `SendMessagePushAsync(cmd, ct)` → `int` |
| `IAdminService` (Admin/) | `StartConversationAsync`, `HideMessageAsync`, `LockConversationAsync`, `ResolveConversationAsync`, `AssignConversationAsync`, `RestrictParticipantAsync`, `ResolveReportAsync`, `DismissMessageFlagAsync`, `MonitorConversationsAsync`, `WatchConversationAsync`, `GetCountsAsync` |
| `ITemplateService` (Admin/Templates/) | `GetAsync`, `SaveAsync` |
| `IBroadcastService` (Admin/) | `CreateAsync`, `RunAsync(cmd, ct)` → `int` |

Các helper vẫn là class đăng ký DI, không nằm trong interface: `ParticipantResolver`, `ConversationOpener`, `PayloadNormalizer`, `AutoModerator`, `PushDispatcher`, `AdminAuditWriter`, `MonitorReadAuditor`, `MonitorReadThrottle`.
Hai helper `ParticipantResolver` và `ConversationOpener` để `public`, vì service `public` nhận chúng qua constructor (C# không cho kiểu `internal` xuất hiện trong constructor `public`, lỗi CS0051).

- **Dữ liệu**: chỉ dùng `I*Repository` + `IUnitOfWork` (`SaveChangesAsync` / `ExecuteInTransactionAsync` / `ClearTracking`). `Abstractions/IChatDbContext.cs`, `Abstractions/IReadDb.cs` và bản trùng `UniqueConstraintViolationException` đã **xoá**. `Abstractions/Ports.cs` (IClock, IRealtimeNotifier…) giữ nguyên.
- **Giữ các quyết định cũ**:
  - `SendAsync`: lambda transaction gọi `ClearTracking()`, tải lại conversation và participant, kiểm tra lại `ChatPolicy.CheckSend`. `CanRead`/`CanSend` chạy trước khi tra trùng `ClientMsgId`.
  - `PairKey` chung đội admin.
  - `Banned` và `monitor_read` audit.
  - `CreateBroadcastAsync`: broadcast và audit nằm cùng một transaction.
- **DI**: `ChatServiceCollectionExtensions.AddChatService(IServiceCollection, IConfiguration, IHostEnvironment)` gộp 2 file DI cũ.
  - Gọi `AddChatRepository(config)`, đăng ký 10 `I*Service`, helper, validators (`AddValidatorsFromAssembly`), options và integrations.
  - Đã bỏ cách quét class có hậu tố `Handler`.
  - Thêm `IServiceProvider.MigrateAndSeedChatDatabaseAsync(...)` để Program.cs không phải chạm `Repository.Context`.
  - Giữ `UseChatRecurringJobs()`.
- **Integrations**:
  - `ChatJobs` inject `INotificationService`, `IBroadcastService`, `IFileService`.
  - `FakeUserDirectory` dùng `IParticipantRepository`.

## 2. Ánh xạ handler cũ → method mới (cho QA sửa test)

| Handler cũ (`HandleAsync`) | Mới |
|---|---|
| `EnsureParticipantHandler` | `IParticipantService.EnsureParticipantAsync` |
| `SearchParticipantsHandler` (+ `MinRemoteKeywordLength`) | `IParticipantService.SearchAsync` (`ParticipantService.MinRemoteKeywordLength`) |
| `StartConversationHandler` / `GetMyConversationsHandler` / `GetConversationHandler` | `IConversationService.StartAsync` / `GetMyAsync` / `GetAsync` |
| `SendMessageHandler` / `MarkReadHandler` / `NotifyTypingHandler` | `IMessageService.SendAsync` / `MarkReadAsync` / `NotifyTypingAsync` |
| `GetMessagesHandler` (+ `MaxLimit`) | `IMessageService.GetMessagesAsync` (`MessageService.MaxLimit`) |
| `SyncMessagesHandler` (+ `MaxMessages`) | `IMessageService.SyncAsync` (`MessageService.MaxSyncMessages`) |
| `GetUnreadCountHandler` | `IMessageService.GetUnreadCountAsync` |
| `UploadFileHandler` / `AuthorizeUploadHandler` / `GetDownloadUrlHandler` / `ServeFileHandler` / `CleanupOrphanFilesHandler` | `IFileService.UploadAsync` / `AuthorizeUploadAsync` / `GetDownloadUrlAsync` / `ServeFileAsync` / `CleanupOrphanFilesAsync` |
| `SignFileUrlsHandler` (+ `MaxKeys`, `MaxConversations`) | `IFileService.SignFileUrlsAsync` (`FileService.MaxSignKeys`, `FileService.MaxSignConversations`) |
| `ReportMessageHandler` / `BlockUserHandler` / `UnblockUserHandler` | `IModerationService.ReportAsync` / `BlockAsync` / `UnblockAsync` |
| `RegisterDeviceHandler` / `UnregisterDeviceHandler` | `IDeviceService.RegisterAsync` / `UnregisterAsync` |
| `SendMessagePushHandler` | `INotificationService.SendMessagePushAsync` |
| `AdminStartConversationHandler` | `IAdminService.StartConversationAsync` |
| `HideMessageHandler` / `LockConversationHandler` / `ResolveConversationHandler` / `AssignConversationHandler` | `IAdminService.HideMessageAsync` / `LockConversationAsync` / `ResolveConversationAsync` / `AssignConversationAsync` |
| `RestrictParticipantHandler` / `ResolveReportHandler` | `IAdminService.RestrictParticipantAsync` / `ResolveReportAsync` |
| `DismissMessageFlagHandler` (+ `ScanLimit`) | `IAdminService.DismissMessageFlagAsync` (`AdminService.DismissFlagScanLimit`) |
| `MonitorConversationsHandler` / `WatchConversationHandler` / `GetAdminCountsHandler` | `IAdminService.MonitorConversationsAsync` / `WatchConversationAsync` / `GetCountsAsync` |
| `GetTemplatesHandler` / `SaveTemplateHandler` | `ITemplateService.GetAsync` / `SaveAsync` |
| `CreateBroadcastHandler` / `RunBroadcastHandler` | `IBroadcastService.CreateAsync` / `RunAsync` |

Dựng service trong unit test: truyền các mock `I*Repository` + `IUnitOfWork` vào constructor `<X>Service` (thứ tự tham số xem `<X>Service.cs`).

Chữ ký đã đổi:
- `AttachmentAccess.IsVisibleAsync(IMessageRepository, Attachment, Actor, ct)`
- `AttachmentAccess.IsKeyVisibleAsync(IAttachmentRepository, IMessageRepository, key, Actor, ct)`
- `AdminAuditWriter(IAdminRepository, IClock)`
- `MonitorReadAuditor(IUnitOfWork, AdminAuditWriter, MonitorReadThrottle, IClock)`
- `PushDispatcher(IDeviceRepository, IUnitOfWork, IPushSender)`
- `ParticipantResolver(IParticipantRepository, IUnitOfWork, IUserDirectory, IClock)`
- `ConversationOpener(IConversationRepository, IUnitOfWork, IRoomCatalog, IRealtimeNotifier, IClock)`
- `PayloadNormalizer(IAttachmentRepository, …)`

## 3. Api

- Endpoints, `ChatHub` (method params và constructor), tus callbacks, `ActorResolver` → inject `I<X>Service`.
- `Program.cs` gọi `AddChatService(configuration, builder.Environment)`.
- Api không còn `ChatDbContext`, Dapper, SqlConnection, SqlClient hay `I*Repository`:
  - `catch SqlException` (Program, `ChatExceptionHandler`) đổi thành `System.Data.Common.DbException`. Hành vi tương đương vì chỉ có SqlClient.
  - DTO đọc lấy từ `PhongTot.Chat.Repository.Models`.
- `ChatExceptionHandler` vẫn mang hậu tố "Handler" vì là `IExceptionHandler` của ASP.NET, không phải handler use case.

## 4. Sửa ở tầng Data (cần thiết — Tech Lead / dba review)

1. **Lỗi SQL** trong `ConversationRepositoryImpl.GetAdminCountsAsync`: ghép raw string tạo ra `ANDNOT EXISTS`, khiến `GET /api/admin/counts` trả 503. Đã thêm một dòng trống trước `NoAdminMember`.
2. **Migration mới `20261120085302_AddConversationsAdminSharedIndex`**: model đã khai báo `IX_Conversations_AdminShared` (H-03) nhưng migration chưa có. Lỗi này có từ trước refactor, bản sao lưu cũng thiếu. Không có migration thì `has-pending-model-changes` báo thay đổi.
3. `dotnet format` chuẩn hoá EOL (CRLF → LF) một số file trong Repository (vd. `DesignTimeChatDbContextFactory.cs`, `Context/Seed/DevSeeder.cs`).
4. Sửa comment `DapperReadDb` / "tầng Application" trong `ReadRows.cs`, `Entities/Message.cs`.

## 5. Tài liệu / hạ tầng đã cập nhật

- `AGENTS.md`: mục 1 Kiến trúc và mục 3 (đường dẫn dba + lệnh migration).
- `backend/src/PhongTot.Chat.Api/Dockerfile`: COPY csproj Repository/Service.
- `.github/workflows/ci.yml`: `--project backend/src/PhongTot.Chat.Repository`.
- `docs/OPERATIONS.md`, `docs/DATA_MODEL.md`, `scripts/dev.ps1`, `scripts/dev.sh`: lệnh `dotnet ef --project …Repository`.
- `CLAUDE.md` không nhắc tên project cũ nên không sửa.

## 6. Lệnh đã chạy (kết quả thật)

Chạy trong `D:/app/phongtot-chat/backend`:
- `dotnet build src/PhongTot.Chat.Api -warnaserror` (cả `--no-incremental`) → **0 Warning, 0 Error**.
- `dotnet format src/PhongTot.Chat.{Api,Service,Repository}/*.csproj --verify-no-changes` → exit 0 cả 3.
- `dotnet tool restore` + `dotnet ef migrations has-pending-model-changes --project src/PhongTot.Chat.Repository --startup-project src/PhongTot.Chat.Api` → "No changes have been made to the model since the last migration." (trước khi thêm migration ở mục 4.2: "Changes have been made…").
- Smoke test: Development, `ConnectionStrings__ChatDb=Server=.\SQLEXPRESS;Database=PhongTotChat_Smoke;…`, Hangfire bật, migrate + seed khi khởi động.
  - Customer:
    - `/health/live` 200, `/health/ready` 200, `/dev/token` OK.
    - `GET /api/conversations` 200, có dữ liệu seed.
    - `GET /api/conversations/{id}` 200, `…/messages` 200.
    - `POST …/messages` 200 với `duplicate:false`, gửi lại cùng ClientMsgId → `duplicate:true`.
    - `POST …/read` 204, `/api/sync` 200, `/api/unread-count` 200, hội thoại người khác 404.
  - Admin:
    - `/api/admin/counts` 200 (sau khi sửa SQL), `/api/admin/monitor/conversations` 200, `/api/admin/templates` 200, `/api/participants/search` 200.
    - `POST /api/admin/conversations` 201, lần 2 trả 200.
    - lock/unlock 200, watch 204.
  - Log không có ERR. DB `PhongTotChat_Smoke` đã xoá.

## 7. Việc còn lại

- **QA**: cập nhật `backend/tests/**` theo bảng mục 2 (test hiện chưa biên dịch), gồm ArchitectureTests theo 4 quy tắc của ADR-0019.
- **Architect**: `docs/ARCHITECTURE.md` (sơ đồ mermaid còn Domain/Application/Infrastructure), các ADR/handoff cũ chỉ là lịch sử.
- Chưa smoke test SignalR Hub (kết nối, SendMessage qua Hub), upload tus và multipart, push FCM thật. Cần chạy integration test sau khi QA sửa xong.
- dba review migration `AddConversationsAdminSharedIndex` và bản sửa SQL ở mục 4.
