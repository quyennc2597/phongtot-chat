/*
  Truy vấn đọc chính của DapperReadDb (backend/src/PhongTot.Chat.Infrastructure/ReadDb/DapperReadDb.cs)
  dạng chạy tay được trong SSMS, kèm nhận xét execution plan dự kiến.
  Đã chạy thật trên SQL Server Express 2022 với dữ liệu seed (19/11/2026) — đúng kết quả; plan nhận xét theo
  thiết kế index (dữ liệu seed quá nhỏ để đo thời gian). Khi có dữ liệu tải thật: SET STATISTICS IO ON và so sánh.
*/

DECLARE @Viewer bigint = 5, @Limit int = 31,
        @CursorAt datetime2(3) = NULL, @CursorId uniqueidentifier = NULL,
        @C uniqueidentifier, @Before bigint = 9223372036854775807, @Since bigint = 0;

---------------------------------------------------------------------------------------------------
-- 1. Danh sách hội thoại của người dùng (keyset LastMessageAt DESC, Id DESC; 1 truy vấn, không N+1)
--    Plan: Index Seek IX_Members_Participant (covering) → Nested Loops Clustered Seek PK_Conversations
--    → Nested Loops seek PK_Messages (tin cuối) → OUTER APPLY: seek PK_ConversationMembers + PK_ChatParticipants
--    (≤ 2 hàng/hội thoại) → Top N Sort trên số hội thoại của người xem (thường < vài trăm).
--    Không OFFSET: trang sau truyền @CursorAt/@CursorId của dòng cuối.
---------------------------------------------------------------------------------------------------
WITH Scope AS (
    SELECT me.ConversationId, me.UnreadCount, CAST(1 AS bit) AS IsMember
    FROM chat.ConversationMembers me
    WHERE me.ParticipantId = @Viewer AND me.IsArchived = 0
), Q AS (
    SELECT c.Id, c.Type, c.Status, c.ContextType, c.ContextId, c.ContextTitle,
           c.LastMessageId, c.LastMessageAt, c.LastMessagePreview, c.IsFlagged, c.AssignedAdminParticipantId,
           lm.SenderParticipantId AS LastSenderId, s.UnreadCount, s.IsMember, cp.*
    FROM Scope s
    JOIN chat.Conversations c ON c.Id = s.ConversationId
    LEFT JOIN chat.Messages lm ON lm.ConversationId = c.Id AND lm.Id = c.LastMessageId
    OUTER APPLY (
        SELECT MAX(CASE WHEN x.rn = 1 THEN x.Id END) AS Cp1Id, MAX(CASE WHEN x.rn = 1 THEN x.DisplayName END) AS Cp1Name,
               MAX(CASE WHEN x.rn = 1 THEN x.AppType END) AS Cp1AppType,
               MAX(CASE WHEN x.rn = 2 THEN x.Id END) AS Cp2Id, MAX(CASE WHEN x.rn = 2 THEN x.DisplayName END) AS Cp2Name
        FROM (SELECT op.Id, op.DisplayName, op.AppType,
                     ROW_NUMBER() OVER (ORDER BY CASE WHEN op.AppType = 4 THEN 1 ELSE 0 END, op.AppType, op.Id) AS rn
              FROM chat.ConversationMembers om JOIN chat.ChatParticipants op ON op.Id = om.ParticipantId
              WHERE om.ConversationId = c.Id AND om.ParticipantId <> @Viewer) x
        WHERE x.rn <= 2) cp
)
SELECT TOP (@Limit) * FROM Q q
WHERE @CursorAt IS NULL   -- (Dapper chỉ thêm điều kiện keyset khi có cursor)
   OR q.LastMessageAt < @CursorAt OR (q.LastMessageAt = @CursorAt AND q.Id < @CursorId) OR q.LastMessageAt IS NULL
ORDER BY q.LastMessageAt DESC, q.Id DESC;

---------------------------------------------------------------------------------------------------
-- 2. Hộp thư admin: thêm nhánh Support chưa gán / gán cho tôi
--    Plan nhánh 2: Index Seek IX_Conversations_Support_Assigned (filtered Type = 2) hai lần (IS NULL, = @Viewer)
--    + anti-semi-join PK_ConversationMembers. Chưa đọc của Support chưa tham gia: 2 seek trên CIX_Messages_Conv_Id.
---------------------------------------------------------------------------------------------------
SELECT c.Id
FROM chat.Conversations c
WHERE c.Type = 2
  AND (c.AssignedAdminParticipantId IS NULL OR c.AssignedAdminParticipantId = @Viewer)
  AND NOT EXISTS (SELECT 1 FROM chat.ConversationMembers x WHERE x.ConversationId = c.Id AND x.ParticipantId = @Viewer);

