# ADR-0022: Admin responsive (bỏ khoá min-width 1200px)

- Trạng thái: **Chấp nhận** (25/11/2026). Người dùng yêu cầu: "giao diện các màn kể cả admin cũng phải làm responsive".

## Bối cảnh
- `apps/admin/src/styles.scss` khoá `body { min-width: 1200px }` → dưới 1200px trang tràn ngang (điện thoại tràn 825px).
- Web chat đã responsive (LayoutService: mobile / desktop / wide).

## Quyết định
| Bề rộng | Sidebar | Hộp thư / Giám sát | Hội thoại |
|---|---|---|---|
| ≥ 1280px | Đầy đủ 220px | Danh sách 322px + khung chat | Cột thông tin 240px |
| 1024–1279px | Thu gọn còn icon (72px, chữ cho trình đọc màn hình + `title`) | Danh sách 280px + khung chat | Cột thông tin thành ngăn trượt, nút ⓘ |
| 768–1023px | Icon | Một cột: danh sách **hoặc** hội thoại (nút ← quay lại); ẩn thanh "Tin nhắn" khi đang mở hội thoại | như trên |
| < 768px | Thanh trên 52px + nút ☰ mở menu trượt | như trên | Nút trên header chỉ còn icon; dòng trạng thái 1 dòng |

- Nút ở thanh trên (Thông báo hàng loạt, Nhắn tin mới) và header hội thoại (Gọi, Đánh dấu đã xử lý, Xuất lịch sử) chỉ còn icon khi hẹp,
  vẫn có `aria-label` + `title`.
- Ngăn trượt (menu, thông tin): khi đóng `visibility: hidden` (không nhận Tab); khi mở đưa focus vào nút đóng; Esc đóng; nền tối là
  nút `aria-hidden` chỉ cho chuột.
- Hộp thoại "Nhắn tin mới" và trang biểu mẫu (Thông báo hàng loạt, Mẫu tin) thu gọn padding, 3 lựa chọn xếp dọc trên điện thoại.

## Kiểm chứng
- `tools/e2e-realtime/responsive.mjs`: 8 màn (web chat + admin) × 4 cỡ (375, 768, 1024, 1366) → **32/32 không tràn ngang, không phần tử
  bị cắt, không lỗi JS**; 4 thao tác trên màn nhỏ (☰ menu, danh sách ↔ hội thoại, ⓘ + Esc, gửi tin trên điện thoại) đạt.
  Báo cáo: `docs/test-reports/2026-11-25-responsive/report.html`.
- E2E realtime `run.mjs` sau khi sửa: 26/26.
