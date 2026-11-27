# Rà soát cơ sở dữ liệu — 2026-11-26

Người rà: dba-sqlserver (chỉ đọc, không sửa code, không migrate, không ghi DB).
Phạm vi: `backend/src/PhongTot.Chat.Repository/**` (Entities, Context/Configurations, Context/Migrations, Context/Seed, Repositories/*),
các use case liên quan trong `PhongTot.Chat.Service` (SendMessage, MarkRead, Sync, GetMyConversations, MonitorConversations, ConversationOpener),
`Program.cs` (migrate/seed), `DependencyInjection.cs` (Hangfire), `docker-compose.yml`, `docs/OPERATIONS.md`, `docs/DATA_MODEL.md`.
MCP `sql-dev` không kết nối được trong phiên này, nên **không xem được execution plan thật**. Mọi nhận định về plan dưới đây là suy luận từ định nghĩa index và câu SQL, chỗ nào là giả định thì có ghi rõ.

---

## 1. Tóm tắt

**Điểm: 6,5/10.**

Nền tảng tốt hơn mặt bằng chung:
- Messages có clustered `(ConversationId, Id)` và PK nonclustered.
- Conversation dùng `SequentialGuid` đúng thứ tự sắp xếp của SQL Server.
- Toàn bộ cột thời gian là `datetime2(3)` UTC, enum lưu `tinyint`.
- Có unique `PairKey` filtered, unique `(ConversationId, ClientMsgId)` cho idempotency, CHECK ISJSON và filtered index cho hàng đợi nhỏ.
- Dapper luôn có tham số, không dùng OFFSET, migration production chạy bằng script idempotent và seed chỉ chạy ở Development.

Các điểm trừ chính:
1. **Lost update** trên bộ đếm chưa đọc và `LastMessage*`: đọc rồi ghi trong bộ nhớ, không có khóa, không có concurrency token.
2. **Lỗi keyset** khi `LastMessageAt IS NULL`. Đã báo ở S-10/F-01, đến nay chưa sửa.
3. **Hộp thư admin, badge đếm và màn giám sát** phải tính lại trên toàn bộ tập hội thoại, quét tin nhắn ở mỗi lần gọi. Tốn kém sẽ tăng theo tổng dữ liệu hệ thống chứ không theo kích thước trang. Đây là nút thắt đầu tiên khi lên hàng trăm nghìn hội thoại.
4. Chưa bật RCSI. Đọc nặng và ghi nóng sẽ chặn nhau.
5. Chưa có ràng buộc chống trùng hội thoại Support hay trùng lời chào riêng. Có FTS nhưng không truy vấn nào dùng tới. Chưa có chính sách retention.

## 2. Sơ đồ bảng (schema `chat`)

```
ChatParticipants (PK Id bigint identity; UX (UserId, AppType); IX (AppType, Id) INCLUDE (DisplayName, Status))
   │1
   ├──< ConversationMembers (PK clustered (ConversationId uniqueidentifier, ParticipantId); IX (ParticipantId) INCLUDE (...))
   │                         FK ConversationId → Conversations (CASCADE)
Conversations (PK clustered Id uniqueidentifier — SequentialGuid; UX PairKey WHERE NOT NULL;
               FK CreatedByParticipantId, AssignedAdminParticipantId → ChatParticipants;
               LastMessageId/LastMessageAt/LastMessagePreview/IsFlagged là cột phi chuẩn hoá)
   │1
   ├──< Messages (PK NONCLUSTERED Id bigint identity; CIX (ConversationId, Id) — KHÔNG unique;
   │              UX (ConversationId, ClientMsgId); IX SenderParticipantId WHERE NOT NULL;
   │              ReplyToMessageId không FK; FULLTEXT(Content) KEY PK_Messages nếu có FTS)
   │      │1
   │      ├──< MessageReports (PK Id; UX (MessageId, ReporterParticipantId); IX Open WHERE Status=1)
   │      └──< Attachments (MessageId nullable)
   ├──< Attachments (PK Id; UX StorageKey; UX ThumbnailKey filtered; IX (ConversationId, Id DESC); IX Pending WHERE Status=1)
UserBlocks (PK (Blocker, Blocked); IX (Blocked, Blocker); CHECK Blocker<>Blocked)
DeviceTokens (PK Id; UX Token; IX ParticipantId INCLUDE Token; FK CASCADE)
MessageTemplates (PK int Id; IX (Kind, OwnerParticipantId); OwnerParticipantId KHÔNG FK)
Broadcasts (PK Id; IX (Status, ScheduledAt))
AdminAuditLogs (PK Id; IX (AdminParticipantId, CreatedAt); IX (TargetType, TargetId, CreatedAt); CHECK ISJSON)
+ schema Hangfire (cùng database, PrepareSchemaIfNecessary = true)
```

## 3. Đối chiếu truy vấn nóng và index

| # | Truy vấn (file:dòng) | Index được dùng (suy luận) | Đánh giá |
|---|---|---|---|
| Q1 | Danh sách hội thoại của người dùng `GetListAsync` (`ConversationRepository.cs:161-232`) | `IX_Members_Participant` seek → `PK_Conversations` seek → CIX (tin cuối) → `PK_ConversationMembers` + `PK_ChatParticipants` (counterpart) → **Sort toàn bộ** → TOP | Chấp nhận được với người dùng thường (vài chục đến vài trăm hội thoại). Mỗi trang tốn O(số hội thoại của người dùng), không phải O(limit). `OR q.LastMessageAt IS NULL` cũng chặn đường dừng sớm. Có lỗi keyset (F-02) |
| Q2 | Hộp thư admin `GetListAsync(IsAdminInbox)` (`:98-112`, `:81-95`) | `IX_Conversations_Support_Assigned` (2 seek), `IX_Conversations_AdminShared` (quét toàn bộ), **`SupportUnreadApply` quét ngược Messages + join ChatParticipants cho MỌI hội thoại trong scope** | **Kém.** Scope lấy mọi Support chưa gán, kể cả đã Resolved, và mọi Direct của đội admin. Nó tăng không giới hạn (F-03) |
| Q3 | Badge admin `GetAdminCountsAsync` (`:322-355`) | Như Q2, cộng thêm `Monitored`: **quét mọi Conversations Type=1** với NOT EXISTS (Members ⋈ Participants) trên từng dòng | **Kém.** Chi phí O(toàn hệ thống) cho mỗi lần làm mới badge (F-03) |
| Q4 | Giám sát `GetMonitorListAsync` (`:278-320`) | `IX_Conversations_LastMessageAt` không chứa `Type`/`AssignedAdmin`/`IsFlagged` nên phải key lookup. `NoAdminMember` chạy trên từng dòng. Lọc `Pair`/từ khoá nằm sau OUTER APPLY | Trung bình–kém. Có lọc `pair`/`q` thì gần như quét hết (F-04) |
| Q5 | Trang tin `GetPageAsync` (`MessageRepository.cs:62-84`) | Seek ngược trên `CIX_Messages_Conv_Id`, tin trả lời seek CIX, người gửi qua PK | **Tốt** |
| Q6 | `/sync` `GetSinceAsync` (`:86-106`) | `IX_Members_Participant` → mỗi hội thoại seek CIX `Id > @Since` → Sort theo `m.Id` → TOP | Tốt khi `since` gần hiện tại. Khi `since=0` hoặc client offline lâu thì phải sort toàn bộ lịch sử, và có rủi ro parameter sniffing (F-11) |
| Q7 | Tổng chưa đọc `GetTotalUnreadAsync` (`:122-131`) | `IX_Members_Participant` (covering) | **Tốt** |
| Q8 | `CountUnreadAfterAsync` (MarkRead) (`:52-58`) | Seek dải CIX, Status/Sender là residual | **Tốt** |
| Q9 | Idempotent `FindByClientIdAsync` | `UX_Messages_Conv_ClientMsg` + lookup | **Tốt** |
| Q10 | `FindByPairKeyAsync` | `UX_Conversations_PairKey` (vế `= @p` suy ra được `IS NOT NULL`) | **Tốt** |
| Q11 | `FindOpenSupportAsync` (`ConversationRepository.cs:146-155`) | `IX_Conversations_CreatedBy` + lookup (ContextId, Status, CreatedAt) | Tạm ổn. Không có unique nên có thể tạo trùng (F-07) |
| Q12 | Admin tìm người `SearchAsync` (`ParticipantRepository.cs:378-413`) | Không có index phù hợp. `LIKE '%kw%'` trên DisplayName/PhoneMasked phải quét toàn bộ và sort theo DisplayName | Trung bình (F-10) |
| Q13 | Broadcast duyệt participant `GetIdsByAppTypesAsync` (`:415-433`) | `IX_Participants_AppType (AppType, Id)` với nhiều AppType trong `IN`. Muốn `ORDER BY Id` thì phải gộp/sort mọi Id > @After ở mỗi batch | Thấp (F-14) |
| Q14 | Mẫu tin `GetTemplatesAsync` / cá nhân (`AdminRepository.cs:284-319`) | `IX_MessageTemplates_Kind_Owner` (bảng rất nhỏ) | Tốt. `int[]` so với cột `tinyint` gây CONVERT_IMPLICIT phía tham số nhưng vẫn seek được. Không đáng ngại |
| Q15 | Job dọn file `GetPendingOlderThanAsync` | `IX_Attachments_Pending` (filtered, EF đưa hằng `Status = 1` thẳng vào SQL) | **Tốt** |
| Q16 | `IsBlockedEitherWayAsync` | Cả hai chiều đều seek trên PK `(Blocker, Blocked)` | Tốt. `IX_UserBlocks_Blocked` chưa có truy vấn nào dùng (F-13) |
| Q17 | Đếm báo cáo mở, hội thoại gắn cờ | `IX_MessageReports_Open`, `IX_Conversations_Flagged` | **Tốt** |
| Q18 | Thiết bị `GetByParticipantsAsync` | `IX_DeviceTokens_Participant` + key lookup (EF lấy mọi cột) | Tốt |
| Q19 | Tìm kiếm nội dung tin | FULLTEXT có tạo nhưng **không có truy vấn `CONTAINS` nào** | Index thừa (F-09) |
| Q20 | "Ảnh và tệp đã gửi", lịch sử tin theo người gửi | `IX_Attachments_Conversation`, `IX_Messages_Sender` | **Chưa có truy vấn dùng** (F-13) |

## 4. Phát hiện theo mức độ

### Cao

#### F-01 · Cao · Lost update: `UnreadCount`, `LastMessageId`, `LastMessageAt` bị ghi đè khi gửi tin hoặc đọc tin đồng thời
- **Bằng chứng:**
  - `Entities/ConversationMember.cs:29` dùng `UnreadCount++` trên entity đã tải.
  - `Entities/Conversation.cs:147,151,164-165`: `LastMessageAt = message.CreatedAt`, `IncrementUnread()`, `if (LastMessageId is null || message.Id > LastMessageId)` đều so với giá trị đã tải từ trước.
  - `Service/Messages/SendMessage.cs:100-148` tải aggregate (`GetByIdAsync` dưới READ COMMITTED, không khóa) rồi `SaveChangesAsync`.
  - Không có `IsRowVersion`/`IsConcurrencyToken` nào. Grep trong Repository không ra kết quả.
  - `Service/Messages/MarkRead.cs:25-32`: đếm `remaining` rồi ghi `UnreadCount = remaining` cũng không khóa.
- **Tác động:**
  - Hai tin gửi gần như cùng lúc vào một hội thoại (1-1 cả hai bên đang gõ, hoặc Support có nhiều admin): cả hai transaction đọc `UnreadCount = 5` rồi cùng ghi `6`, mất một lượt tăng.
  - Nếu tin Id lớn hơn commit trước, transaction còn lại ghi đè `LastMessageId`/`LastMessageAt`/`LastMessagePreview` bằng tin cũ hơn. Danh sách sẽ hiện sai tin cuối.
  - MarkRead đếm xong, có tin mới commit chen vào, rồi MarkRead ghi `0`, làm mất badge chưa đọc.
  - Lỗi này âm thầm và không tự hồi phục.
- **Đề xuất:** cập nhật nguyên tử ở phía DB, giữ đúng thứ tự 6 bước gửi tin.
  ```csharp
  // Sau khi INSERT tin (đã có Id), trong cùng transaction:
  await db.ConversationMembers
      .Where(m => m.ConversationId == convId && m.ParticipantId != senderId)
      .ExecuteUpdateAsync(s => s.SetProperty(m => m.UnreadCount, m => m.UnreadCount + 1)
                                .SetProperty(m => m.IsArchived, false), ct);
  await db.Conversations
      .Where(c => c.Id == convId && (c.LastMessageId == null || c.LastMessageId < msgId))
      .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastMessageId, msgId)
                                .SetProperty(c => c.LastMessageAt, createdAt)
                                .SetProperty(c => c.LastMessagePreview, preview), ct);
  ```
  Có thể thay bằng cách khóa hàng hội thoại ngay đầu transaction (`SELECT ... FROM chat.Conversations WITH (UPDLOCK, ROWLOCK) WHERE Id=@id`) để tuần tự hoá việc gửi trong một hội thoại.
  MarkRead nên tính trong một câu:
  ```sql
  UPDATE m SET LastReadMessageId = IIF(@UpTo > m.LastReadMessageId, @UpTo, m.LastReadMessageId),
               UnreadCount = (SELECT COUNT(*) FROM chat.Messages x
                              WHERE x.ConversationId = m.ConversationId AND x.Id > IIF(@UpTo > m.LastReadMessageId, @UpTo, m.LastReadMessageId)
                                AND x.Status = 1 AND (x.SenderParticipantId IS NULL OR x.SenderParticipantId <> m.ParticipantId))
  FROM chat.ConversationMembers m WITH (UPDLOCK)
  WHERE m.ConversationId = @C AND m.ParticipantId = @P;
  ```
  Nên thêm `rowversion` cho `Conversations` để phát hiện các ghi đè khác (Lock/Resolve/Assign song song với gửi tin).

#### F-02 · Cao · Keyset danh sách hội thoại sai khi `LastMessageAt IS NULL` (chưa sửa từ S-10/F-01)
- **Bằng chứng:**
  - `ConversationRepository.cs:122-124`: `(q.LastMessageAt < @CursorAt OR (... AND q.Id < @CursorId) OR q.LastMessageAt IS NULL)`.
  - `Service/Conversations/GetMyConversations.cs:52-55`: `Encode` trả `null` khi phần tử cuối có `LastMessageAt = null`.
  - `Admin/MonitorConversations.cs:48` dùng cùng cursor.
- **Tác động:**
  - Hội thoại chưa có tin (mở Direct, hoặc admin mở mà chưa gửi) xếp cuối do NULL nhỏ nhất khi sắp DESC.
  - Nếu dòng cuối trang là NULL thì `nextCursor = null`, các hội thoại rỗng còn lại sẽ **không bao giờ được trả về**.
  - Giữa các dòng NULL không có tie-break keyset.
  - Vế `OR ... IS NULL` làm predicate không còn sargable, nên `IX_Conversations_LastMessageAt` (Q4) không seek được.
- **Đề xuất:** dùng một khoá sắp xếp NOT NULL.
  ```sql
  ALTER TABLE chat.Conversations ADD SortAt AS ISNULL(LastMessageAt, CreatedAt) PERSISTED;
  -- keyset: (q.SortAt < @CursorAt OR (q.SortAt = @CursorAt AND q.Id < @CursorId)) ORDER BY q.SortAt DESC, q.Id DESC
  ```
  Index admin và giám sát (F-03, F-04) đổi sang dùng `SortAt`. Cursor mã hoá `SortAt`. Nếu chưa muốn đổi schema thì mã hoá cursor NULL riêng (`ticks=0` → `q.LastMessageAt IS NULL AND q.Id < @CursorId`).
  Cần thêm integration test với hơn `limit` hội thoại rỗng.

#### F-03 · Cao (khi tăng tải) · Hộp thư admin và badge đếm tốn O(toàn hệ thống) mỗi lần gọi
- **Bằng chứng:**
  - `ConversationRepository.cs:98-112` (scope gồm mọi `Type=2` chưa gán hoặc gán cho tôi, **không lọc Status**, và mọi Direct có `AssignedAdmin`).
  - `:81-95` (`SupportUnreadApply`: với từng hội thoại, `TOP 1` tin admin gần nhất quét ngược Messages ⋈ ChatParticipants, rồi `COUNT(*)` các tin sau đó).
  - `:322-355` (badge: tính lại toàn bộ Inbox, cộng thêm `Monitored` quét mọi Direct với NOT EXISTS trên từng dòng).
  - Danh sách sắp theo cột của CTE nên không dùng index để dừng sớm được.
- **Tác động:**
  - Hội thoại Support chưa có admin trả lời buộc quét hết tin của hội thoại đó.
  - Với 100 nghìn hội thoại Support tích luỹ, mỗi lần mở hộp thư hoặc làm mới badge phải đọc hàng triệu dòng tin, giữ S-lock (chưa có RCSI, F-05) và chặn luồng gửi tin.
  - Badge thường được gọi lại sau mỗi sự kiện `adminInboxUpdated`, nên chi phí nhân theo số admin online.
- **Đề xuất (theo thứ tự):**
  1. Giới hạn scope hộp thư: `c.Status <> 2 /*Resolved*/` cho nhánh chưa gán, hoặc tab "Đã xử lý" riêng.
  2. Phi chuẩn hoá chưa đọc của đội hỗ trợ. Thêm cột `Conversations.SupportUnreadCount int NOT NULL DEFAULT 0` (hoặc `LastAdminMessageId bigint NULL`). Cột này tăng nguyên tử khi người dùng gửi tin và về 0 khi admin gửi, cùng chỗ với F-01. `SupportUnreadApply` khi đó còn một phép đọc cột.
  3. Badge đọc từ các filtered index nhỏ:
     ```sql
     CREATE INDEX IX_Conversations_SupportOpen ON chat.Conversations (AssignedAdminParticipantId, SortAt DESC, Id DESC)
       INCLUDE (SupportUnreadCount, Status) WHERE [Type] = 2 AND [Status] <> 2 WITH (ONLINE = ON);
     ```
  4. `Monitored`: thay `NoAdminMember` (join theo từng dòng) bằng điều kiện tương đương trên cột. Theo `Conversation.StartDirect` (`Entities/Conversation.cs:49-70`), Direct có admin khi và chỉ khi `AssignedAdminParticipantId IS NOT NULL`. Cần xác nhận với backend rằng không có đường nào gán admin cho Direct sau khi tạo. Sau đó đếm trên filtered index `WHERE Type = 1 AND AssignedAdminParticipantId IS NULL`, hoặc cache kết quả đếm 30–60 giây.

### Trung bình

#### F-04 · Trung bình · Giám sát dùng index không covering và lọc sau OUTER APPLY
- **Bằng chứng:**
  - `ConversationConfiguration.cs:63-64`: `IX_Conversations_LastMessageAt (LastMessageAt DESC, Id DESC)` không có `Type`, `AssignedAdminParticipantId`, `IsFlagged`.
  - `ConversationRepository.cs:281-314` lọc `Type = 1 AND NOT EXISTS(...)`, còn `Pair`/`Keyword` lọc trên `cp.*` sau APPLY.
- **Tác động:** mỗi dòng phải key lookup và chạy NOT EXISTS. Khi có `pair` hoặc `q`, SQL Server phải quét và áp counterpart cho gần như mọi Direct trước khi lấy TOP.
- **Đề xuất:**
  ```sql
  CREATE INDEX IX_Conversations_Monitor ON chat.Conversations (SortAt DESC, Id DESC)
    INCLUDE (IsFlagged, Status, LastMessageId, LastMessagePreview, ContextType, ContextTitle)
    WHERE [Type] = 1 AND [AssignedAdminParticipantId] IS NULL WITH (ONLINE = ON);
  ```
  Thay index chỉ phục vụ giám sát hiện có. Lọc `pair` nên phi chuẩn hoá thành cột `PairAppTypes tinyint` (ví dụ 12, 23) lúc tạo Direct, vì AppType của participant không đổi.

#### F-05 · Trung bình · Chưa bật READ_COMMITTED_SNAPSHOT
- **Bằng chứng:**
  - Không có `READ_COMMITTED_SNAPSHOT`/`ALLOW_SNAPSHOT_ISOLATION` trong migration, `deploy/` hay `OPERATIONS.md`.
  - `UnitOfWork.ExecuteInTransactionAsync` (`Repositories/IUnitOfWork.cs:30-49`) dùng isolation mặc định.
- **Tác động:**
  - Các đọc Dapper nặng (Q2–Q4) giữ S-lock trên Messages, Conversations và Members, va chạm với luồng ghi nóng ("INSERT tin, UPDATE Conversations, UPDATE Members").
  - Khi tải cao sẽ có blocking và có thể deadlock giữa đọc với ghi.
- **Đề xuất:** bật RCSI một lần, trong cửa sổ bảo trì hoặc bằng migration `suppressTransaction: true`:
  ```sql
  ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
  ```
  Tempdb (version store) cần theo dõi. Lưu ý RCSI **không** sửa F-01. Lost update vẫn xảy ra, có khi còn dễ hơn.

#### F-06 · Trung bình · `CIX_Messages_Conv_Id` không khai báo UNIQUE
- **Bằng chứng:** `MessageConfiguration.cs:48-50` dùng `HasIndex(...).IsClustered()`, không có `.IsUnique()`. `InitialCreate.cs:537-542` tạo index không unique.
- **Tác động:**
  - Optimizer không biết `(ConversationId, Id)` là duy nhất, nên ước lượng các join `lm`/`r` (seek một dòng) kém chính xác hơn.
  - Clustered không unique cần uniquifier khi có trùng. Thực tế không trùng vì Id là identity, nhưng engine không dựa vào điều đó được.
  - Mọi nonclustered index của Messages mang khoá clustered 24 byte.
- **Đề xuất:** migration mới `MakeMessagesClusteredUnique`, chạy trong cửa sổ bảo trì vì phải rebuild bảng lớn nhất. Làm **ngay trước production** khi bảng còn nhỏ.
  ```sql
  CREATE UNIQUE CLUSTERED INDEX CIX_Messages_Conv_Id ON chat.Messages (ConversationId, Id)
    WITH (DROP_EXISTING = ON, ONLINE = ON);  -- ONLINE cần Enterprise/Developer
  ```
  EF: `.IsUnique().IsClustered()`. Có thể cân nhắc thêm `OPTIMIZE_FOR_SEQUENTIAL_KEY = ON` cho `PK_Messages` (khoá identity tăng dần, ghi dồn vào trang cuối).

#### F-07 · Trung bình · Không có ràng buộc chống trùng hội thoại Support và lời chào riêng
- **Bằng chứng:**
  - `Service/Conversations/ConversationOpener.cs:58-66`: chạy `FindOpenSupportAsync` rồi `StartSupport` + `SaveChanges`, không khóa và không unique (`ConversationConfiguration.cs:84-85` chỉ là index thường).
  - `AdminRepository.cs:324-325` (`FindPersonalGreetingAsync`, "tối đa 1") và `CountPersonalTemplatesAsync` (giới hạn số mẫu) đều theo kiểu kiểm tra rồi mới chèn.
- **Tác động:** bấm đúp hoặc retry tạo hai hội thoại hỗ trợ cùng ngữ cảnh. Hộp thư admin sẽ có bản trùng, tin bị chia làm hai.
- **Đề xuất:**
  ```sql
  CREATE UNIQUE INDEX UX_Conversations_OpenSupport ON chat.Conversations (CreatedByParticipantId, ContextType, ContextId)
    WHERE [Type] = 2 AND [Status] <> 3;
  CREATE UNIQUE INDEX UX_MessageTemplates_Greeting_Owner ON chat.MessageTemplates (OwnerParticipantId)
    WHERE [Kind] = 4 AND [OwnerParticipantId] IS NOT NULL;
  ```
  ConversationOpener bắt `UniqueConstraintViolationException` rồi đọc lại, giống nhánh Direct ở `:39`. Unique index vẫn cho đúng một NULL ở `ContextId`, và đó đúng là ngữ nghĩa cần. Thêm FK `MessageTemplates.OwnerParticipantId → ChatParticipants` (hiện không có, `ModerationConfigurations.cs:110`).

#### F-08 · Trung bình · Ghi nóng: mỗi tin cập nhật nhiều index của Conversations và Members
- **Bằng chứng:** `LastMessageAt` là khoá của 4 index (`IX_Conversations_LastMessageAt`, `_Flagged`, `_Support_Assigned`, `_AdminShared`, xem `ConversationConfiguration.cs:63-81`). `IX_Members_Participant` INCLUDE `UnreadCount`/`LastReadMessageId`/`IsArchived` (`ConversationMemberConfiguration.cs:26-28`).
- **Tác động:**
  - Mỗi tin gây: 1 INSERT vào Messages (CIX, PK, UX ClientMsg, IX Sender, cộng FTS change tracking), 2 lần UPDATE Conversations (hai `SaveChangesAsync` trong `SendMessage.cs:136,146`), mỗi lần di chuyển 2–3 dòng index, và UPDATE mọi thành viên kèm NC index của họ.
  - Hai round-trip SaveChanges làm khóa giữ lâu hơn.
- **Đề xuất:**
  - Gộp về một lần UPDATE Conversations sau khi đã có Id tin, như F-01.
  - Bỏ các index trùng chức năng sau khi làm F-03/F-04: gom `IX_Conversations_LastMessageAt` vào `IX_Conversations_Monitor`.
  - Bỏ `IsFlagged` khỏi khoá của `IX_Conversations_Flagged`: filter đã là `IsFlagged = 1`, cột khoá đầu luôn hằng.
  - Bỏ index chưa dùng (F-13).

#### F-09 · Trung bình · Full-Text Index tạo ra nhưng không dùng
- **Bằng chứng:** `InitialCreate.cs:564-582` tạo `FULLTEXT INDEX ON chat.Messages (Content LANGUAGE 0) ... CHANGE_TRACKING = AUTO`. Grep `CONTAINS|FREETEXT` trong `backend/src` không có kết quả.
- **Tác động:** tốn chi phí crawl và catalog trên mọi lần ghi tin, tốn dung lượng và thời gian backup, mà không mang lại lợi ích. Production dùng image `mssql-server-fts` nên index sẽ được tạo thật.
- **Đề xuất:** có hai lựa chọn.
  - Hiện thực tìm tin bằng `CONTAINS(m.Content, @q)`, giới hạn trong các hội thoại của người xem: join `ConversationMembers` trước, rồi `CONTAINSTABLE ... TOP_N_BY_RANK`.
  - Hoặc tạm `ALTER FULLTEXT INDEX ON chat.Messages SET CHANGE_TRACKING OFF` / DROP qua migration mới, và ghi quyết định vào DECISIONS.

#### F-10 · Trung bình · Tìm participant và từ khoá dùng `LIKE '%x%'`
- **Bằng chứng:** `ParticipantRepository.cs:386-391` lọc `DisplayName LIKE @Kw OR PhoneMasked LIKE @Kw OR UserId = @KwExact OR UserName = @KwExact`, rồi `ORDER BY DisplayName`. `ConversationRepository.cs:126-130` lọc `LIKE` trên kết quả APPLY.
- **Tác động:** quét toàn bộ ChatParticipants (không có index trên `UserName`), sort theo tên. Với hàng trăm nghìn tài khoản, khoảng 100–300 ms mỗi lần gõ phím ở màn admin. Đây là giả định, chưa đo.
- **Đề xuất:**
  - Tách vế so khớp tuyệt đối thành `UNION` với seek trên `UX_Participants_User_App` và một index mới `IX_Participants_UserName`.
  - Tìm theo tiền tố (`LIKE @kw + '%'`) cho tên và số điện thoại nếu UX chấp nhận.
  - Hoặc thêm cột `SearchName` (bỏ dấu, chữ thường) có index cộng tìm tiền tố.
  - Debounce phía client tối thiểu 300 ms.

#### F-11 · Trung bình · `/sync` và danh sách nhạy với parameter sniffing
- **Bằng chứng:** `MessageRepository.cs:86-106`: cùng một câu SQL cho `@Since = 0` (toàn lịch sử) và `@Since` gần hiện tại. Q1 dùng chung plan cho người có 5 và người có 5.000 hội thoại.
- **Tác động:** plan được biên dịch cho trường hợp lớn (hash join, sort lớn, memory grant cao) sẽ bị tái dùng cho trường hợp nhỏ và ngược lại.
- **Đề xuất:**
  - Chặn `since` quá cũ ở Service: nếu `since < (MAX(Id) - N)` thì trả `resetRequired` để client tải lại danh sách và trang đầu.
  - Thêm `OPTION (OPTIMIZE FOR (@Since UNKNOWN))` hoặc dùng `OPTION (RECOMPILE)` cho `/sync` vì truy vấn này hiếm.
  - Bật Query Store (`ALTER DATABASE CURRENT SET QUERY_STORE = ON`) để theo dõi plan regression.

#### F-12 · Trung bình · Vận hành: edition, quyền app và Hangfire dùng chung DB
- **Bằng chứng:**
  - `docker-compose.yml:23` đặt `MSSQL_PID: Developer` trong compose dùng cho production. Developer edition không được cấp phép cho production.
  - `:56` mặc định `User Id=${SQL_APP_USER:-sa}`.
  - `Service/DependencyInjection.cs:239-243`: Hangfire `UseSqlServerStorage(connectionString)` cùng database, `PrepareSchemaIfNecessary = true`.
- **Tác động:**
  - Phải đổi edition. Express giới hạn 10 GB mỗi database, không đủ cho Messages ở quy mô triệu tin cộng Hangfire. Standard không tạo index ONLINE được.
  - Login app có quyền DDL.
  - Mỗi tin enqueue một job push (`SendMessage.cs:213`), tức vài INSERT/UPDATE trong bảng Hangfire. Chi phí ghi cho mỗi tin tăng gấp 2–3 lần trên cùng log file.
- **Đề xuất:**
  - Đặt `MSSQL_PID` theo giấy phép thật (Standard hoặc Enterprise) và ghi vào OPERATIONS.
  - Login `chat_app` chỉ có `db_datareader`/`db_datawriter` + `EXECUTE`. Migration chạy bằng login riêng. Hangfire schema tạo sẵn bằng script và đặt `PrepareSchemaIfNecessary = false` ở Production.
  - Khi tải cao, tách Hangfire sang database riêng, hoặc gom push theo lô.

### Thấp

#### F-13 · Thấp · Index chưa có truy vấn dùng (tốn chi phí ghi)
- `IX_Messages_Sender` (`MessageConfiguration.cs:57-59`) chạy trên bảng lớn nhất mà không có truy vấn nào lọc theo người gửi. Nó chỉ có ích nếu sau này xoá participant (FK NoAction).
- `IX_Attachments_Conversation`, `IX_Attachments_Uploader` (`AttachmentConfiguration.cs:49-57`), `IX_UserBlocks_Blocked` (`ModerationConfigurations.cs:29`; Q16 seek PK cả hai chiều), `IX_MessageReports_Reporter`/`_HandledBy`.
- Giữ lại nếu sắp có tính năng "Ảnh và tệp đã gửi" hoặc lịch sử theo tài khoản. Nếu không thì cân nhắc bỏ `IX_Messages_Sender` trước production.

#### F-14 · Thấp · Broadcast keyset theo nhiều AppType
`ParticipantRepository.cs:423-428`: `AppType IN @Types AND Id > @After ORDER BY Id`. Với index `(AppType, Id)` và nhiều giá trị, mỗi batch phải đọc và sort mọi Id lớn hơn `@After`, tổng chi phí gần O(n²/batch). Có hai cách: duyệt từng AppType một (seek có thứ tự và dừng sớm), hoặc duyệt theo PK `Id` với residual `AppType`.

#### F-15 · Thấp · Thiếu CHECK cho nhiều cột enum `tinyint`
CHECK mới có ở `Conversations.Type`, `Messages.Type`, `ChatParticipants.AppType`. Còn thiếu cho `Status` (Conversations, Messages, Participants, Attachments, Reports, Broadcasts), `ContextType`, `MessageTemplates.Kind`, cùng quy tắc `Kind = 3 ⇒ OwnerParticipantId IS NOT NULL`. Nên bổ sung bằng một migration `AddEnumCheckConstraints`, kiểu `CHECK ([Status] BETWEEN 1 AND 3)`, tạo `WITH NOCHECK` rồi `CHECK CONSTRAINT` khi bảng lớn.

#### F-16 · Thấp · Retention và archiving chưa có
- Messages, AdminAuditLogs (`monitor_read` tối đa 1 bản ghi / admin / hội thoại / giờ, `Admin/MonitorReadAudit.cs`) và Attachments `Status=3` tăng mãi.
- Partitioning theo thời gian **không** hợp với clustered `(ConversationId, Id)`. Không cần partition trước khi Messages lên khoảng 100 triệu dòng. Ước lượng thô: khoảng 300 B/tin, nên 10 triệu tin cỡ 3–4 GB cộng index.
- Đề xuất:
  - Chính sách retention cho AdminAuditLogs (ví dụ 12–24 tháng), xoá theo lô `DELETE TOP (5000) ... WHERE CreatedAt < @cut` bằng job Hangfire định kỳ.
  - Lưu trữ hội thoại không hoạt động quá N năm bằng cách chuyển sang bảng `MessagesArchive` theo ConversationId.
  - Lập lịch bảo trì index: `CIX_Messages_Conv_Id` bị page split giữa trang vì tin chèn vào cuối dải của từng hội thoại, cần REORGANIZE/REBUILD ONLINE hằng tuần theo mức phân mảnh. Cập nhật thống kê.

#### F-17 · Thấp · Migration và vận hành
- `InitialCreate.cs:16-28` có `ALTER DATABASE CURRENT COLLATE` trong migration. Trên DB production do DBA tạo sẵn, lệnh này cần độc quyền và sẽ thất bại trong im lặng (chỉ in `PRINT`). Nên kiểm tra collation trong runbook trước khi chạy script.
- Migration sau này trên Messages/Conversations nên dùng `.IsCreatedOnline()` (EF SqlServer) hoặc `migrationBuilder.Sql("CREATE INDEX ... WITH (ONLINE = ON)")`. Cột NOT NULL mới phải có default hằng (metadata-only), backfill theo lô.
- Quy trình script idempotent cộng backup trước khi migrate (`OPERATIONS.md:61-66`) và seed chỉ chạy ở Development (`Program.cs:181`, `DevSeeder.cs:31-41`) đều đúng. Nên thêm bước `dotnet ef migrations has-pending-model-changes` vào CI để bắt lệch model/snapshot.

#### F-18 · Thấp · Kiểu dữ liệu và chi tiết khác
- Collation `Vietnamese_100_CI_AS_SC_UTF8` áp lên cột `nvarchar`. UTF-8 chỉ có tác dụng với `varchar`, nên không giảm dung lượng. Không sai, nhưng các cột ASCII (`PairKey`, `StorageKey`, `ThumbnailKey`, `ContentType`, `Token`, `UserId`) có thể để `varchar`, giảm một nửa kích thước index unique.
- `SqlConnectionFactory` không đặt `Application Name`/`Max Pool Size`. Nên thêm `Application Name=PhongTot.Chat` để theo dõi phiên trên server.
- Danh sách hội thoại sắp theo khoá thay đổi được (`LastMessageAt`), nên khi có tin mới giữa hai lần tải trang, một hội thoại có thể nhảy trang (trùng hoặc sót). Chấp nhận được vì client nhận cập nhật realtime, nhưng nên ghi vào DATA_MODEL.

## 5. Kế hoạch tối ưu

### Làm ngay trước production
1. **F-01**: cập nhật nguyên tử `UnreadCount`/`LastMessage*` và MarkRead (backend cùng dba). Thêm `rowversion` cho Conversations. Viết integration test gửi song song 2 tin.
2. **F-02**: cột `SortAt` persisted, sửa keyset và cursor (cả danh sách và giám sát), cộng test với hội thoại rỗng.
3. **F-06**: `CIX_Messages_Conv_Id` thành UNIQUE CLUSTERED (rẻ khi bảng còn nhỏ).
4. **F-07**: unique filtered cho Support đang mở và lời chào riêng, FK OwnerParticipantId.
5. **F-05**: bật RCSI và Query Store.
6. **F-12**: edition đúng giấy phép, login app tối thiểu quyền, Hangfire schema tạo sẵn.
7. **F-09**: quyết định FTS (dùng hoặc tắt change tracking).

### Khi tăng tải (khoảng hàng chục nghìn hội thoại Support, hàng triệu tin)
1. **F-03**: giới hạn scope hộp thư theo Status, phi chuẩn hoá `SupportUnreadCount`, badge đọc từ filtered index hoặc cache ngắn.
2. **F-04**: filtered index giám sát và cột `PairAppTypes`.
3. **F-08**: gộp UPDATE Conversations, bỏ index trùng hoặc chưa dùng (F-13).
4. **F-10, F-11**: tìm participant theo tiền tố/`SearchName`, chặn `/sync` quá cũ, hint cho plan.
5. Tách Hangfire sang database riêng nếu log ghi tăng mạnh.

### Dài hạn
1. **F-16**: retention cho AdminAuditLogs/Attachments, lưu trữ hội thoại cũ, lịch bảo trì index và thống kê.
2. **F-15**: CHECK cho mọi enum.
3. Theo dõi `sys.dm_db_index_usage_stats` sau 1–2 tháng chạy thật để bỏ index không dùng. Đo lại Q1–Q6 bằng execution plan thật và cập nhật `docs/sql/*.sql`. Phiên này chưa làm được vì MCP `sql-dev` không kết nối.
