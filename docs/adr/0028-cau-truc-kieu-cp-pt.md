# ADR-0028: Cấu trúc dự án giống cp-pt (Core / Business / Presentations)

- Trạng thái: **Chấp nhận** (02/12/2026). Người dùng yêu cầu: "cần phải giống cấu trúc của cp-pt … cập nhật cấu trúc dự án như cp-pt".
  Thay phần bố cục của ADR-0019 (3 lớp kiểu pfr-api); cách viết code giữ nguyên.

## Bối cảnh
- cp-pt (và pfr-api) dùng bố cục `Core/Hdy.Core.{Common,Domain,Dto,Repository}` + `Business/Hdy.Service` + `Presentations/<Web>`,
  solution folder `1.Core` / `2.Business` / `3.Presentations`, thay đổi DB bằng script SQL viết tay (`dbchanglog/`, `docs/database/`).
- phongtot-chat trước đó: `backend/src/PhongTot.Chat.{Api,Service,Repository}` (Repository gộp entity + DbContext + DTO + repo),
  EF migrations, giao diện Vue ở `frontend/`.

## Quyết định (người dùng chọn)
1. **Chỉ đổi bố cục project**, giữ cách viết code: Minimal API, Dapper đọc / EF ghi, `Result<T>`, `ResponseDto` (D-036), repository riêng từng nghiệp vụ.
   Không chuyển sang MVC Controller, `Repository<T>` chung hay AutoMapper của cp-pt.
2. **Tên project / namespace giống hệt cp-pt** (`Hdy.*`):

   | Thư mục / project | Namespace | Nội dung |
   |---|---|---|
   | `Core/Hdy.Core.Common` | `Hdy.Common` | Enums, `DbTime`, `Auditing/AuditUser`, `AuditDefaults` — không phụ thuộc gì |
   | `Core/Hdy.Core.Domain` | `Hdy.Domain` | Entities (`AuditableEntity`), ValueObjects, Exceptions, `EntityMaps` (cấu hình EF), `Context/ChatDbContext`, `Seed` |
   | `Core/Hdy.Core.Dto` | `Hdy.Dto` | `Models` (DTO đọc, báo cáo) |
   | `Core/Hdy.Core.Repository` | `Hdy.Repository` | `Repositories/<Nghiệp vụ>`, `IUnitOfWork`, `Storage`, `SqlConnectionFactory` |
   | `Business/Hdy.Service` | `Hdy.Service` | nghiệp vụ (như cũ) |
   | `Presentations/Chat` | `Chat` | web: Endpoints, Hubs, Auth, Middleware; file chạy `Chat.dll` / `Chat.exe` |
   | `tests/Chat.UnitTests`, `tests/Chat.IntegrationTests` | `Chat.*Tests` | |

   Solution: `Chat.sln` ở gốc repo (thay `PhongTot.Chat.sln`, `backend/PhongTot.Chat.sln`).
   Chiều phụ thuộc: `Chat → Hdy.Service → Hdy.Repository → Hdy.Dto → Hdy.Domain → Hdy.Common` (kiểm bằng `ArchitectureTests`).
3. **Thay đổi DB chỉ bằng script SQL viết tay** (`dbchanglog/NNN_<Bảng>_<Việc>.sql`), bỏ EF migrations. `000_baseline.sql` tạo toàn bộ schema
   (sinh từ model 02/12/2026 + MS_Description), `001_Drop_EFMigrationsHistory.sql` dọn DB cũ. Dev / integration test: DB trống → `EnsureCreated`.
   Quy trình: `docs/database/README.md`.
4. **Mã nguồn Vue chuyển vào `Presentations/Chat/wwwroot/apps`** (npm workspace, như `wwwroot/apps` của cp-pt). Không phải tệp tĩnh:
   loại khỏi build / publish (`DefaultItemExcludes`, `Content Remove`), không phục vụ qua HTTP (`/apps/*` → 404); bản publish chỉ chứa
   giao diện đã build ở `wwwroot/` (chat-web) và `wwwroot/admin/`.

## Hệ quả
- Đổi tên file chạy: `PhongTot.Chat.Api.dll` → `Chat.dll` (`deploy/iis/web.config` đã sửa). Server IIS lần deploy tới: chép bản mới, xoá `PhongTot.Chat.Api.*` cũ.
- Mở bằng Visual Studio: `Chat.sln`; project chạy `Chat` (3.Presentations). Lệnh build / test: CLAUDE.md.
- Lệnh frontend chạy trong `Presentations/Chat/wwwroot/apps`. `node_modules` nằm trong `wwwroot/apps` (đã loại khỏi MSBuild nên VS không quét).
- Tài liệu cũ (handoff, review, ADR trước) giữ đường dẫn lịch sử `backend/`, `frontend/`.

## Kiểm chứng (02/12/2026)
`dotnet build Chat.sln -warnaserror` sạch; `dotnet format` đạt; unit test 299/299 (gồm luật kiến trúc mới); frontend lint / typecheck / stylelint,
97 + 109 test; `scripts\publish.cmd` đạt (bản publish có `Chat.dll`, giao diện, không lọt `wwwroot/apps` / `node_modules`, 32,7 MB);
`000_baseline.sql` chạy trên DB trống: 11 bảng, 43 index, 26 mô tả; E2E: mẫu tin 10/10, responsive 32/32, realtime 25/0 lỗi.
Integration test (Docker) chưa chạy — máy không có Docker. E2E đăng nhập 4/13 do màn đăng nhập web đã đổi theo ADR-0027 (đang làm dở), không do đổi cấu trúc.
