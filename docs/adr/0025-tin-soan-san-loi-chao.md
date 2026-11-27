# ADR-0025: Tin soạn sẵn — câu hỏi gợi ý, lời chào mở đầu, mẫu tin riêng của môi giới

- Trạng thái: **Chấp nhận** (27/11/2026). Người dùng yêu cầu: "ở admin có chức năng setup câu hỏi sẵn mẫu tin cho khách hàng, cho admin.
  Với môi giới thì có chức năng setup mẫu tin cho từng môi giới" + "lời mở đầu mỗi tin: khách bấm vào thì có lời chào khách; có danh sách
  trả lời mặc định cho khách".

## Quyết định — một bảng `chat.MessageTemplates`, thêm `Kind` + `OwnerParticipantId` (migration `AddTemplateKindOwner`)
| Kind | Ai đặt | Ai thấy / dùng | Hiện ở |
|---|---|---|---|
| 1 `AdminReply` (đã có) | Admin | Admin khi nhắn với tư cách Phòng Tốt Hỗ trợ (`TargetAppType` = người nhận) | Hàng "Mẫu tin:" ô soạn tin admin, modal "Nhắn tin mới" |
| 2 `QuickQuestion` | Admin | Người dùng có vai trò `TargetAppType` (khách / môi giới / chủ nhà; NULL = mọi vai trò) | Chip trên ô soạn tin — bấm là GỬI (thay danh sách viết cứng ở web chat) |
| 3 `Personal` | Từng môi giới / chủ nhà (`OwnerParticipantId`) | Chỉ người tạo (tối đa 50) | Hàng "Mẫu tin:" — bấm để CHÈN vào ô soạn, sửa rồi gửi; chip "Quản lý" |
| 4 `Greeting` | Admin (mặc định theo bên chào: Phòng Tốt Hỗ trợ / môi giới / chủ nhà) hoặc môi giới / chủ nhà (riêng) | Người mở hội thoại với bên đó | Dòng đầu cuộc trò chuyện "· Lời chào tự động" |

- **Lời chào không lưu thành tin**: client dựng dòng giả (messageId 0 → không trả lời, không "đã xem", không tính chưa đọc, admin
  không thấy như tin). Chỉ hiện khi đã ở đầu lịch sử. `{ten}` → tên người mở chat. Ưu tiên: lời chào riêng → mặc định của admin cho vai
  trò bên chào → không có. Admin / giám sát không thấy lời chào (`greeting=false`).
- API:
  - Admin: `GET /api/admin/templates?kind=admin|quick|greeting|all`, `POST/PUT` có `kind` (không sửa được mẫu cá nhân qua đây).
  - Người dùng: `GET /api/templates/mine` → `{ quickQuestions, templates, canManage, greeting }`; `POST/PUT/DELETE /api/templates/mine[/{id}]`;
    `PUT /api/templates/mine/greeting { text }` (rỗng = bỏ); `GET /api/conversations/{id}/greeting` → `{ text, senderName }`.
  - Khách tạo mẫu tin → 403 `templates_not_allowed`.
- Giao diện (dùng chung): `TemplateStore` (chat-core); `pt-composer` thêm chip "Quản lý" / "+ Tạo mẫu tin"; `pt-chat-thread` thêm lời chào;
  web chat: trang `#/mau-tin` "Mẫu tin của tôi" (lời chào + mẫu tin), nút ở đầu danh sách (môi giới / chủ nhà); admin: trang "Mẫu tin"
  3 tab + mục "Mẫu tin" ở menu trái.
- Dữ liệu dev (chạy cả với DB đã seed): 4 câu hỏi gợi ý cho khách, 3 lời chào mặc định.

## Kiểm chứng (27/11/2026)
`tools/e2e-realtime/templates.mjs` **10/10** (admin 3 tab + thêm câu hỏi; khách thấy lời chào có tên + chip, bấm chip gửi ngay, admin không
thấy lời chào như tin; môi giới đặt lời chào + mẫu tin, chip "Mẫu tin:" chèn vào ô soạn; khách mới thấy lời chào riêng của môi giới; khách
tạo mẫu → 403; test tự dọn dữ liệu). Hồi quy: realtime 26/26, đăng nhập 13/13, khách bắt đầu chat 7/7, responsive 32/32.
Lint toàn bộ frontend sạch (sửa nốt 11 lỗi cũ `Observable<void>` / `delete` động).
