# ADR-0007: `Conversation.Id` sinh bằng `SequentialGuid` phía ứng dụng

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead · Ghi: solution-architect

## Bối cảnh
PROMPT: `Conversations.Id UNIQUEIDENTIFIER DEFAULT NEWSEQUENTIALID()`. Nhưng ứng dụng cần biết Id **trước khi INSERT**: để dựng `StorageKey` (`…/{conversationId:N}/…`), để phát realtime/trả DTO trong cùng transaction, và để entity Domain hợp lệ ngay khi tạo. `Guid.NewGuid()` ngẫu nhiên làm phân mảnh clustered index.

## Quyết định
- `Domain/ValueObjects/SequentialGuid.Create(utcNow)`: 10 byte ngẫu nhiên + 6 byte thời gian (ms, big-endian) ở byte 10–15 — đúng nhóm byte SQL Server so sánh đầu tiên khi sắp xếp `uniqueidentifier` → tăng dần theo thời gian.
- EF Core: `ValueGeneratedNever()` cho `Conversation.Id`. Có thể giữ `DEFAULT NEWSEQUENTIALID()` trong DB cho bản ghi chèn tay (DBA quyết).
- Thời gian lấy từ `IClock` (test được).

## Hệ quả
+ Id biết trước, ít phân mảnh index, không round-trip DB.
− Trong cùng 1 ms thứ tự là ngẫu nhiên (chấp nhận). Nhiều máy chủ lệch đồng hồ → xen kẽ nhẹ (chấp nhận).
− Comment trong `SequentialGuid.cs` ghi "độ phân giải 1/300 giây" nhưng mã dùng ms — chỉ là sai comment (báo backend-dotnet).
