# ADR-0019: Backend theo mô hình 3 lớp kiểu pfr-api + RepositoryImpl

- Trạng thái: **Chấp nhận** (20/11/2026) — người dùng chốt, thay thế ADR-0001 phần "Clean Architecture 4 lớp" (PROMPT mục 2A.1).
- Người quyết định: chủ dự án; Tech Lead thực hiện.

## Bối cảnh
- Team Phòng Tốt đang vận hành pfr-api theo 3 lớp: `Presentations/API` → `Business/Hdy.Service` → `Core` (Domain entities + `Hdy.Core.Repository`), mỗi nghiệp vụ một `I<Feature>Repository` + implementation, `I<Feature>Service` + `<Feature>Service`.
- Bản đầu của chat dùng Clean Architecture 4 project và gom toàn bộ SQL đọc vào một class `DapperReadDb` (645 dòng), phía ghi trong `ChatDbContext : IChatDbContext` — khó tìm SQL theo nghiệp vụ, lệch cách team quen.

## Quyết định
```
backend/src/
├─ PhongTot.Chat.Api          (Presentation)  Endpoints, ChatHub, Auth, Middleware, SignalRNotifier, Program.cs
│                                              → chỉ tham chiếu Service
├─ PhongTot.Chat.Service      (Business)      I<Feature>Service + <Feature>Service, ChatPolicy, Validators, DTO,
│                                              tích hợp ngoài (pfr-api client, FCM, Hangfire job), Result/Error/Actor
│                                              → tham chiếu Repository
└─ PhongTot.Chat.Repository   (Data)          Entities/Enums/ValueObjects (giữ hành vi), ChatDbContext, Configurations,
                                               Migrations, Seed, Repositories/<Feature>/I<Feature>Repository + <Feature>RepositoryImpl,
                                               IUnitOfWork, SqlConnectionFactory, LocalDiskStorage
```
- **Mọi SQL / truy vấn EF chỉ nằm trong `*RepositoryImpl`.** Service, Hub, Endpoint không thấy `DbContext`, `SqlConnection`, `IQueryable`.
- Mỗi nghiệp vụ một repository: `Participant`, `Conversation`, `Message`, `Attachment`, `Moderation` (block + report), `Device`, `Admin` (template, broadcast, audit log).
- **Ghi bằng EF Core, đọc nặng bằng Dapper** — cả hai trong cùng `*RepositoryImpl`. Transaction qua `IUnitOfWork` (scoped, cùng `ChatDbContext`); quy tắc retry-safe ADR-0013 giữ nguyên.
- Business theo kiểu pfr-api: `IConversationService`, `IMessageService`, `IFileService`, `IModerationService`, `IParticipantService`, `IDeviceService`, `INotificationService`, `IAdminService`, `ITemplateService`, `IBroadcastService`. Mỗi method công khai = một use case cũ, vẫn trả `Result<T>`, vẫn validate bằng FluentValidation, vẫn đi qua `ChatPolicy`.
- Interface cho thứ tầng trên cài đặt (`IRealtimeNotifier` — SignalR ở Api) khai báo ở Service.
- Đăng ký DI: `services.AddChatService(config, env)` (Service) gọi `services.AddChatRepository(config)` (Repository) → Api chỉ tham chiếu Service.

## Quy tắc kiểm tra (ArchitectureTests)
1. Repository không tham chiếu Service, Api.
2. Service không tham chiếu Api, `Microsoft.AspNetCore.SignalR`, và không dùng `Microsoft.EntityFrameworkCore`/`Dapper`/`Microsoft.Data.SqlClient`.
3. Api không dùng `ChatDbContext`, `Dapper`, `SqlConnection`.
4. Class trong `Repositories/**` triển khai interface phải tên `*RepositoryImpl`; class nghiệp vụ tên `*Service`.

## Hệ quả
- Hợp đồng REST/SignalR và schema DB **không đổi** → frontend, mobile, migration giữ nguyên.
- Lệch PROMPT 2A.1 (Clean Architecture, "mỗi use case một file", Domain không phụ thuộc) — chấp nhận theo quyết định của chủ dự án; entity vẫn giữ hành vi nghiệp vụ.
- Test phải cập nhật namespace và cách dựng đối tượng (QA).
