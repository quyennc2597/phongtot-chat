using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhongTot.Chat.Repository.Context.Migrations
{
    /// <summary>
    /// Quy ước DB Phòng Tốt cho MỌI bảng (khai báo một chỗ: <c>Entities/AuditableEntity</c>):
    /// <list type="number">
    /// <item>Bỏ schema <c>chat</c> → <c>dbo</c> (bảng lịch sử migration được chuyển trước bởi <see cref="LegacySchemaUpgrade"/>).</item>
    /// <item>Giờ đang lưu UTC → đổi sang giờ máy chủ (chuẩn <c>getdate()</c>); code vẫn dùng UTC (DbTime).</item>
    /// <item><c>CreatedAt</c> ĐỔI TÊN thành <c>CreatedDate datetime not null default getdate()</c> (giữ dữ liệu); bảng chưa có thì thêm và
    ///       lấy từ JoinedAt / LastSeenAt / ScheduledAt.</item>
    /// <item>Thêm <c>CreatedBy, UpdatedBy varchar(256) not null default 'system'</c>, <c>UpdatedDate datetime</c>,
    ///       <c>IsDeleted bit not null default 0</c>.</item>
    /// <item>Messages: bỏ <c>EditedAt</c>/<c>DeletedAt</c> → tin đã thu hồi = <c>IsDeleted = 1</c>, thời điểm vào <c>UpdatedDate</c>.</item>
    /// </list>
    /// Viết tay bằng SQL (EF tự sinh sẽ xoá cột CreatedAt cũ → mất dữ liệu).
    /// </summary>
    public partial class AuditColumnsDboSchema : Migration
    {
        private static readonly string[] AllTables =
        [
            "ChatParticipants", "Conversations", "ConversationMembers", "Messages", "Attachments", "UserBlocks",
            "MessageReports", "DeviceTokens", "MessageTemplates", "Broadcasts", "AdminAuditLogs",
        ];

        /// <summary>Bảng đã có CreatedAt (datetime2(3), UTC) → đổi tên thành CreatedDate.</summary>
        private static readonly string[] TablesWithCreatedAt =
        [
            "ChatParticipants", "Conversations", "Messages", "Attachments", "UserBlocks", "MessageReports", "AdminAuditLogs",
        ];

        /// <summary>Bảng chưa có ngày tạo → thêm CreatedDate, lấy giá trị từ cột tương đương (NULL = giữ getdate()).</summary>
        private static readonly (string Table, string Source)[] TablesWithoutCreatedAt =
        [
            ("ConversationMembers", "JoinedAt"), ("DeviceTokens", "LastSeenAt"), ("Broadcasts", "ScheduledAt"), ("MessageTemplates", null),
        ];

        /// <summary>Mọi cột thời gian cũ (lưu UTC).</summary>
        private static readonly (string Table, string[] Columns)[] UtcColumns =
        [
            ("AdminAuditLogs", ["CreatedAt"]),
            ("Attachments", ["CreatedAt"]),
            ("Broadcasts", ["ScheduledAt"]),
            ("ConversationMembers", ["JoinedAt", "MutedUntil"]),
            ("Conversations", ["CreatedAt", "LastMessageAt"]),
            ("ChatParticipants", ["CreatedAt", "LastSeenAt"]),
            ("DeviceTokens", ["LastSeenAt"]),
            ("MessageReports", ["CreatedAt", "HandledAt"]),
            ("Messages", ["CreatedAt", "EditedAt", "DeletedAt"]),
            ("UserBlocks", ["CreatedAt"]),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Index có cột CreatedAt (đổi kiểu cột) / Token (thêm bộ lọc IsDeleted) — tạo lại ở cuối.
            migrationBuilder.DropIndex(name: "IX_MessageReports_Open", schema: "chat", table: "MessageReports");
            migrationBuilder.DropIndex(name: "UX_DeviceTokens_Token", schema: "chat", table: "DeviceTokens");
            migrationBuilder.DropIndex(name: "IX_Attachments_Pending", schema: "chat", table: "Attachments");
            migrationBuilder.DropIndex(name: "IX_AdminAuditLogs_Admin", schema: "chat", table: "AdminAuditLogs");
            migrationBuilder.DropIndex(name: "IX_AdminAuditLogs_Target", schema: "chat", table: "AdminAuditLogs");

            // 1. chat → dbo
            migrationBuilder.EnsureSchema(name: "dbo");
            foreach (var table in AllTables)
            {
                migrationBuilder.Sql($"ALTER SCHEMA [dbo] TRANSFER [chat].[{table}];");
            }

            // 2. UTC → giờ máy chủ (độ lệch lấy lúc chạy migration, VN = +420 phút).
            migrationBuilder.Sql(ShiftTimes(+1));

            // 3. CreatedAt → CreatedDate datetime not null default getdate()
            foreach (var table in TablesWithCreatedAt)
            {
                migrationBuilder.Sql($"EXEC sp_rename N'[dbo].[{table}].[CreatedAt]', N'CreatedDate', N'COLUMN';");
                migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] ALTER COLUMN [CreatedDate] datetime NOT NULL;");
                migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] ADD CONSTRAINT [DF_{table}_CreatedDate] DEFAULT (getdate()) FOR [CreatedDate];");
            }

            foreach (var (table, source) in TablesWithoutCreatedAt)
            {
                migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] ADD [CreatedDate] datetime NOT NULL CONSTRAINT [DF_{table}_CreatedDate] DEFAULT (getdate());");
                if (source is not null)
                {
                    migrationBuilder.Sql($"UPDATE [dbo].[{table}] SET [CreatedDate] = CONVERT(datetime, [{source}]);");
                }
            }

            // 4. CreatedBy, UpdatedBy, UpdatedDate, IsDeleted
            foreach (var table in AllTables)
            {
                migrationBuilder.Sql(
                    $"""
                    ALTER TABLE [dbo].[{table}] ADD
                        [CreatedBy] varchar(256) NOT NULL CONSTRAINT [DF_{table}_CreatedBy] DEFAULT ('system'),
                        [UpdatedBy] varchar(256) NOT NULL CONSTRAINT [DF_{table}_UpdatedBy] DEFAULT ('system'),
                        [UpdatedDate] datetime NULL,
                        [IsDeleted] bit NOT NULL CONSTRAINT [DF_{table}_IsDeleted] DEFAULT (CAST(0 AS bit));
                    """);
            }

            // 5. Messages: EditedAt / DeletedAt → IsDeleted + UpdatedDate
            migrationBuilder.Sql(
                """
                UPDATE [dbo].[Messages]
                SET [IsDeleted] = CASE WHEN [DeletedAt] IS NOT NULL THEN 1 ELSE 0 END,
                    [UpdatedDate] = CONVERT(datetime, COALESCE([DeletedAt], [EditedAt]))
                WHERE [DeletedAt] IS NOT NULL OR [EditedAt] IS NOT NULL;
                """);
            migrationBuilder.DropColumn(name: "EditedAt", schema: "dbo", table: "Messages");
            migrationBuilder.DropColumn(name: "DeletedAt", schema: "dbo", table: "Messages");

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_Open",
                schema: "dbo",
                table: "MessageReports",
                columns: ["Status", "CreatedDate"],
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "UX_DeviceTokens_Token",
                schema: "dbo",
                table: "DeviceTokens",
                column: "Token",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Pending",
                schema: "dbo",
                table: "Attachments",
                column: "CreatedDate",
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLogs_Admin",
                schema: "dbo",
                table: "AdminAuditLogs",
                columns: ["AdminParticipantId", "CreatedDate"]);

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLogs_Target",
                schema: "dbo",
                table: "AdminAuditLogs",
                columns: ["TargetType", "TargetId", "CreatedDate"]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_MessageReports_Open", schema: "dbo", table: "MessageReports");
            migrationBuilder.DropIndex(name: "UX_DeviceTokens_Token", schema: "dbo", table: "DeviceTokens");
            migrationBuilder.DropIndex(name: "IX_Attachments_Pending", schema: "dbo", table: "Attachments");
            migrationBuilder.DropIndex(name: "IX_AdminAuditLogs_Admin", schema: "dbo", table: "AdminAuditLogs");
            migrationBuilder.DropIndex(name: "IX_AdminAuditLogs_Target", schema: "dbo", table: "AdminAuditLogs");

            // Messages: IsDeleted / UpdatedDate → DeletedAt / EditedAt
            migrationBuilder.Sql("ALTER TABLE [dbo].[Messages] ADD [EditedAt] datetime2(3) NULL, [DeletedAt] datetime2(3) NULL;");
            migrationBuilder.Sql(
                """
                UPDATE [dbo].[Messages]
                SET [DeletedAt] = CASE WHEN [IsDeleted] = 1 THEN [UpdatedDate] END,
                    [EditedAt] = CASE WHEN [IsDeleted] = 0 THEN [UpdatedDate] END
                WHERE [UpdatedDate] IS NOT NULL;
                """);

            foreach (var table in AllTables)
            {
                migrationBuilder.Sql(
                    $"""
                    ALTER TABLE [dbo].[{table}] DROP CONSTRAINT [DF_{table}_CreatedBy], [DF_{table}_UpdatedBy], [DF_{table}_IsDeleted];
                    ALTER TABLE [dbo].[{table}] DROP COLUMN [CreatedBy], [UpdatedBy], [UpdatedDate], [IsDeleted];
                    """);
            }

            foreach (var (table, _) in TablesWithoutCreatedAt)
            {
                migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] DROP CONSTRAINT [DF_{table}_CreatedDate]; ALTER TABLE [dbo].[{table}] DROP COLUMN [CreatedDate];");
            }

            foreach (var table in TablesWithCreatedAt)
            {
                migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] DROP CONSTRAINT [DF_{table}_CreatedDate];");
                migrationBuilder.Sql($"ALTER TABLE [dbo].[{table}] ALTER COLUMN [CreatedDate] datetime2(3) NOT NULL;");
                migrationBuilder.Sql($"EXEC sp_rename N'[dbo].[{table}].[CreatedDate]', N'CreatedAt', N'COLUMN';");
            }

            migrationBuilder.Sql(ShiftTimes(-1));

            migrationBuilder.EnsureSchema(name: "chat");
            foreach (var table in AllTables)
            {
                migrationBuilder.Sql($"ALTER SCHEMA [chat] TRANSFER [dbo].[{table}];");
            }

            migrationBuilder.CreateIndex(name: "IX_AdminAuditLogs_Admin", schema: "chat", table: "AdminAuditLogs", columns: ["AdminParticipantId", "CreatedAt"]);
            migrationBuilder.CreateIndex(name: "IX_AdminAuditLogs_Target", schema: "chat", table: "AdminAuditLogs", columns: ["TargetType", "TargetId", "CreatedAt"]);
            migrationBuilder.CreateIndex(name: "IX_Attachments_Pending", schema: "chat", table: "Attachments", column: "CreatedAt", filter: "[Status] = 1");
            migrationBuilder.CreateIndex(name: "UX_DeviceTokens_Token", schema: "chat", table: "DeviceTokens", column: "Token", unique: true);
            migrationBuilder.CreateIndex(name: "IX_MessageReports_Open", schema: "chat", table: "MessageReports", columns: ["Status", "CreatedAt"], filter: "[Status] = 1");
        }

        /// <summary>
        /// Cộng (direction = +1: UTC → giờ máy chủ) hoặc trừ (−1) độ lệch múi giờ của SQL Server cho mọi cột thời gian cũ (bảng ở dbo).
        /// Bỏ qua giá trị sát biên (vd "tắt thông báo vĩnh viễn") để không tràn kiểu.
        /// </summary>
        private static string ShiftTimes(int direction)
        {
            var sql = new System.Text.StringBuilder();
            sql.AppendLine($"DECLARE @off int = {direction} * DATEDIFF(minute, GETUTCDATE(), GETDATE());");
            sql.AppendLine("IF @off <> 0");
            sql.AppendLine("BEGIN");
            foreach (var (table, columns) in UtcColumns)
            {
                var sets = columns.Select(c => $"[{c}] = CASE WHEN [{c}] > '9999-01-01' OR [{c}] < '1754-01-01' THEN [{c}] ELSE DATEADD(minute, @off, [{c}]) END");
                sql.AppendLine($"    UPDATE [dbo].[{table}] SET {string.Join(", ", sets)};");
            }

            sql.AppendLine("END");
            return sql.ToString();
        }
    }
}
