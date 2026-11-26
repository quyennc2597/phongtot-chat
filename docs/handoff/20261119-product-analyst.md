# Handoff — product-analyst — 19/11/2026

## Đã làm
- Đọc briefing Tech Lead, quyết định vòng 1 (`20261119-tech-lead-decisions-1.md`), PROMPT toàn bộ, TEAM.md, 6 mockup, ChatPolicy/Enums/Ports hiện có.
- Viết **BACKLOG**: 13 epic, **103 user story** (US-001…US-103), mỗi story có Given/When/Then, giai đoạn, ưu tiên, agent sở hữu, mockup liên quan.
  - P1 backend lõi: US-001…US-065 (gồm liên thông pfr-api US-001…010, US-016; ma trận quyền US-011; kiểm duyệt US-036…040; admin US-041…052; 8 integration test bắt buộc US-057…064 + test kiến trúc US-065).
  - P2 màn hình & client: US-066…US-094 (chat-web, admin, pt-bridge).
  - P3 vận hành: US-095…US-103.
- Đã đưa quyết định Tech Lead #1, #2, #3, #5, #6, #7, #8b vào tiêu chí chấp nhận.
- Viết **GLOSSARY** (AppType, PFR/PFP/PFH/PFW, PairKey, Support inbox, ClientMsgId, Payload, ContextTitle, snapshot, UserName…).
- Viết **OPEN_QUESTIONS**: 35 câu (Q-01…Q-35), mỗi câu có giả định và mức chặn.

## File thay đổi
- `docs/BACKLOG.md` (mới), `docs/GLOSSARY.md` (mới), `docs/OPEN_QUESTIONS.md` (mới), `docs/handoff/20261119-product-analyst.md` (mới).

## Lệnh đã chạy & kết quả
- Chỉ đọc file (ls/grep/cat). Không build, không sửa code, không commit.

## Việc còn lại
- Cập nhật backlog khi người dùng/Tech Lead trả lời câu hỏi mở.

## Cần ai làm gì
- **Tech Lead / người dùng:** trả lời 3 câu **chặn phát hành**: Q-04 (role PFW nào được làm admin chat), Q-07 (pfr-api tra hồ sơ theo Id + roles), Q-08 (service token gọi pfr-api). Chặn một phần: Q-06 (môi giới phụ trách phòng khi thiếu `targetUserId`), Q-09 (API lịch hẹn/phiếu cọc và hành vi các nút "Xác nhận/Đổi giờ/Đặt cọc"). Không câu nào chặn P1.
- **solution-architect:** duyệt endpoint bổ sung ở Q-16 (flags, reports resolve/reject, unflag, unlock, unrestrict, export, related, xoá device), tham số `q` (Q-20), sự kiện bridge `nav:appointment` (Q-09).
- **backend-dotnet:** lưu ý US-041 — "Nhắn tin mới" phải dùng lại hội thoại admin hiện có với `(target, context)` bất kể admin nào mở (Q-03).
- **dba-sqlserver:** seed theo Q-25 (Phạm Quốc Bảo có 2 vai, thêm Host Vũ Thanh Thu); xem Q-15 (báo cáo cấp hội thoại).
- **ui-fidelity-reviewer:** chấp nhận khác biệt MobileHost (nhóm → 1-1) theo Q-19; trang không có mockup chấm theo token (Q-30).

## Cập nhật vòng 2 (theo decisions-1 #13, #23–#30)
- BACKLOG: US-010 viết lại (`/dev/token` 4 điều kiện, issuer dev riêng, compose Production/127.0.0.1, nginx chặn `/dev/`); US-004 thứ tự forceLogout → HubException → Abort + `CloseOnAuthenticationExpiration`; US-005/US-048 Banned không đọc/gửi/tải file; US-009 `Auth:AdminRoles` = Admin, Manager; US-011/US-016/US-041/US-059 201 tạo mới / 200 dùng lại; US-041 PairKey chung đội hỗ trợ; US-019 audit `monitor_read` (≤1/admin/hội thoại/giờ); US-034/US-064 download-url người ngoài = 404; US-063 415/413.
- OPEN_QUESTIONS: Q-04 giả định Admin, Manager; Q-12 chốt một phần; Q-03, Q-31 đóng.
