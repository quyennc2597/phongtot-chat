using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhongTot.Chat.Repository.Context.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Collation DB (PROMPT mục 6). EF tạo DB mới đã kèm COLLATE từ model; DB do DBA tạo sẵn
            // khác collation thì thử đổi (cần không có kết nối khác) — lỗi chỉ cảnh báo, xem docs/DATA_MODEL.md.
            migrationBuilder.Sql(
                """
                IF CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'Collation')) <> N'Vietnamese_100_CI_AS_SC_UTF8'
                BEGIN
                    BEGIN TRY
                        EXEC(N'ALTER DATABASE CURRENT COLLATE Vietnamese_100_CI_AS_SC_UTF8');
                    END TRY
                    BEGIN CATCH
                        PRINT N'CẢNH BÁO: không đổi được collation database: ' + ERROR_MESSAGE();
                    END CATCH
                END
                """,
                suppressTransaction: true);

            migrationBuilder.EnsureSchema(
                name: "chat");

            migrationBuilder.CreateTable(
                name: "ChatParticipants",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AppType = table.Column<byte>(type: "tinyint", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AvatarUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PhoneMasked = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)1),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatParticipants", x => x.Id);
                    table.CheckConstraint("CK_ChatParticipants_AppType", "[AppType] BETWEEN 1 AND 4");
                });

            migrationBuilder.CreateTable(
                name: "MessageTemplates",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TargetAppType = table.Column<byte>(type: "tinyint", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdminAuditLogs",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TargetType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TargetId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Data = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAuditLogs", x => x.Id);
                    table.CheckConstraint("CK_AdminAuditLogs_Data_IsJson", "[Data] IS NULL OR ISJSON([Data]) = 1");
                    table.ForeignKey(
                        name: "FK_AdminAuditLogs_Admin",
                        column: x => x.AdminParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Broadcasts",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TargetAppTypes = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ScheduledAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)1),
                    CreatedByAdmin = table.Column<long>(type: "bigint", nullable: false),
                    SentCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Broadcasts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Broadcasts_CreatedByAdmin",
                        column: x => x.CreatedByAdmin,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Conversations",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    PairKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ContextType = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    ContextId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ContextTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedByParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    AssignedAdminParticipantId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)1),
                    LastMessageId = table.Column<long>(type: "bigint", nullable: true),
                    LastMessageAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    LastMessagePreview = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsFlagged = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conversations", x => x.Id);
                    table.CheckConstraint("CK_Conversations_PairKey", "([Type] = 1 AND [PairKey] IS NOT NULL) OR ([Type] = 2 AND [PairKey] IS NULL)");
                    table.CheckConstraint("CK_Conversations_Type", "[Type] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_Conversations_AssignedAdmin",
                        column: x => x.AssignedAdminParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Conversations_CreatedBy",
                        column: x => x.CreatedByParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DeviceTokens",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    Platform = table.Column<byte>(type: "tinyint", nullable: false),
                    Token = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    AppVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceTokens_Participants",
                        column: x => x.ParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserBlocks",
                schema: "chat",
                columns: table => new
                {
                    BlockerParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    BlockedParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBlocks", x => new { x.BlockerParticipantId, x.BlockedParticipantId });
                    table.CheckConstraint("CK_UserBlocks_NotSelf", "[BlockerParticipantId] <> [BlockedParticipantId]");
                    table.ForeignKey(
                        name: "FK_UserBlocks_Blocked",
                        column: x => x.BlockedParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserBlocks_Blocker",
                        column: x => x.BlockerParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ConversationMembers",
                schema: "chat",
                columns: table => new
                {
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    LastReadMessageId = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    UnreadCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MutedUntil = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    JoinedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversationMembers", x => new { x.ConversationId, x.ParticipantId });
                    table.ForeignKey(
                        name: "FK_ConversationMembers_Conversations",
                        column: x => x.ConversationId,
                        principalSchema: "chat",
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConversationMembers_Participants",
                        column: x => x.ParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderParticipantId = table.Column<long>(type: "bigint", nullable: true),
                    ClientMsgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)1),
                    FlagReason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    EditedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.Id)
                        .Annotation("SqlServer:Clustered", false);
                    table.CheckConstraint("CK_Messages_Payload_IsJson", "[Payload] IS NULL OR ISJSON([Payload]) = 1");
                    table.CheckConstraint("CK_Messages_Type", "[Type] BETWEEN 1 AND 9");
                    table.ForeignKey(
                        name: "FK_Messages_Conversations",
                        column: x => x.ConversationId,
                        principalSchema: "chat",
                        principalTable: "Conversations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Messages_Sender",
                        column: x => x.SenderParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Attachments",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: true),
                    UploaderParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    ThumbnailKey = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Width = table.Column<int>(type: "int", nullable: true),
                    Height = table.Column<int>(type: "int", nullable: true),
                    DurationSec = table.Column<int>(type: "int", nullable: true),
                    Sha256 = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attachments", x => x.Id);
                    table.CheckConstraint("CK_Attachments_SizeBytes", "[SizeBytes] >= 0");
                    table.ForeignKey(
                        name: "FK_Attachments_Conversations",
                        column: x => x.ConversationId,
                        principalSchema: "chat",
                        principalTable: "Conversations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Attachments_Messages",
                        column: x => x.MessageId,
                        principalSchema: "chat",
                        principalTable: "Messages",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Attachments_Uploader",
                        column: x => x.UploaderParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MessageReports",
                schema: "chat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ReporterParticipantId = table.Column<long>(type: "bigint", nullable: false),
                    Reason = table.Column<byte>(type: "tinyint", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)1),
                    HandledByParticipantId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    HandledAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MessageReports_HandledBy",
                        column: x => x.HandledByParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MessageReports_Messages",
                        column: x => x.MessageId,
                        principalSchema: "chat",
                        principalTable: "Messages",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MessageReports_Reporter",
                        column: x => x.ReporterParticipantId,
                        principalSchema: "chat",
                        principalTable: "ChatParticipants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLogs_Admin",
                schema: "chat",
                table: "AdminAuditLogs",
                columns: new[] { "AdminParticipantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLogs_Target",
                schema: "chat",
                table: "AdminAuditLogs",
                columns: new[] { "TargetType", "TargetId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Conversation",
                schema: "chat",
                table: "Attachments",
                columns: new[] { "ConversationId", "Id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Message",
                schema: "chat",
                table: "Attachments",
                column: "MessageId",
                filter: "[MessageId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Pending",
                schema: "chat",
                table: "Attachments",
                column: "CreatedAt",
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Uploader",
                schema: "chat",
                table: "Attachments",
                column: "UploaderParticipantId");

            migrationBuilder.CreateIndex(
                name: "UX_Attachments_StorageKey",
                schema: "chat",
                table: "Attachments",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Attachments_ThumbnailKey",
                schema: "chat",
                table: "Attachments",
                column: "ThumbnailKey",
                unique: true,
                filter: "[ThumbnailKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Broadcasts_CreatedByAdmin",
                schema: "chat",
                table: "Broadcasts",
                column: "CreatedByAdmin");

            migrationBuilder.CreateIndex(
                name: "IX_Broadcasts_Status_ScheduledAt",
                schema: "chat",
                table: "Broadcasts",
                columns: new[] { "Status", "ScheduledAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Participants_AppType",
                schema: "chat",
                table: "ChatParticipants",
                columns: new[] { "AppType", "Id" })
                .Annotation("SqlServer:Include", new[] { "DisplayName", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Participants_User_App",
                schema: "chat",
                table: "ChatParticipants",
                columns: new[] { "UserId", "AppType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Members_Participant",
                schema: "chat",
                table: "ConversationMembers",
                column: "ParticipantId")
                .Annotation("SqlServer:Include", new[] { "ConversationId", "UnreadCount", "LastReadMessageId", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_CreatedBy",
                schema: "chat",
                table: "Conversations",
                columns: new[] { "CreatedByParticipantId", "Type", "ContextType" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_Flagged",
                schema: "chat",
                table: "Conversations",
                columns: new[] { "IsFlagged", "LastMessageAt", "Id" },
                descending: new[] { false, true, true },
                filter: "[IsFlagged] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_LastMessageAt",
                schema: "chat",
                table: "Conversations",
                columns: new[] { "LastMessageAt", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_Support_Assigned",
                schema: "chat",
                table: "Conversations",
                columns: new[] { "AssignedAdminParticipantId", "LastMessageAt", "Id" },
                descending: new[] { false, true, true },
                filter: "[Type] = 2");

            migrationBuilder.CreateIndex(
                name: "UX_Conversations_PairKey",
                schema: "chat",
                table: "Conversations",
                column: "PairKey",
                unique: true,
                filter: "[PairKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_Participant",
                schema: "chat",
                table: "DeviceTokens",
                column: "ParticipantId")
                .Annotation("SqlServer:Include", new[] { "Token" });

            migrationBuilder.CreateIndex(
                name: "UX_DeviceTokens_Token",
                schema: "chat",
                table: "DeviceTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_HandledBy",
                schema: "chat",
                table: "MessageReports",
                column: "HandledByParticipantId",
                filter: "[HandledByParticipantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_Open",
                schema: "chat",
                table: "MessageReports",
                columns: new[] { "Status", "CreatedAt" },
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_Reporter",
                schema: "chat",
                table: "MessageReports",
                column: "ReporterParticipantId");

            migrationBuilder.CreateIndex(
                name: "UX_MessageReports_Message_Reporter",
                schema: "chat",
                table: "MessageReports",
                columns: new[] { "MessageId", "ReporterParticipantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "CIX_Messages_Conv_Id",
                schema: "chat",
                table: "Messages",
                columns: new[] { "ConversationId", "Id" })
                .Annotation("SqlServer:Clustered", true);

            migrationBuilder.CreateIndex(
                name: "IX_Messages_Sender",
                schema: "chat",
                table: "Messages",
                column: "SenderParticipantId",
                filter: "[SenderParticipantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Messages_Conv_ClientMsg",
                schema: "chat",
                table: "Messages",
                columns: new[] { "ConversationId", "ClientMsgId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_Blocked",
                schema: "chat",
                table: "UserBlocks",
                columns: new[] { "BlockedParticipantId", "BlockerParticipantId" });

            // Full-Text Index trên Messages.Content (tìm kiếm tin). FTS không chạy được trong transaction
            // → suppressTransaction. Chỉ tạo khi instance có cài Full-Text Search (LocalDB/Express thường không có).
            // LANGUAGE 0 (neutral): SQL Server không có word breaker tiếng Việt; tách theo khoảng trắng là đủ.
            // KEY INDEX = PK_Messages (unique, 1 cột, NOT NULL — yêu cầu của FTS).
            migrationBuilder.Sql(
                """
                IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'ChatFullTextCatalog')
                        EXEC(N'CREATE FULLTEXT CATALOG ChatFullTextCatalog');
                    IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'chat.Messages'))
                        EXEC(N'CREATE FULLTEXT INDEX ON chat.Messages (Content LANGUAGE 0)
                               KEY INDEX PK_Messages ON ChatFullTextCatalog
                               WITH (CHANGE_TRACKING = AUTO, STOPLIST = OFF)');
                END
                ELSE
                    PRINT N'Full-Text Search chưa cài: bỏ qua FULLTEXT INDEX trên chat.Messages.Content.';
                """,
                suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'chat.Messages'))
                    EXEC(N'DROP FULLTEXT INDEX ON chat.Messages');
                IF EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'ChatFullTextCatalog')
                    EXEC(N'DROP FULLTEXT CATALOG ChatFullTextCatalog');
                """,
                suppressTransaction: true);

            migrationBuilder.DropTable(
                name: "AdminAuditLogs",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "Attachments",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "Broadcasts",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "ConversationMembers",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "DeviceTokens",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "MessageReports",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "MessageTemplates",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "UserBlocks",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "Messages",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "Conversations",
                schema: "chat");

            migrationBuilder.DropTable(
                name: "ChatParticipants",
                schema: "chat");
        }
    }
}
