# Mô hình dữ liệu — Phòng Tốt Chat (SQL Server)

Chủ sở hữu: **dba-sqlserver**. Nguồn sự thật: `backend/src/PhongTot.Chat.Repository/Context/Configurations/*`
và migration `Persistence/Migrations/*_InitialCreate.cs`. Đặc tả: PROMPT mục 6.

## Quy ước

| Quy ước | Cách làm |
|---|---|
| Schema | `dbo` (kể cả `dbo.__EFMigrationsHistory`) — D-035 |
| Cột chung mọi bảng | `CreatedBy varchar(256)`, `CreatedDate datetime default getdate()`, `UpdatedBy varchar(256)`, `UpdatedDate datetime default getdate()`, `IsDeleted bit default 0` (all NOT NULL; class `AuditableEntity`). Giờ trong DB = giờ máy chủ |
| Collation DB | `Vietnamese_100_CI_AS_SC_UTF8` — `modelBuilder.UseCollation` (EF tạo DB kèm `COLLATE`); DB tạo sẵn khác collation thì migration thử `ALTER DATABASE CURRENT COLLATE` (cần không có kết nối khác, lỗi chỉ PRINT cảnh báo) |
| Chuỗi | `NVARCHAR(n)` (convention `AreUnicode()`) |
| Thời gian | `DATETIME2(3)`, **UTC**. `UtcDateTimeConverter`: ghi đổi Local→UTC, đọc gắn `Kind=Utc`. Dapper: gắn `Kind=Utc` khi ánh xạ; tham số thời gian gửi `DbType.DateTime2` (không dùng `datetime` vì làm tròn 1/300 s → hỏng keyset) |
| Enum | `TINYINT` (enum C# `: byte`) + CHECK cho AppTypeId / Type |
| JSON | `NVARCHAR(MAX)` + `CHECK ([col] IS NULL OR ISJSON([col]) = 1)` (Messages.Payload, AdminAuditLogs.Data) |
| Khóa | `BIGINT IDENTITY`; riêng `Conversations.Id` là `UNIQUEIDENTIFIER` do app sinh (`SequentialGuid`) + `DEFAULT NEWSEQUENTIALID()` cho INSERT tay |
| FK | Không cascade trừ Conversation→Members và Participant→DeviceTokens |

## ERD

```mermaid
erDiagram
    ChatParticipants ||--o{ ConversationMembers : "là thành viên"
    Conversations ||--o{ ConversationMembers : "có"
    Conversations ||--o{ Messages : "chứa"
    ChatParticipants ||--o{ Messages : "gửi (NULL = hệ thống)"
    Conversations ||--o{ Attachments : "có file"
    Messages ||--o{ Attachments : "gắn (NULL = mồ côi)"
    ChatParticipants ||--o{ Attachments : "tải lên"
    ChatParticipants ||--o{ Conversations : "tạo / được gán (admin)"
    ChatParticipants ||--o{ UserBlocks : "chặn / bị chặn"
    Messages ||--o{ MessageReports : "bị báo cáo"
    ChatParticipants ||--o{ MessageReports : "báo cáo / xử lý"
    ChatParticipants ||--o{ DeviceTokens : "thiết bị"
    ChatParticipants ||--o{ Broadcasts : "admin tạo"
    ChatParticipants ||--o{ AdminAuditLogs : "admin thao tác"

    ChatParticipants {
        bigint Id PK
        nvarchar64 UserId "sub/nameid"
        nvarchar100 UserName "unique_name (pfr-api), NULL"
        tinyint AppTypeId "1 Customer 2 Broker 3 Host 4 Admin"
        nvarchar150 DisplayName
        nvarchar500 AvatarUrl
        nvarchar20 PhoneMasked
        tinyint StatusId "1 Active 2 Restricted 3 Banned"
        datetime2 LastSeenAt
        datetime CreatedDate
    }
    Conversations {
        uniqueidentifier Id PK
        tinyint TypeId "1 Direct 2 Support"
        nvarchar120 PairKey "chỉ Direct"
        tinyint ContextTypeId
        nvarchar64 ContextId
        nvarchar200 ContextTitle
        bigint CreatedByParticipantId FK
        bigint AssignedAdminParticipantId FK
        tinyint StatusId "1 Open 2 Resolved 3 Locked"
        bigint LastMessageId
        datetime2 LastMessageAt
        nvarchar200 LastMessagePreview
        bit IsFlagged
        datetime CreatedDate
    }
    ConversationMembers {
        uniqueidentifier ConversationId PK
        bigint ParticipantId PK
        bigint LastReadMessageId
        int UnreadCount
        datetime2 MutedUntil
        bit IsArchived
        datetime2 JoinedAt
    }
    Messages {
        bigint Id PK "NONCLUSTERED"
        uniqueidentifier ConversationId FK
        bigint SenderParticipantId FK
        uniqueidentifier ClientMsgId
        tinyint TypeId
        nvarchar4000 Content "Full-Text"
        nvarcharMAX Payload "ISJSON"
        tinyint StatusId
        nvarchar100 FlagReason
        datetime CreatedDate
    }
    Attachments {
        bigint Id PK
        uniqueidentifier ConversationId FK
        bigint MessageId FK
        bigint UploaderParticipantId FK
        nvarchar400 StorageKey UK
        nvarchar400 ThumbnailKey
        nvarchar100 ContentType
        nvarchar200 OriginalFileName
        bigint SizeBytes
        int Width
        int Height
        int DurationSec
        binary32 Sha256
        tinyint StatusId "1 Pending 2 Attached 3 Deleted"
        datetime CreatedDate
    }
    UserBlocks {
        bigint BlockerParticipantId PK
        bigint BlockedParticipantId PK
        datetime CreatedDate
    }
    MessageReports {
        bigint Id PK
        bigint MessageId FK
        bigint ReporterParticipantId FK
        tinyint Reason
        nvarchar500 Note
        tinyint StatusId
        bigint HandledByParticipantId FK
        datetime CreatedDate
        datetime2 HandledAt
    }
    DeviceTokens {
        bigint Id PK
        bigint ParticipantId FK
        tinyint Platform
        nvarchar400 Token UK
        nvarchar50 AppVersion
        datetime2 LastSeenAt
    }
    MessageTemplates {
        int Id PK
        nvarchar100 Title
        nvarchar2000 Body
        tinyint TargetAppTypeId
        bit IsActive
        int SortOrder
    }
    Broadcasts {
        bigint Id PK
        nvarchar200 Title
        nvarchar2000 Body
        nvarchar50 TargetAppTypeIds "1,2,3"
        datetime2 ScheduledAt
        tinyint StatusId
        bigint CreatedByAdmin FK
        int SentCount
    }
    AdminAuditLogs {
        bigint Id PK
        bigint AdminParticipantId FK
        nvarchar50 Action
        nvarchar50 TargetType
        nvarchar64 TargetId
        nvarcharMAX Data "ISJSON"
        datetime CreatedDate
    }
```

Ngoài đặc tả 6.1: `ChatParticipants.UserName NVARCHAR(100) NULL` (quyết định Tech Lead vòng 1, mục 5 — để gọi
`/User/GetProfile?userName=`), `Attachments.OriginalFileName NVARCHAR(200) NULL`, các CHECK constraint.

## Index và lý do

| Bảng | Index | Định nghĩa | Phục vụ |
|---|---|---|---|
| ChatParticipants | `UX_Participants_User_App` | UNIQUE (UserId, AppTypeId) | Ánh xạ JWT → participant; chống tạo trùng khi 2 request đồng thời |
| ChatParticipants | `IX_Participants_AppType` | (AppTypeId, Id) INCLUDE (DisplayName, StatusId) | Tìm người nhận theo loại; broadcast keyset `Id > @After` |
| Conversations | `PK_Conversations` | CLUSTERED (Id) — GUID tuần tự | Id tăng dần → không phân mảnh page split |
| Conversations | `UX_Conversations_PairKey` | UNIQUE (PairKey) WHERE PairKey IS NOT NULL | Một cặp + một ngữ cảnh = một hội thoại 1-1; Support (NULL) không đụng |
| Conversations | `IX_Conversations_LastMessageAt` | (LastMessageAt DESC, Id DESC) | Giám sát toàn hệ thống, keyset `(LastMessageAt, Id)` |
| Conversations | `IX_Conversations_Flagged` | (IsFlagged, LastMessageAt DESC, Id DESC) WHERE IsFlagged = 1 | Tab "Bị gắn cờ"; index nhỏ vì ít hàng |
| Conversations | `IX_Conversations_Support_Assigned` | (AssignedAdminParticipantId, LastMessageAt DESC, Id DESC) WHERE Type = 2 | Hộp thư admin: Support chưa gán / gán cho tôi |
| Conversations | `IX_Conversations_CreatedBy` | (CreatedByParticipantId, Type, ContextTypeId) | `FindOpenSupportConversationAsync`; index FK |
| ConversationMembers | `PK_ConversationMembers` | CLUSTERED (ConversationId, ParticipantId) | Tải thành viên của 1 hội thoại |
| ConversationMembers | `IX_Members_Participant` | (ParticipantId) INCLUDE (ConversationId, UnreadCount, LastReadMessageId, IsArchived) | Danh sách "của tôi", tổng chưa đọc, `/sync` — covering, không key lookup |
| Messages | `PK_Messages` | **NONCLUSTERED** (Id) | Tìm tin theo Id (báo cáo, ẩn, realtime); KEY INDEX của Full-Text |
| Messages | `CIX_Messages_Conv_Id` | **CLUSTERED** (ConversationId, Id) | Trang 30 tin = 1 range scan liên tục; `/sync` seek theo từng hội thoại |
| Messages | `UX_Messages_Conv_ClientMsg` | UNIQUE (ConversationId, ClientMsgId) | Idempotent gửi lại (2601 → `UniqueConstraintViolationException`) |
| Messages | `IX_Messages_Sender` | (SenderParticipantId) WHERE NOT NULL | Admin xem tin của một tài khoản; index FK |
| Messages | Full-Text | `Content` LANGUAGE 0, catalog `ChatFullTextCatalog`, CHANGE_TRACKING AUTO | Tìm nội dung tin — chỉ tạo nếu `FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1` |
| Attachments | `UX_Attachments_StorageKey` | UNIQUE (StorageKey) | `/files/{key}` |
| Attachments | `UX_Attachments_ThumbnailKey` | UNIQUE (ThumbnailKey) WHERE NOT NULL | `/files/{thumbKey}` |
| Attachments | `IX_Attachments_Conversation` | (ConversationId, Id DESC) | "Ảnh và tệp đã gửi" |
| Attachments | `IX_Attachments_Pending` | (CreatedDate) WHERE StatusId = 1 | Job dọn file mồ côi > 24h |
| Attachments | `IX_Attachments_Message`, `IX_Attachments_Uploader` | FK | |
| UserBlocks | PK (Blocker, Blocked) + `IX_UserBlocks_Blocked` (Blocked, Blocker) | | `IsBlockedEitherWay` = 2 seek |
| MessageReports | `UX_MessageReports_Message_Reporter` | UNIQUE (MessageId, Reporter) | Một người báo cáo một tin một lần |
| MessageReports | `IX_MessageReports_Open` | (StatusId, CreatedDate) WHERE StatusId = 1 | Hàng đợi báo cáo |
| DeviceTokens | `UX_DeviceTokens_Token` UNIQUE, `IX_DeviceTokens_Participant` INCLUDE (Token) | | Đăng ký token, gửi push |
| Broadcasts | `IX_Broadcasts_Status_ScheduledAt` | | Job quét broadcast đến hạn |
| AdminAuditLogs | `IX_AdminAuditLogs_Admin` (Admin, CreatedDate), `IX_AdminAuditLogs_Target` (TargetType, TargetId, CreatedDate) | | Tra nhật ký theo người / đối tượng |

**Vì sao Messages clustered theo (ConversationId, Id)?** Mọi truy vấn nóng (mở hội thoại, cuộn lên, sync) đều lọc
theo một hội thoại; dữ liệu một hội thoại nằm liền trang → ít I/O. Đổi lại INSERT rải nhiều điểm (mỗi hội thoại một
"đuôi"), chấp nhận được vì mỗi hội thoại chỉ ghi tuần tự ở cuối. `PK_Messages` nonclustered giữ tra theo Id rẻ.

## Phía đọc (Dapper — `ReadDb/DapperReadDb.cs`)

- Mọi truy vấn có tham số; chỉ ghép **đoạn SQL hằng** theo cờ (filter/cursor), không bao giờ ghép giá trị người dùng.
  LIKE escape `\ % _ [` với `ESCAPE '\'`.
- Phân trang keyset, **không OFFSET**: hội thoại `(LastMessageAt DESC, Id DESC)`, tin `Id < @Before ORDER BY Id DESC`,
  broadcast `Id > @After`.
- Không N+1: danh sách hội thoại 1 truy vấn (OUTER APPLY lấy tối đa 2 "người bên kia" bằng ROW_NUMBER + pivot).
- Góc nhìn người xem:
  - Người dùng: hội thoại Support hoặc người bên kia là Admin → `Counterpart = "Phòng Tốt Hỗ trợ"` (participantId 0).
  - Admin (thành viên / Support): Counterpart = người dùng thật (ưu tiên thành viên không phải admin).
  - Admin giám sát (không là thành viên): `Counterpart` = bên có AppTypeId nhỏ hơn, `SecondParty` = bên còn lại
    → lọc cặp `Pair = "1-2"` (Customer↔Broker), `"2-3"` (Broker↔Host).
  - Hộp thư admin = hội thoại admin là thành viên (không lưu trữ) ∪ Support chưa gán/gán cho mình. Support mà admin
    chưa là thành viên: `UnreadCount` = số tin của người hỏi sau lần trả lời gần nhất của đội hỗ trợ.
  - `LastMessageIsMine` = người gửi tin cuối là chính người xem.
- MessageDto: người gửi là Admin → `SenderDisplayName = "Phòng Tốt Hỗ trợ"`, `SenderStaffName = tên nhân viên`;
  `FlagReason` chỉ trả khi `includeModeration`.
- Giám sát = mọi hội thoại Direct không có thành viên Admin. Truy vấn mẫu + nhận xét plan: `docs/sql/read-queries.sql`.

## Dữ liệu mẫu (Development) — `Persistence/Seed/DevSeeder.cs`

Gọi: `await app.Services.InitializeChatDatabaseAsync(seedDevData: app.Environment.IsDevelopment(), ct)` (migrate + seed).
Idempotent (đã có `UserId LIKE 'seed-%'` thì bỏ qua). Dùng UserId + AppTypeId dưới đây với `/dev/token`.

| UserId | UserName | AppTypeId | Tên hiển thị | SĐT (che) |
|---|---|---|---|---|
| `seed-broker-tuan` | tuan.broker | 2 Broker | Nguyễn Minh Tuấn | 091•••• 678 |
| `seed-broker-thuha` | thuha.broker | 2 Broker | Trần Thu Hà | 098•••• 321 |
| `seed-broker-nam` | nam.broker | 2 Broker | Lê Văn Nam | 090•••• 222 |
| `seed-quocbao` | quocbao | 2 Broker **và** 3 Host (1 tài khoản, 2 participant) | Phạm Quốc Bảo | 086•••• 431 |
| `seed-customer-hoanganh` | hoanganh | 1 Customer | Hoàng Anh | 097•••• 111 |
| `seed-customer-ngocmai` | ngocmai | 1 Customer | Ngọc Mai | 096•••• 222 |
| `seed-customer-duchuy` | duchuy | 1 Customer | Đức Huy | 035•••• 333 |
| `seed-host-lan` | lan.host | 3 Host | Nguyễn Thị Lan ("Chị Lan") | 090•••• 812 |
| `seed-host-thanhthu` | thanhthu.host | 3 Host | Vũ Thanh Thu (chỉ có trong "Nhắn tin mới") | 094•••• 270 |
| `seed-admin-thuha` | thuha.admin | 4 Admin | Thu Hà (hiển thị "Phòng Tốt Hỗ trợ") | — |

Hội thoại: hộp thư Hoàng Anh (Main/WebChat: Tuấn 2 chưa đọc, Hỗ trợ "Ưu đãi tải app" 1 chưa đọc, Thu Hà, Lê Văn Nam,
Phạm Quốc Bảo), Tuấn ↔ Chị Lan (MobileHost, có video 0:42, **tin bị gắn cờ "Vậy em chuyển khoản tiền cọc trực tiếp cho
chị nhé…"**), hộp thư admin Thu Hà (AdminChat: Chị Lan + phiếu cọc 3.500.000đ "waiting_host", Hoàng Anh, Tuấn, Ngọc Mai
Support chưa gán 2 chưa đọc, Phạm Quốc Bảo chủ nhà, Trần Thu Hà), thêm 2 hội thoại bị gắn cờ (Đức Huy↔Lê Văn Nam,
Ngọc Mai↔Phạm Quốc Bảo) → "Bị gắn cờ · 3". 3 MessageTemplate: "Nhắc đặt cọc qua app", "Yêu cầu xác minh giấy tờ",
"Cập nhật chính sách". Context Id dùng chuỗi giả (`suha-phu-my-p402`, `bp-home-my-dinh`…).

Sai khác có chủ ý so với mockup (mockup mâu thuẫn nhau / không có nhóm):
- MobileHost là nhóm 3 người → seed thành 1-1 Môi giới↔Chủ nhà; câu của khách được Tuấn chuyển lời.
- Main ghi tin cuối với Tuấn là "Chiều nay 17h30 anh qua xem được nhé" (2 chưa đọc) còn màn chat kết thúc bằng
  "Ok em, 17h30 anh qua nhé" → seed theo Main (tin của khách đặt trước thẻ lịch hẹn).
- Hội thoại admin↔Hoàng Anh (16:57, AdminChat) đứng đầu danh sách của khách, trên Tuấn (16:40).
- Preview tin ảnh là "[Ảnh]" (domain `BuildPreview`), mockup ghi "[Ảnh] 3 ảnh".
- "Hôm nay" = ngày VN hiện tại nếu seed sau 17:05 giờ VN, ngược lại lùi một ngày (không sinh tin ở tương lai).
- File đính kèm seed chỉ có bản ghi, không có file vật lý → tải về 404.

## Vận hành

- Migration: `cd backend && dotnet tool restore && dotnet dotnet-ef migrations add <Tên> --project src/PhongTot.Chat.Repository --startup-project src/PhongTot.Chat.Api --output-dir Context/Migrations`
  (máy chỉ có runtime .NET 10: đặt `DOTNET_ROLL_FORWARD=Major`). Factory design-time đọc `ConnectionStrings__ChatDb`.
- Full-Text không chạy trong transaction → migration dùng `suppressTransaction: true`. LocalDB/Express thường không có FTS → bỏ qua, chạy lại script trong migration sau khi cài.
- Sao lưu: `docs/sql/backup.sql` (FULL hằng ngày + LOG 15 phút, recovery FULL).
