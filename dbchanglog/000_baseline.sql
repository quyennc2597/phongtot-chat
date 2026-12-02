-- =====================================================================================================================
-- Phòng Tốt Chat — 000_baseline.sql: TẠO MỚI toàn bộ schema (database trống). Ngày 02/12/2026.
-- Quy trình thay đổi DB (D-039): KHÔNG dùng EF migrations. Mỗi thay đổi = 1 file SQL đánh số kế tiếp trong dbchanglog/
--   (vd 001_Messages_Add_X.sql), DBA chạy tay theo thứ tự; đồng thời sửa entity / EntityMaps trong Core/Hdy.Core.Domain.
-- Chạy: sqlcmd -S <server> -d PhongTotChat -i dbchanglog/000_baseline.sql -b
-- Database cần collation Vietnamese_100_CI_AS_SC_UTF8 (CREATE DATABASE PhongTotChat COLLATE Vietnamese_100_CI_AS_SC_UTF8).
-- Bảng Hangfire (schema hangfire) do Hangfire tự tạo khi app khởi động.
-- =====================================================================================================================

CREATE TABLE [dbo].[ChatParticipants] (
    [Id] bigint NOT NULL IDENTITY,
    [UserId] nvarchar(64) NOT NULL,
    [UserName] nvarchar(100) NULL,
    [AppTypeId] tinyint NOT NULL,
    [DisplayName] nvarchar(150) NOT NULL,
    [AvatarUrl] nvarchar(500) NULL,
    [PhoneMasked] nvarchar(20) NULL,
    [StatusId] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
    [LastSeenAt] datetime2(3) NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_ChatParticipants] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ChatParticipants_AppType] CHECK ([AppTypeId] BETWEEN 1 AND 4)
);
GO


