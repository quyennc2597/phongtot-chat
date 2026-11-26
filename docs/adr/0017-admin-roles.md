# ADR-0017: Role nào được vào app Admin (`Auth:AdminRoles`)

- Trạng thái: Chấp nhận TẠM (chờ người dùng trả lời Q-04) · Ngày: 2026-11-19 · Người quyết: Tech Lead (#28, security S-03) · Ghi: solution-architect · Sửa đổi ADR-0003

## Bối cảnh
pfr-api suy PFW (Work) từ các role `Admin|Manager|Management|Salesman|Leader|Digman`. Nếu cấp quyền admin chat cho tất cả các role này (giám sát mọi hội thoại, ẩn tin, khoá, hạn chế tài khoản) thì quá rộng.

## Quyết định
- AppType Admin trong chat chỉ cấp cho role thuộc cấu hình `Auth:AdminRoles`, mặc định `["Admin","Manager"]`.
- Role PFW khác mà xin `app=PFW|admin` → 403 `app_not_allowed`. Khi suy theo role (không có claim/header), các role này rơi về Customer.
- Đổi danh sách là đổi cấu hình, không đổi code. Mọi thao tác admin vẫn ghi `AdminAuditLogs`.

## Hệ quả
+ Đúng nguyên tắc đặc quyền tối thiểu. − Nhân viên Salesman/Leader… chưa dùng được hộp thư admin cho tới khi người dùng xác nhận.
