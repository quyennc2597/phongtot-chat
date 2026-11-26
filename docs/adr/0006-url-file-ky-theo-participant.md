# ADR-0006: URL file ký HMAC kèm `participantId`

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead · Ghi: solution-architect

## Bối cảnh
PROMPT yêu cầu `GET /files/{key}?exp=&sig=&dl=` vừa có chữ ký HMAC vừa "kiểm tra người xem là thành viên hội thoại". Nhưng `<img src>`, `<video>`, trình tải native không gửi header `Authorization` → server không biết người xem là ai. Không được đặt JWT vào query (PROMPT 11: không để token trong URL, tránh lộ qua log/referrer).

## Quyết định
- URL: `/files/{key}?p={participantId}&exp={unixSeconds}&sig={base64url(HMAC-SHA256(key|p|exp|dl))}&dl=0|1`, hạn **15 phút**.
- Khóa HMAC riêng (`Files:UrlSigningKey`, env — D-021), không dùng chung khóa JWT.
- URL chỉ được tạo cho participant **đã xác thực** và qua `ChatPolicy.CanRead` (khi trả MessageDto hoặc `GET /api/files/{id}/download-url`).
- Khi phát file (`ServeFileHandler`): kiểm tra chữ ký + hạn (so sánh hằng thời gian) → `conversationId` lấy từ key → `ChatPolicy.CanRead(participant p, conversation)` → `Attachment` chưa bị xoá. Bị xoá khỏi hội thoại / bị ẩn → URL cũ hết tác dụng ngay ở lần gọi tiếp.
- Không log query string `/files` (chứa `sig`).
- Bổ sung (ADR-0016, D-025, D-031): participant `Banned` bị từ chối khi phát file; `GET /api/files/{id}/download-url` của người ngoài hội thoại trả `404`; ký hàng loạt tối đa 100 key / 20 hội thoại; key phải qua `StorageKey.TryParse` và full path nằm trong `Storage:RootPath`.

## Hệ quả
+ Thẻ `<img>` dùng trực tiếp được; kiểm tra thành viên thật sự ở server; native tải được bằng URL (PROMPT 12.2).
− URL là "bearer" trong 15 phút: ai có URL (chia sẻ, lộ log proxy) xem được tới khi hết hạn — chấp nhận, hạn ngắn + `Cache-Control: private`.
− `p` lộ Id nội bộ participant (không nhạy cảm, không đoán ra người khác vì có chữ ký).
