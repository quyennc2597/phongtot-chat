# ADR-0013: Transaction an toàn khi execution strategy chạy lại (retry)

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead (#17) · Ghi: solution-architect · Bổ sung ADR-0004

## Bối cảnh
`IChatDbContext.ExecuteInTransactionAsync` chạy trong `SqlServerRetryingExecutionStrategy`. Gặp lỗi tạm thời, strategy chạy lại lambda. Nếu aggregate đã được tải hoặc sửa **ngoài** lambda, lần chạy lại sẽ áp thay đổi lên entity đang theo dõi thêm một lần, ví dụ `UnreadCount += 1` hai lần hoặc LastMessage sai.

## Quyết định
Mọi thay đổi aggregate phải nằm TRONG lambda của `ExecuteInTransactionAsync`. Lambda phải:
1. Bắt đầu bằng `ClearTracking()`.
2. Tải lại aggregate từ DB.
3. Kiểm tra lại policy và điều kiện (ChatPolicy, chặn, trạng thái, trùng ClientMsgId).
4. Sửa, gọi `SaveChangesAsync`, trả kết quả.

Không phát realtime hay enqueue job trong lambda. Chỉ làm sau khi lambda trả về (lưu trước, phát sau).
QA viết test hồi quy: giả lập lỗi tạm thời ở lần commit đầu, kết quả phải là UnreadCount chỉ tăng 1 và chỉ có 1 tin.

## Hệ quả
+ Lambda idempotent, đúng khi retry. − Tải aggregate 2 lần (ngoài lambda để kiểm tra sớm, trong lambda để ghi) — chấp nhận.
