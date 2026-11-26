# Handoff — dba-sqlserver — 19/11/2026

## Đã làm
- `ChatDbContext` cài đủ `IChatDbContext`: schema `chat`, collation `Vietnamese_100_CI_AS_SC_UTF8`; Conversation tải kèm
  Members (backing field `_members`); `SaveChangesAsync` (override chung, kể cả seeder) đổi SqlException 2601/2627 →
  `UniqueConstraintViolationException`; `ExecuteInTransactionAsync` = execution strategy + transaction (không lồng nếu đã
  có transaction); `ClearTracking`.
- Fluent API cho 11 bảng theo PROMPT mục 6: NVARCHAR, DATETIME2(3) UTC (converter gắn Kind=Utc), enum TINYINT, JSON
  NVARCHAR(MAX)+CHECK ISJSON, mọi index yêu cầu (+ vài index phục vụ truy vấn — lý do trong `docs/DATA_MODEL.md`).
  `Conversations.Id` app sinh + `DEFAULT NEWSEQUENTIALID()`. Thêm `Attachments.OriginalFileName NVARCHAR(200)` và
  **`ChatParticipants.UserName NVARCHAR(100) NULL`** (quyết định Tech Lead vòng 1, mục 5).
- Migration `20261119153256_InitialCreate` (sinh bằng dotnet-ef 8.0.11) + SQL tay: đổi collation có bảo vệ, Full-Text
  Index `Messages.Content` (chỉ khi `IsFullTextInstalled = 1`, `suppressTransaction`). `DesignTimeChatDbContextFactory`.
- `DapperReadDb` + `SqlConnectionFactory` cài đủ `IReadDb`: tham số hoá, keyset, 1 truy vấn/trang, góc nhìn người xem
  ("Phòng Tốt Hỗ trợ" id 0, admin inbox, giám sát Pair/SecondParty, LastMessageIsMine, SenderStaffName).
- `AddChatPersistence(IServiceCollection, IConfiguration)` (connection string `ChatDb`, EnableRetryOnFailure).
- `DevSeeder` (+ extension `IServiceProvider.InitializeChatDatabaseAsync(seedDevData, ct)` = migrate + seed): đúng tên
  mục 14, nội dung 6 mockup, tin bị gắn cờ, 3 mẫu tin. Bảng UserId ↔ người trong `docs/DATA_MODEL.md`.
- Docs: `docs/DATA_MODEL.md`, `docs/sql/backup.sql`, `docs/sql/read-queries.sql` (truy vấn + nhận xét plan).

## File thay đổi
- `backend/src/PhongTot.Chat.Infrastructure/Persistence/` — `ChatDbContext.cs`, `DesignTimeChatDbContextFactory.cs`,
  `PersistenceServiceCollectionExtensions.cs`, `Configurations/*.cs` (7 file), `Migrations/*` (3 file), `Seed/DevSeeder.cs`
- `backend/src/PhongTot.Chat.Infrastructure/ReadDb/` — `DapperReadDb.cs`, `ReadRows.cs`, `SqlConnectionFactory.cs`
- `backend/.config/dotnet-tools.json` (dotnet-ef 8.0.11, local tool)
- `docs/DATA_MODEL.md`, `docs/sql/backup.sql`, `docs/sql/read-queries.sql`

## Lệnh đã chạy & kết quả
- `dotnet build src/PhongTot.Chat.Infrastructure` → **Build succeeded, 0 warning/0 error** (lần cuối, cả project).
- `dotnet tool run dotnet-ef migrations add InitialCreate ...` (DOTNET_ROLL_FORWARD=Major, startup project tạm trong
  scratchpad tham chiếu Infrastructure + EF Design) → OK; `migrations has-pending-model-changes` → không thay đổi.
- `dotnet-ef database update` lên **SQL Server Express 2022 cục bộ** (`.\SQLEXPRESS`, DB tạm `PhongTotChat_DbaVerify`)
  → migrate OK, collation DB = `Vietnamese_100_CI_AS_SC_UTF8`; Express không có FTS → index Full-Text được bỏ qua đúng thiết kế.
- Chạy seeder (lần 2 trả false — idempotent) + gọi mọi method `IReadDb` và vài method `IChatDbContext` → kết quả khớp mockup
  (Hoàng Anh: Tuấn 2 chưa đọc, Hỗ trợ 1; admin: 7 hội thoại, Ngọc Mai Support chưa gán 2 chưa đọc; giám sát 7,
  bị gắn cờ 3, cặp "2-3" = Tuấn↔Chị Lan; CreatedAt Kind=Utc). DB tạm đã drop.

## Việc còn lại
- FTS chưa kiểm thử thực (máy không có Full-Text Search). Chưa có truy vấn đọc dùng `CONTAINS` (IReadDb chưa có method tìm tin).
- `ExecuteInTransactionAsync` khi strategy retry sẽ chạy lại action trên aggregate đã bị đổi trong bộ nhớ (vd. UnreadCount
  tăng 2 lần) — hiếm (lỗi tạm thời giữa transaction); nếu cần chặt, handler nên tải lại aggregate trong action.
- Từ khoá giám sát dùng `LIKE '%x%'` (không seek) — ổn ở quy mô hiện tại.
- Sai khác có chủ ý so với mockup: ghi trong `docs/DATA_MODEL.md` mục Dữ liệu mẫu.

## Cần ai làm gì
- **backend-dotnet**: `DependencyInjection.cs` đã gọi `AddChatPersistence` ✔. Api (Development) gọi
  `await app.Services.InitializeChatDatabaseAsync(seedDevData: app.Environment.IsDevelopment(), ct)`
  (namespace `PhongTot.Chat.Infrastructure.Persistence.Seed`). Để chạy `dotnet ef` với startup = Api, Api cần
  `PackageReference Microsoft.EntityFrameworkCore.Design` (đã có version trong Directory.Packages.props, PrivateAssets=all).
  Nếu `ParticipantDto` thêm `UserName`, SQL `SearchParticipantsAsync` đã SELECT sẵn `p.UserName` (`ParticipantRow.UserName`) — chỉ cần gán vào DTO, báo tôi hoặc tự thêm 1 dòng.
- **devops**: chuỗi kết nối `ConnectionStrings__ChatDb`; DB production nên tạo sẵn với `COLLATE Vietnamese_100_CI_AS_SC_UTF8`
  và cài Full-Text Search; lịch backup theo `docs/sql/backup.sql`.
- **qa-test-engineer**: integration test (Testcontainers MsSql) có thể dùng `DevSeeder.SeedAsync(db, utcNow, ct)` làm fixture.

## Bổ sung (sau cổng tích hợp)
- Sửa IDE1006 ở `Persistence/Seed/DevSeeder.cs`: field `private static readonly` đổi tên `VietnamOffset` → `_vietnamOffset`, `PayloadJson` → `_payloadJson` (quy ước `.editorconfig`: private field `_camelCase`).
- `dotnet format PhongTot.Chat.sln --verify-no-changes --include src/PhongTot.Chat.Infrastructure/Persistence/ src/PhongTot.Chat.Infrastructure/ReadDb/` → exit 0 (sạch).
- `dotnet build src/PhongTot.Chat.Infrastructure` → Build succeeded, 0 warning/0 error.