---------------------------------------------------------------------------------------------------
-- 3. Trang tin nhắn (30 tin, cuộn lên): WHERE ConversationId = @C AND Id < @Before ORDER BY Id DESC
--    Plan: Clustered Index Seek CIX_Messages_Conv_Id, range scan BACKWARD, Top 31 → đọc đúng ~31 hàng liên tục.
--    Join người gửi: Nested Loops seek PK_ChatParticipants. Không Sort.
---------------------------------------------------------------------------------------------------
SET @C = (SELECT TOP (1) ConversationId FROM chat.ConversationMembers WHERE ParticipantId = @Viewer);
SELECT TOP (31) m.Id, m.ConversationId, m.ClientMsgId, m.SenderParticipantId,
       p.DisplayName AS SenderName, p.AppType AS SenderAppType,
       m.Type, m.Content, m.Payload, m.Status, m.FlagReason, m.CreatedAt
FROM chat.Messages m
LEFT JOIN chat.ChatParticipants p ON p.Id = m.SenderParticipantId
WHERE m.ConversationId = @C AND m.Id < @Before
ORDER BY m.Id DESC
OPTION (FAST 30);

---------------------------------------------------------------------------------------------------
-- 4. /sync sau khi kết nối lại: tin Id > @Since trong mọi hội thoại của tôi (tối đa 501)
--    Plan: Seek IX_Members_Participant → Nested Loops Clustered Seek CIX_Messages_Conv_Id (ConversationId = x AND Id > @Since)
--    → Top N Sort theo Id (chỉ trên các tin mới — ít). Không quét bảng Messages.
---------------------------------------------------------------------------------------------------
SELECT TOP (501) m.Id, m.ConversationId, m.Type, m.Content, m.CreatedAt
FROM chat.ConversationMembers cm
JOIN chat.Messages m ON m.ConversationId = cm.ConversationId AND m.Id > @Since
WHERE cm.ParticipantId = @Viewer
ORDER BY m.Id;

---------------------------------------------------------------------------------------------------
-- 5. Tổng chưa đọc (badge): Seek IX_Members_Participant (UnreadCount nằm trong INCLUDE) → Stream Aggregate.
---------------------------------------------------------------------------------------------------
SELECT ISNULL(SUM(CAST(UnreadCount AS bigint)), 0) FROM chat.ConversationMembers WHERE ParticipantId = @Viewer AND UnreadCount > 0;

---------------------------------------------------------------------------------------------------
-- 6. Giám sát — chỉ hội thoại bị gắn cờ, cặp Broker↔Host ("2-3")
--    Plan: Index Seek IX_Conversations_Flagged (filtered, đã sắp LastMessageAt DESC, Id DESC) → Nested Loops
--    lấy 2 thành viên → lọc Cp1AppType/Cp2AppType → Top. Không flagged: scan ngược IX_Conversations_LastMessageAt
--    và dừng sớm khi đủ @Limit (lọc cặp/anti-join admin là residual) — nếu cặp hiếm, cân nhắc cột PairType persisted.
--    Từ khóa dùng LIKE '%x%' (không seek được) — chấp nhận ở quy mô hiện tại; mở rộng: Full-Text / cột tìm kiếm.
---------------------------------------------------------------------------------------------------
SELECT TOP (31) c.Id, c.LastMessageAt, c.LastMessagePreview
FROM chat.Conversations c
WHERE c.IsFlagged = 1 AND c.Type = 1
  AND NOT EXISTS (SELECT 1 FROM chat.ConversationMembers am JOIN chat.ChatParticipants ap ON ap.Id = am.ParticipantId
                  WHERE am.ConversationId = c.Id AND ap.AppType = 4)
ORDER BY c.LastMessageAt DESC, c.Id DESC;

---------------------------------------------------------------------------------------------------
-- 7. Broadcast: duyệt participant theo keyset Id (IX_Participants_AppType (AppType, Id)) — seek mỗi AppType, merge.
---------------------------------------------------------------------------------------------------
SELECT TOP (1000) p.Id FROM chat.ChatParticipants p
WHERE p.AppType IN (1, 3) AND p.Id > 0 AND p.Status <> 3
ORDER BY p.Id;

---------------------------------------------------------------------------------------------------
-- 8. Tìm nội dung tin bằng Full-Text (khi instance có FTS):
---------------------------------------------------------------------------------------------------
-- SELECT TOP (50) m.Id, m.ConversationId, m.Content FROM chat.Messages m
-- WHERE m.ConversationId = @C AND CONTAINS(m.Content, N'"chuyển khoản*"') ORDER BY m.Id DESC;
