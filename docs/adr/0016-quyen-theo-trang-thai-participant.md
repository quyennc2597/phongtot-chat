# ADR-0016: Quyền theo trạng thái participant (Banned / Restricted) và phiên Hub

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead (#1, #3, #27, #29, #30) · Ghi: solution-architect

## Quyết định
| Trạng thái | Đọc tin / tải file | Gửi tin / mở hội thoại | Bị nhắn tới |
|---|---|---|---|
| Active | ✓ | ✓ (theo ma trận mục 4) | ✓ |
| Restricted | ✓ | ✗ `participant_restricted` | ✓ |
| Banned | ✗ 403 `participant_banned` (CanRead, CanSend, ServeFile) | ✗ | ✗ `target_unavailable` (CheckStartDirect) |

- `ChatPolicy.CheckSend(actor, sender, conversation, …) → Error?`: hội thoại Locked → `conversation_locked`; người gửi không Active → `participant_restricted`. Kiểm tra chặn (UserBlocks) ở handler vì cần DB.
- Thêm vào ChatPolicy: `CanReport` (thành viên, không báo cáo tin của chính mình), `CanBlock` (hai người cùng ở một hội thoại Direct, không chặn được admin/Hỗ trợ), `CanModerate` / `CanMonitor` (admin).
- Bị ban → gửi `forceLogout` và server ngắt mọi kết nối Hub của participant đó.
- Hub bật `CloseOnAuthenticationExpiration = true`. Trong method Hub, nếu token đã hết hạn: gửi `forceLogout("token_expired")` cho Caller, ném `HubException("token_expired")`, rồi mới Abort.
- Admin đọc hội thoại khi không phải thành viên → ghi `AdminAuditLogs` action `monitor_read`, tối đa 1 bản ghi / admin / hội thoại / giờ (IMemoryCache).

## Hệ quả
+ Ma trận quyền tập trung một chỗ, unit test được. − Mỗi request đọc phải biết Status của actor (lấy cùng lúc với `EnsureParticipant`).
