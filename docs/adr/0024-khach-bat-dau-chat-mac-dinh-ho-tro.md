# ADR-0024: Khách hàng bắt đầu chat — môi giới theo phòng, không có môi giới thì mặc định Phòng Tốt Hỗ trợ

- Trạng thái: **Chấp nhận** (26/11/2026). Người dùng hỏi: "tôi là khách hàng giờ phải làm thế nào để chat được với môi giới hoặc admin.
  Nếu không có môi giới nào thì chắc phải mặc định chat được với admin chứ".

## Bối cảnh
- ChatPolicy: khách KHÔNG tự tìm người lạ. Khách nhắn môi giới qua ngữ cảnh phòng (môi giới phụ trách phòng lấy từ pfr-api).
- Trước đây: phòng không có môi giới → lỗi `no_room_contact`; nút "Soạn tin" (→ hỗ trợ) chỉ có trên điện thoại; danh sách trống không có gì để bấm.

## Quyết định
| Khách muốn | Cách |
|---|---|
| Nhắn **Phòng Tốt Hỗ trợ** | Nút ✎ "Nhắn Phòng Tốt Hỗ trợ" ở đầu danh sách (mọi cỡ màn hình) + nút lớn khi danh sách trống |
| Nhắn **môi giới của một phòng** | Nút "Nhắn môi giới" ở trang phòng: app → `chat:open { roomId }` (WebView); web → link `https://<chat>/?room=<mã phòng>` |
| Phòng **chưa có môi giới** (hoặc không tìm thấy môi giới) | Backend `StartConversation` tự mở hội thoại **Phòng Tốt Hỗ trợ**, giữ ngữ cảnh phòng (admin thấy khách hỏi phòng nào) |

- Chỉ áp dụng cho khách (`AppType.Customer`) nhắn theo phòng; môi giới nhắn chủ nhà mà phòng không có chủ nhà vẫn báo `no_room_contact`.
- Mã phòng trên URL kiểm tra `^[\w.-]{1,64}$`; không phải token.
- Dữ liệu dev: phòng `cau-giay-p101` (chưa có môi giới) để thử.

## Kiểm chứng
`tools/e2e-realtime/customer-start.mjs` **7/7**: khách mới thấy nút + hướng dẫn; bấm → hội thoại Phòng Tốt Hỗ trợ, gửi tin, admin nhận
realtime; `?room=suha-phu-my-p402` → môi giới Nguyễn Minh Tuấn; `?room=cau-giay-p101` → Phòng Tốt Hỗ trợ; điện thoại nút ✎ → hỗ trợ.
Hồi quy: đăng nhập 13/13, realtime 26/26, responsive 32/32.
