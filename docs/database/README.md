# Thay đổi database — script SQL viết tay (D-039, ADR-0028)

Dự án **không dùng EF migrations** (giống cp-pt). EF Core chỉ dùng để đọc / ghi dữ liệu; schema do script SQL quản lý.

## Thư mục `dbchanglog/`

| File | Dùng khi |
|---|---|
| `000_baseline.sql` | DB **mới tinh**: tạo toàn bộ bảng, index, ràng buộc, diễn giải cột (MS_Description). Tạo DB trước với collation `Vietnamese_100_CI_AS_SC_UTF8`. |
| `001_Drop_EFMigrationsHistory.sql` | DB **đã tạo bằng EF migrations trước 02/12/2026** (máy dev, test): bỏ bảng lịch sử migration không dùng nữa. |
| `002_Seed_MessageTemplates.sql` | **Dữ liệu mặc định** (câu hỏi gợi ý cho khách + lời chào mặc định). Production bắt buộc chạy — app chỉ tự nạp khi Development. Chạy lại không trùng. |
| `003_…`, `004_…` | Mỗi thay đổi schema / dữ liệu sau này là một file mới, số kế tiếp. |
| `create_PhongTotChat_full.sql` | **File gộp cho máy / server mới**: tạo database (collation UTF-8) + `000` + `002` trong một lần chạy (SSMS / DataGrip / sqlcmd). DB đã có bảng → tự dừng, không đụng dữ liệu. Thêm script mới thì gộp lại file này. |

Bảng Hangfire (schema `hangfire`) do Hangfire tự tạo khi app khởi động.

## Thêm một thay đổi schema

1. Viết `dbchanglog/NNN_<Bảng>_<Việc>.sql` (vd `002_Messages_Add_PinnedDate.sql`):
   - **Chạy lại được** nhiều lần: bọc bằng `IF COL_LENGTH(...) IS NULL`, `IF NOT EXISTS (SELECT 1 FROM sys.indexes …)`, …
   - Cột mới NOT NULL trên bảng có dữ liệu: thêm kèm `DEFAULT` (constraint đặt tên `DF_<Bảng>_<Cột>`).
   - Cột mã (`StatusId`, `TypeId`, …): thêm `sp_addextendedproperty 'MS_Description'` diễn giải từng giá trị (D-037).
   - Quy ước cột chung mọi bảng: `CreatedBy`, `CreatedDate`, `UpdatedBy`, `UpdatedDate`, `IsDeleted` (D-035) — bảng mới phải có đủ.
2. Sửa entity / `Core/Hdy.Core.Domain/EntityMaps` cho khớp.
3. Đối chiếu model với script: `dotnet tool restore` rồi
   `dotnet ef dbcontext script --project Core/Hdy.Core.Domain --startup-project Presentations/Chat -o artifacts/model.sql`
   (so phần bảng vừa đổi; script này tạo từ đầu, KHÔNG dùng để chạy lên DB có dữ liệu).
4. Chạy thử trên DB dev, rồi ghi vào handoff / release note.
5. **Không sửa file đã chạy ở môi trường thật** — sai thì viết file mới sửa lại.

## Chạy

```bash
sqlcmd -S <server> -d PhongTotChat -i dbchanglog/<NNN>_<tên>.sql -b
```

Production: chạy các file **chưa chạy** theo thứ tự số, sau khi sao lưu (docs/OPERATIONS.md mục 2). App ở Production không tự tạo / sửa schema.
Dev / integration test: DB trống → app tự tạo schema từ entity (`EnsureCreated`) + seed (Development); DB đã có bảng thì giữ nguyên.
