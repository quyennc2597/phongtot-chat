# ADR-0021: Thư viện `chat-feature` — một khung chat dùng chung cho web chat, WebView và admin

- Trạng thái: **Chấp nhận** (25/11/2026). Người dùng yêu cầu: "phần chat trực tiếp viết thành 1 component dùng chung, sửa 1 chỗ các phần khác đều được sửa".
- Bổ sung ADR-0011 (ranh giới lib Angular).

## Bối cảnh
- `chat-ui` (type:ui) chỉ hiển thị, không gọi store; `chat-core` (type:data) không được import `chat-ui`.
- Vì vậy phần "ghép" danh sách tin + ô soạn tin + hành vi (gửi, trả lời, xem ảnh lớn, gửi lại, tải tin cũ…) nằm lặp lại ở
  `apps/chat-web/.../conversation.page.ts` và `apps/admin/.../admin-conversation.page.ts`. Thêm tính năng (trả lời tin, xem ảnh lớn)
  phải sửa ở cả hai trang.

## Quyết định
- Thêm `libs/chat-feature` (type:feature, alias `@phongtot/chat-feature`): được import `chat-core` + `chat-ui`, **không** import app
  hay `HttpClient` (ESLint `no-restricted-imports`).
- Component `<pt-chat-thread>` (`ChatThreadComponent`) chứa MỌI hành vi chat chung:
  - gửi chữ (Enter gửi, Shift+Enter xuống dòng), ảnh (chọn / dán: xem trước rồi mới gửi), tệp, video;
  - trả lời tin (thanh "Đang trả lời", trích dẫn, bấm trích dẫn → cuộn + tô sáng tin gốc);
  - bấm ảnh/video → `pt-media-viewer`; gửi lại tin lỗi; tải tin cũ; báo "đang nhập".
- Trang (web chat, admin; WebView dùng chính trang web chat) chỉ truyền `rows` (buildMessageRows theo tuỳ chọn của màn) và cấu hình
  (variant, quyền gửi, mẫu tin…), và xử lý phần riêng qua output: thẻ phòng, lịch hẹn, cờ vi phạm, tải tệp qua native, điều hướng.
- Nền danh sách tin đổi bằng biến CSS `--chat-thread-bg`.

## Hệ quả
- Sửa hành vi chat một chỗ (`libs/chat-feature/src/chat-thread/chat-thread.component.ts`) → web, WebView và admin cùng đổi.
- Kiểm chứng 25/11/2026: E2E `tools/e2e-realtime/run.mjs` 26/26 đạt (web, admin, 3 WebView), báo cáo
  `docs/test-reports/2026-11-25-soan-tin-tra-loi/`.

## Bổ sung 26/11/2026 — gom nốt phần còn lặp quanh khung chat
Rà soát `docs/reviews/2026-11-26/03-frontend.md` (D8–D13) thấy hai trang vẫn tự viết: dựng `rows`, "đang nhập", tải tệp, mở vị trí,
gửi thẻ phòng, chọn ảnh qua native, chỉ đường lịch hẹn, phòng của hội thoại → admin thiếu "đang nhập", bấm tin vị trí không có phản hồi,
tải ảnh/video bị coi là tài liệu, phòng không lấy giá trực tiếp từ pfr-api.

- `pt-chat-thread` tự làm các việc trên. Trang chỉ truyền cấu hình (`senderNames`, `admin`, `moderation`, `clearedFlags`,
  `conversation`…) và xử lý: `openRoom`, `openDeposit`, `appointmentAction` (trừ "chỉ đường"), `hideFlagged` / `dismissFlagged`,
  `notice` (thông báo ngắn).
- `ConversationRoomStore` (chat-core): phòng của hội thoại — pfr-api trực tiếp → thẻ phòng → ngữ cảnh. Khung chat, cột thông tin
  web và "Phòng liên quan" của admin đọc chung một nguồn.
- Kiểm chứng: build chat-web + admin, lint, vitest 49/49; E2E `run.mjs` **26/26** (web, admin, 3 WebView),
  `docs/test-reports/2026-11-26-chat-dung-chung/`.

## Bổ sung 26/11/2026 (2) — danh sách hội thoại + header dùng chung
- `<pt-conversation-list>` (chat-ui): ô tìm kiếm (khử dội 400ms), chip lọc, lỗi / rỗng, cuộn ảo, "tải thêm". Dùng ở web chat
  (mobile + desktop), admin "Hộp thư của tôi", "Giám sát", "Bị gắn cờ" (chèn "Chỉ tin bị gắn cờ" qua `[listExtra]`).
- `<pt-conversation-header>` (chat-ui) + `toConversationHeaderView` (chat-core): nút ←, avatar, tên, nhãn vai trò (admin), dòng trạng thái;
  giám sát → "A ↔ B" + "Giám sát · chỉ đọc". Nút thao tác bên phải do trang chiếu vào.
- `@phongtot/chat-ui/icon`: điểm vào nhẹ cho khung app → gói tải đầu web chat 563 → 490 kB, admin 577 → 506 kB.
- Kiểm chứng: E2E realtime 26/26, responsive 32/32.