CREATE TABLE [dbo].[MessageTemplates] (
    [Id] int NOT NULL IDENTITY,
    [Title] nvarchar(100) NOT NULL,
    [Body] nvarchar(2000) NOT NULL,
    [TargetAppTypeId] tinyint NULL,
    [IsActive] bit NOT NULL,
    [SortOrder] int NOT NULL DEFAULT 0,
    [TypeId] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
    [OwnerParticipantId] bigint NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_MessageTemplates] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [dbo].[AdminAuditLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [AdminParticipantId] bigint NOT NULL,
    [Action] nvarchar(50) NOT NULL,
    [TargetType] nvarchar(50) NOT NULL,
    [TargetId] nvarchar(64) NOT NULL,
    [Data] nvarchar(max) NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_AdminAuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_AdminAuditLogs_Data_IsJson] CHECK ([Data] IS NULL OR ISJSON([Data]) = 1),
    CONSTRAINT [FK_AdminAuditLogs_Admin] FOREIGN KEY ([AdminParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[Broadcasts] (
    [Id] bigint NOT NULL IDENTITY,
    [Title] nvarchar(200) NOT NULL,
    [Body] nvarchar(2000) NOT NULL,
    [TargetAppTypeIds] nvarchar(50) NOT NULL,
    [ScheduledAt] datetime2(3) NOT NULL,
    [StatusId] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
    [CreatedByAdmin] bigint NOT NULL,
    [SentCount] int NOT NULL DEFAULT 0,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_Broadcasts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Broadcasts_CreatedByAdmin] FOREIGN KEY ([CreatedByAdmin]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[Conversations] (
    [Id] uniqueidentifier NOT NULL DEFAULT (NEWSEQUENTIALID()),
    [TypeId] tinyint NOT NULL,
    [PairKey] nvarchar(120) NULL,
    [ContextTypeId] tinyint NOT NULL DEFAULT CAST(0 AS tinyint),
    [ContextId] nvarchar(64) NULL,
    [ContextTitle] nvarchar(200) NULL,
    [CreatedByParticipantId] bigint NOT NULL,
    [AssignedAdminParticipantId] bigint NULL,
    [StatusId] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
    [LastMessageId] bigint NULL,
    [LastMessageAt] datetime2(3) NULL,
    [LastMessagePreview] nvarchar(200) NULL,
    [IsFlagged] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_Conversations] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Conversations_PairKey] CHECK (([TypeId] = 1 AND [PairKey] IS NOT NULL) OR ([TypeId] = 2 AND [PairKey] IS NULL)),
    CONSTRAINT [CK_Conversations_Type] CHECK ([TypeId] IN (1, 2)),
    CONSTRAINT [FK_Conversations_AssignedAdmin] FOREIGN KEY ([AssignedAdminParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id]),
    CONSTRAINT [FK_Conversations_CreatedBy] FOREIGN KEY ([CreatedByParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[DeviceTokens] (
    [Id] bigint NOT NULL IDENTITY,
    [ParticipantId] bigint NOT NULL,
    [Platform] tinyint NOT NULL,
    [Token] nvarchar(400) NOT NULL,
    [AppVersion] nvarchar(50) NULL,
    [LastSeenAt] datetime2(3) NOT NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_DeviceTokens] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DeviceTokens_Participants] FOREIGN KEY ([ParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [dbo].[UserBlocks] (
    [BlockerParticipantId] bigint NOT NULL,
    [BlockedParticipantId] bigint NOT NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_UserBlocks] PRIMARY KEY ([BlockerParticipantId], [BlockedParticipantId]),
    CONSTRAINT [CK_UserBlocks_NotSelf] CHECK ([BlockerParticipantId] <> [BlockedParticipantId]),
    CONSTRAINT [FK_UserBlocks_Blocked] FOREIGN KEY ([BlockedParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id]),
    CONSTRAINT [FK_UserBlocks_Blocker] FOREIGN KEY ([BlockerParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[ConversationMembers] (
    [ConversationId] uniqueidentifier NOT NULL,
    [ParticipantId] bigint NOT NULL,
    [LastReadMessageId] bigint NOT NULL DEFAULT CAST(0 AS bigint),
    [UnreadCount] int NOT NULL DEFAULT 0,
    [MutedUntil] datetime2(3) NULL,
    [IsArchived] bit NOT NULL DEFAULT CAST(0 AS bit),
    [JoinedAt] datetime2(3) NOT NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_ConversationMembers] PRIMARY KEY ([ConversationId], [ParticipantId]),
    CONSTRAINT [FK_ConversationMembers_Conversations] FOREIGN KEY ([ConversationId]) REFERENCES [dbo].[Conversations] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ConversationMembers_Participants] FOREIGN KEY ([ParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[Messages] (
    [Id] bigint NOT NULL IDENTITY,
    [ConversationId] uniqueidentifier NOT NULL,
    [SenderParticipantId] bigint NULL,
    [ClientMsgId] uniqueidentifier NOT NULL,
    [TypeId] tinyint NOT NULL,
    [Content] nvarchar(4000) NULL,
    [Payload] nvarchar(max) NULL,
    [StatusId] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
    [FlagReason] nvarchar(100) NULL,
    [ReplyToMessageId] bigint NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_Messages] PRIMARY KEY NONCLUSTERED ([Id]),
    CONSTRAINT [CK_Messages_Payload_IsJson] CHECK ([Payload] IS NULL OR ISJSON([Payload]) = 1),
    CONSTRAINT [CK_Messages_Type] CHECK ([TypeId] BETWEEN 1 AND 9),
    CONSTRAINT [FK_Messages_Conversations] FOREIGN KEY ([ConversationId]) REFERENCES [dbo].[Conversations] ([Id]),
    CONSTRAINT [FK_Messages_Sender] FOREIGN KEY ([SenderParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[Attachments] (
    [Id] bigint NOT NULL IDENTITY,
    [ConversationId] uniqueidentifier NOT NULL,
    [MessageId] bigint NULL,
    [UploaderParticipantId] bigint NOT NULL,
    [StorageKey] nvarchar(400) NOT NULL,
    [ThumbnailKey] nvarchar(400) NULL,
    [ContentType] nvarchar(100) NOT NULL,
    [OriginalFileName] nvarchar(200) NULL,
    [SizeBytes] bigint NOT NULL,
    [Width] int NULL,
    [Height] int NULL,
    [DurationSec] int NULL,
    [Sha256] binary(32) NOT NULL,
    [StatusId] tinyint NOT NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_Attachments] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Attachments_SizeBytes] CHECK ([SizeBytes] >= 0),
    CONSTRAINT [FK_Attachments_Conversations] FOREIGN KEY ([ConversationId]) REFERENCES [dbo].[Conversations] ([Id]),
    CONSTRAINT [FK_Attachments_Messages] FOREIGN KEY ([MessageId]) REFERENCES [dbo].[Messages] ([Id]),
    CONSTRAINT [FK_Attachments_Uploader] FOREIGN KEY ([UploaderParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE TABLE [dbo].[MessageReports] (
    [Id] bigint NOT NULL IDENTITY,
    [MessageId] bigint NOT NULL,
    [ReporterParticipantId] bigint NOT NULL,
    [Reason] tinyint NOT NULL,
    [Note] nvarchar(500) NULL,
    [StatusId] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
    [HandledByParticipantId] bigint NULL,
    [HandledAt] datetime2(3) NULL,
    [CreatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [CreatedDate] datetime NOT NULL DEFAULT (getdate()),
    [UpdatedBy] varchar(256) NOT NULL DEFAULT 'system',
    [UpdatedDate] datetime NOT NULL DEFAULT (getdate()),
    [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
    CONSTRAINT [PK_MessageReports] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MessageReports_HandledBy] FOREIGN KEY ([HandledByParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id]),
    CONSTRAINT [FK_MessageReports_Messages] FOREIGN KEY ([MessageId]) REFERENCES [dbo].[Messages] ([Id]),
    CONSTRAINT [FK_MessageReports_Reporter] FOREIGN KEY ([ReporterParticipantId]) REFERENCES [dbo].[ChatParticipants] ([Id])
);
GO


CREATE INDEX [IX_AdminAuditLogs_Admin] ON [dbo].[AdminAuditLogs] ([AdminParticipantId], [CreatedDate]);
GO


CREATE INDEX [IX_AdminAuditLogs_Target] ON [dbo].[AdminAuditLogs] ([TargetType], [TargetId], [CreatedDate]);
GO


CREATE INDEX [IX_Attachments_Conversation] ON [dbo].[Attachments] ([ConversationId], [Id] DESC);
GO


CREATE INDEX [IX_Attachments_Message] ON [dbo].[Attachments] ([MessageId]) WHERE [MessageId] IS NOT NULL;
GO


CREATE INDEX [IX_Attachments_Pending] ON [dbo].[Attachments] ([CreatedDate]) WHERE [StatusId] = 1;
GO


CREATE INDEX [IX_Attachments_Uploader] ON [dbo].[Attachments] ([UploaderParticipantId]);
GO


CREATE UNIQUE INDEX [UX_Attachments_StorageKey] ON [dbo].[Attachments] ([StorageKey]);
GO


CREATE UNIQUE INDEX [UX_Attachments_ThumbnailKey] ON [dbo].[Attachments] ([ThumbnailKey]) WHERE [ThumbnailKey] IS NOT NULL;
GO


CREATE INDEX [IX_Broadcasts_CreatedByAdmin] ON [dbo].[Broadcasts] ([CreatedByAdmin]);
GO


CREATE INDEX [IX_Broadcasts_Status_ScheduledAt] ON [dbo].[Broadcasts] ([StatusId], [ScheduledAt]);
GO


CREATE INDEX [IX_Participants_AppType] ON [dbo].[ChatParticipants] ([AppTypeId], [Id]) INCLUDE ([DisplayName], [StatusId]);
GO


CREATE UNIQUE INDEX [UX_Participants_User_App] ON [dbo].[ChatParticipants] ([UserId], [AppTypeId]);
GO


CREATE INDEX [IX_Members_Participant] ON [dbo].[ConversationMembers] ([ParticipantId]) INCLUDE ([ConversationId], [UnreadCount], [LastReadMessageId], [IsArchived]);
GO


CREATE INDEX [IX_Conversations_AdminShared] ON [dbo].[Conversations] ([LastMessageAt] DESC, [Id] DESC) WHERE [TypeId] = 1 AND [AssignedAdminParticipantId] IS NOT NULL;
GO


CREATE INDEX [IX_Conversations_CreatedBy] ON [dbo].[Conversations] ([CreatedByParticipantId], [TypeId], [ContextTypeId]);
GO


CREATE INDEX [IX_Conversations_CreatedDate] ON [dbo].[Conversations] ([CreatedDate]) INCLUDE ([TypeId], [StatusId]);
GO


CREATE INDEX [IX_Conversations_Flagged] ON [dbo].[Conversations] ([IsFlagged], [LastMessageAt] DESC, [Id] DESC) WHERE [IsFlagged] = 1;
GO


CREATE INDEX [IX_Conversations_LastMessageAt] ON [dbo].[Conversations] ([LastMessageAt] DESC, [Id] DESC);
GO


CREATE INDEX [IX_Conversations_Support_Assigned] ON [dbo].[Conversations] ([AssignedAdminParticipantId], [LastMessageAt] DESC, [Id] DESC) WHERE [TypeId] = 2;
GO


CREATE UNIQUE INDEX [UX_Conversations_PairKey] ON [dbo].[Conversations] ([PairKey]) WHERE [PairKey] IS NOT NULL;
GO


CREATE INDEX [IX_DeviceTokens_Participant] ON [dbo].[DeviceTokens] ([ParticipantId]) INCLUDE ([Token]);
GO


CREATE UNIQUE INDEX [UX_DeviceTokens_Token] ON [dbo].[DeviceTokens] ([Token]) WHERE [IsDeleted] = 0;
GO


CREATE INDEX [IX_MessageReports_HandledBy] ON [dbo].[MessageReports] ([HandledByParticipantId]) WHERE [HandledByParticipantId] IS NOT NULL;
GO


CREATE INDEX [IX_MessageReports_Open] ON [dbo].[MessageReports] ([StatusId], [CreatedDate]) WHERE [StatusId] = 1;
GO


CREATE INDEX [IX_MessageReports_Reporter] ON [dbo].[MessageReports] ([ReporterParticipantId]);
GO


CREATE UNIQUE INDEX [UX_MessageReports_Message_Reporter] ON [dbo].[MessageReports] ([MessageId], [ReporterParticipantId]);
GO


CREATE CLUSTERED INDEX [CIX_Messages_Conv_Id] ON [dbo].[Messages] ([ConversationId], [Id]);
GO


CREATE INDEX [IX_Messages_CreatedDate] ON [dbo].[Messages] ([CreatedDate]) INCLUDE ([ConversationId], [SenderParticipantId], [TypeId], [StatusId], [IsDeleted]);
GO


CREATE INDEX [IX_Messages_Sender] ON [dbo].[Messages] ([SenderParticipantId]) WHERE [SenderParticipantId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [UX_Messages_Conv_ClientMsg] ON [dbo].[Messages] ([ConversationId], [ClientMsgId]);
GO


CREATE INDEX [IX_MessageTemplates_Kind_Owner] ON [dbo].[MessageTemplates] ([TypeId], [OwnerParticipantId]);
GO


CREATE INDEX [IX_UserBlocks_Blocked] ON [dbo].[UserBlocks] ([BlockedParticipantId], [BlockerParticipantId]);
GO
GO

-- Diễn giải giá trị các cột mã (StatusId, TypeId, …) — xem trong SSMS / DataGrip.
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'AdminAuditLogs', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Attachments', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Trạng thái tệp: 1 = Chờ gắn vào tin (quá 24h bị dọn), 2 = Đã gắn vào tin, 3 = Đã xoá', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Attachments', @level2type = N'COLUMN', @level2name = N'StatusId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Broadcasts', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Trạng thái thông báo: 1 = Đã lên lịch, 2 = Đang gửi, 3 = Đã gửi, 4 = Lỗi', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Broadcasts', @level2type = N'COLUMN', @level2name = N'StatusId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Danh sách vai trò nhận, dạng "1,2,3": 1 = Khách hàng, 2 = Môi giới, 3 = Chủ nhà', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Broadcasts', @level2type = N'COLUMN', @level2name = N'TargetAppTypeIds';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'ConversationMembers', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Ngữ cảnh hội thoại: 0 = Không có, 1 = Phòng, 2 = Toà nhà, 3 = Lịch hẹn, 4 = Đặt cọc (ContextId = mã tương ứng)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Conversations', @level2type = N'COLUMN', @level2name = N'ContextTypeId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Conversations', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Trạng thái: 1 = Đang mở, 2 = Đã xử lý xong, 3 = Đã khoá', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Conversations', @level2type = N'COLUMN', @level2name = N'StatusId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Loại hội thoại: 1 = Nhắn 1-1 (Direct), 2 = Hỗ trợ - nhắn tới Phòng Tốt Hỗ trợ (Support)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Conversations', @level2type = N'COLUMN', @level2name = N'TypeId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Vai trò: 1 = Khách hàng, 2 = Môi giới, 3 = Chủ nhà, 4 = Admin (Phòng Tốt Hỗ trợ)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'ChatParticipants', @level2type = N'COLUMN', @level2name = N'AppTypeId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'ChatParticipants', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Trạng thái: 1 = Hoạt động, 2 = Bị hạn chế nhắn tin, 3 = Bị khoá', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'ChatParticipants', @level2type = N'COLUMN', @level2name = N'StatusId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang nhận thông báo, 1 = Đã gỡ thiết bị', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'DeviceTokens', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Nền tảng thiết bị: 1 = iOS, 2 = Android, 3 = Web', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'DeviceTokens', @level2type = N'COLUMN', @level2name = N'Platform';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá (xoá mềm)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'MessageReports', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Lý do báo cáo: 1 = Spam, 2 = Lăng mạ / quấy rối, 3 = Lừa đảo, 4 = Đòi thanh toán ngoài nền tảng, 5 = Khác', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'MessageReports', @level2type = N'COLUMN', @level2name = N'Reason';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Trạng thái báo cáo: 1 = Chờ xử lý, 2 = Đã xử lý (chấp nhận), 3 = Từ chối', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'MessageReports', @level2type = N'COLUMN', @level2name = N'StatusId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Bình thường, 1 = Người gửi đã thu hồi', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Messages', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Trạng thái: 1 = Đã gửi (hiển thị), 2 = Admin ẩn, 3 = Người gửi thu hồi (IsDeleted = 1)', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Messages', @level2type = N'COLUMN', @level2name = N'StatusId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Loại tin: 1 = Văn bản, 2 = Ảnh, 3 = Video, 4 = Tệp, 5 = Vị trí, 6 = Thẻ phòng, 7 = Lịch hẹn, 8 = Phiếu đặt cọc, 9 = Tin hệ thống', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Messages', @level2type = N'COLUMN', @level2name = N'TypeId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang dùng, 1 = Đã xoá', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'MessageTemplates', @level2type = N'COLUMN', @level2name = N'IsDeleted';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Vai trò áp dụng: NULL = mọi vai trò, 1 = Khách hàng, 2 = Môi giới, 3 = Chủ nhà, 4 = Admin', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'MessageTemplates', @level2type = N'COLUMN', @level2name = N'TargetAppTypeId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'Loại mẫu tin: 1 = Mẫu tin admin, 2 = Câu hỏi gợi ý, 3 = Mẫu tin cá nhân (môi giới / chủ nhà), 4 = Lời chào', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'MessageTemplates', @level2type = N'COLUMN', @level2name = N'TypeId';
EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'0 = Đang chặn, 1 = Đã bỏ chặn', @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'UserBlocks', @level2type = N'COLUMN', @level2name = N'IsDeleted';
GO
