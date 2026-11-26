# Handoff — qa-test-engineer — 19/11/2026

## Đã làm
- **UnitTests** (250 test): `ArchitectureTests.cs` (NetArchTest + reflection: Domain không phụ thuộc gì; Application không tham chiếu Infrastructure/Api/EF Core/SignalR/AspNetCore; Infrastructure không tham chiếu Api; class có `HandleAsync` phải tên `*Handler`; handler use case trả `Result<T>`; Endpoint không dùng DbContext/IReadDb; Hub không dùng EF/Infrastructure/IChatDbContext; Api chỉ tham chiếu Infrastructure ở Program; entity không có setter public), Domain, ChatPolicy (ma trận 16 ô…), AutoModerator, FileSignature, ConversationCursor, PhongTotApps + ChatIdentityReader, HmacFileUrlSigner, hồi quy #17 (`SendMessageRetryTests`).
- **IntegrationTests** (41 test): fixture SQL `CHAT_TEST_SQL` → `.\SQLEXPRESS` → Testcontainers; đủ 8 test bắt buộc mục 15 + unread (#17), admin giám sát không gửi được vào Customer↔Broker (REST + Hub), 2 admin dùng lại cùng hội thoại (#13), realtime `message`.
- `docs/TEST_PLAN.md`, `docs/bugs/BUG-001…006.md`.

## File thay đổi
- `backend/tests/PhongTot.Chat.UnitTests/**` (ArchitectureTests.cs, TestSupport/, Domain/, Application/, Api/, Infrastructure/), csproj: `GenerateDocumentationFile=true` (cần cho IDE0005 khi build).
- `backend/tests/PhongTot.Chat.IntegrationTests/**` (Infrastructure/{TestDatabase,TestTokens,ChatApiFactory,ChatUser}.cs, MessagingTests, ConversationPolicyTests, HubTests, FileTests), csproj như trên.
- `docs/TEST_PLAN.md`, `docs/bugs/BUG-001.md … BUG-006.md`.

## Lệnh đã chạy & kết quả
- `dotnet build` 2 project test: 0 lỗi, 0 cảnh báo. `dotnet format --verify-no-changes --include backend/tests`: sạch.
- `dotnet test backend/PhongTot.Chat.sln` (integration chạy trên **SQL Server Express cục bộ**, DB tạm đã tự xoá):
  - UnitTests: **246 pass / 4 fail** (250)
  - IntegrationTests: **37 pass / 4 fail** (41)
  - Tổng **283/291 pass, 8 fail — cả 8 do lỗi sản phẩm**, giữ nguyên test đỏ.
- Nhánh Testcontainers chưa chạy được ở máy này (không Docker) — CI sẽ dùng.

## Kết quả theo story
US-057 ✅ · US-058 ✅ · US-059 ✅ chức năng / ❌ 201 (BUG-004) · US-060 ✅ · US-061 ✅ · US-062 ❌ (BUG-006) · US-063 ✅ chặn / ❌ 415-413 (BUG-005) · US-064 ✅ chặn / ❌ 403 (BUG-005) · US-065 ❌ 2 luật (BUG-002, BUG-003) · US-038 ❌ 1 từ khoá (BUG-001).

## Cần ai làm gì
- **backend-dotnet**: sửa BUG-001…006 (đều thuộc backend-dotnet). BUG-006 ảnh hưởng hợp đồng client (frontend-angular, mobile-integration).
- **Tech Lead**: quyết BUG-004/005 là sửa code hay sửa story (200 vs 201; 404 vs 403 cho download-url).
- **devops**: CI cần Docker cho Testcontainers, hoặc đặt `CHAT_TEST_SQL` trỏ tới SQL Server service container.

## Việc còn lại
- Integration cho các endpoint admin còn lại, tus, push, presence/typing, cleanup; e2e Playwright và visual (chờ node/frontend).

---

## Vòng 3 lớp (20/11/2026, ADR-0019)

### Đã làm
- Cập nhật unit + integration test theo `PhongTot.Chat.Api → Service → Repository` (giữ ý nghĩa từng test):
  - `SendMessageRetryTests` (#17) dựng `MessageService` với repository + `IUnitOfWork` giả lập execution strategy (thêm `Fake<T>` DispatchProxy trong `TestSupport/Stub.cs`, không thêm thư viện mock).
  - Integration: `IChatDbContext` → `IParticipantRepository` / `IMessageRepository` + `IUnitOfWork`; migrate qua `MigrateAndSeedChatDatabaseAsync`.
- Viết lại `ArchitectureTests.cs` theo ADR-0019 (12 luật, liệt kê trong `docs/TEST_PLAN.md` mục 2b).
- Theo quyết định: IT3 201 tạo mới / 200 dùng lại (#23); IT7 415/413 + IT8 download-url người ngoài → 404 (#24); IT6 kiểm `forceLogout{reason:token_expired}` hoặc kết nối bị đóng + tin không lưu (#34).
- Test mới: `RegressionTests` (admin counts 200 + đếm đúng; migration `AddConversationsAdminSharedIndex` đã áp + index tồn tại + không migration chờ + model khớp snapshot), #27 Banned/Restricted (unit + IT), #28 AdminRoles.
- `Directory.Packages.props`: `Testcontainers.MsSql` 3.10.0 → **4.17.0** (3.10 kéo SSH.NET 2023.0.0 có lỗ hổng High GHSA-q939-rpr3-3284, GHSA-mggc-4xg6-vcxf; lý do ghi comment ngay trong file). `TestDatabase` dùng `new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")` (ctor không tham số bị Obsolete ở 4.x; ảnh trùng service container CI).
- Đánh dấu BUG-001…006 đã sửa/đóng (đã xác minh bằng test).

### Lệnh đã chạy & kết quả
- `dotnet build backend/PhongTot.Chat.sln -warnaserror` → 0 Warning, 0 Error.
- `dotnet format <test csproj> --verify-no-changes` → exit 0 cả 2 project test.
- `dotnet list …IntegrationTests package --vulnerable --include-transitive` → không còn gói có lỗ hổng.
- `dotnet test backend/PhongTot.Chat.sln` (SQL Express cục bộ, DB tạm tự xoá) → **Unit 255/255, Integration 45/45 — 300/300 pass**.

### Ghi chú
- 2 ngoại lệ có lý do trong ArchitectureTests: `ChatServiceCollectionExtensions` (composition root) được dùng `Repository.Context`; assembly Api có reference metadata tới `Microsoft.Data.SqlClient` do `AddSqlServer` (health check) — kiểm ở mức type thì sạch.
- Nhánh Testcontainers chưa chạy ở máy này (không Docker) — CI chạy.
- Không có bug mới.
