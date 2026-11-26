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
