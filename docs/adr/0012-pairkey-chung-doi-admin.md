# ADR-0012: Hội thoại admin↔người dùng là của CHUNG đội hỗ trợ (PairKey `0:`)

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead (quyết định #2, #13, Q-03) · Ghi: solution-architect

## Bối cảnh
Người dùng chỉ thấy "Phòng Tốt Hỗ trợ", không thấy từng nhân viên. Nếu PairKey dùng Id của admin đã tạo thì khi admin A và B cùng "Nhắn tin mới" cho một khách sẽ sinh 2 hội thoại, và admin B không trả lời được hội thoại admin A đã mở.

## Quyết định
- Hội thoại Direct do admin mở dùng PairKey định danh chung đội: `"0:{targetParticipantId}:{ContextType}:{ContextId}"` (`PairKey.CreateForSupportTeam`). Mọi admin mở lại đúng hội thoại đó; unique index `UX_Conversations_PairKey` giữ nguyên.
- `ChatPolicy`: admin được gửi vào hội thoại `Support` HOẶC `Direct` có một thành viên là Admin. Admin chưa là thành viên Direct vẫn gửi được nhưng **không** được thêm làm thành viên (Direct giữ đúng 2 thành viên). Tin đứng tên "Phòng Tốt Hỗ trợ", tên nhân viên ở dòng phụ.
- Admin khác nhận realtime qua `JoinConversation` (giám sát) và inbox admin chung (Dapper — dba).
- Hội thoại Customer↔Broker / Broker↔Host: admin chỉ giám sát (đọc), không gửi.

## Hệ quả
+ Không trùng hội thoại; đội hỗ trợ dùng chung hộp thư như Support.
− `0` là Id "ảo" trong PairKey. Participant Id thật luôn ≥ 1 (IDENTITY) nên không xung đột. Mọi PairKey phải sinh qua value object `PairKey`, không tự ghép chuỗi.
