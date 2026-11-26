# ADR-0004: `IChatDbContext` không lộ `DbSet`/`IQueryable`

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead · Ghi: solution-architect

## Bối cảnh
Mẫu Clean Architecture phổ biến cho `IApplicationDbContext` lộ `DbSet<T>`. Nhưng `DbSet<T>` thuộc `Microsoft.EntityFrameworkCore` → Application phải tham chiếu EF Core, vi phạm PROMPT 2A.1 và test kiến trúc. Lộ `IQueryable<T>` thì Application lại cần `ToListAsync`/`Include` (cũng là EF Core) hoặc thực thi đồng bộ.

## Quyết định
`IChatDbContext` (Application/Abstractions) chỉ gồm:
- Các method tải aggregate có **tên nghiệp vụ** (`GetConversationAsync` kèm Members, `FindMessageByClientIdAsync`, `IsBlockedEitherWayAsync`…).
- `Add<T>`, `Remove<T>`, `SaveChangesAsync`, `ExecuteInTransactionAsync` (bọc execution strategy + transaction), `ClearTracking`.
- Vi phạm unique index được Infrastructure dịch thành `UniqueConstraintViolationException` (định nghĩa ở Application) — SqlException 2601/2627.
Truy vấn đọc/danh sách đi qua `IReadDb` (Dapper).

## Hệ quả
+ Application sạch EF Core; unit test dùng fake/in-memory đơn giản; truy vấn ghi được DBA tối ưu tập trung.
− Mỗi nhu cầu tải mới phải thêm method vào interface (đổi hợp đồng → báo Tech Lead/Architect, DBA hiện thực).
