using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhongTot.Chat.Repository.Context.Migrations
{
    /// <summary>D-037: cột trạng thái → StatusId, cột loại → TypeId (đổi tên, giữ dữ liệu) + diễn giải giá trị (MS_Description).</summary>
    public partial class RenameStatusTypeIdColumns : Migration
    {

        /// <summary>Diễn giải giá trị cột mã (MS_Description — xem được trong SSMS / DataGrip). Khớp enum trong Repository/Enums.</summary>
        private static readonly (string Table, string Column, string Description)[] Descriptions =
        [
            ("ChatParticipants", "AppTypeId", "Vai trò: 1 = Khách hàng, 2 = Môi giới, 3 = Chủ nhà, 4 = Admin (Phòng Tốt Hỗ trợ)"),
            ("ChatParticipants", "StatusId", "Trạng thái: 1 = Hoạt động, 2 = Bị hạn chế nhắn tin, 3 = Bị khoá"),
            ("Conversations", "TypeId", "Loại hội thoại: 1 = Nhắn 1-1 (Direct), 2 = Hỗ trợ - nhắn tới Phòng Tốt Hỗ trợ (Support)"),
            ("Conversations", "StatusId", "Trạng thái: 1 = Đang mở, 2 = Đã xử lý xong, 3 = Đã khoá"),
            ("Conversations", "ContextTypeId", "Ngữ cảnh hội thoại: 0 = Không có, 1 = Phòng, 2 = Toà nhà, 3 = Lịch hẹn, 4 = Đặt cọc (ContextId = mã tương ứng)"),
            ("Messages", "TypeId", "Loại tin: 1 = Văn bản, 2 = Ảnh, 3 = Video, 4 = Tệp, 5 = Vị trí, 6 = Thẻ phòng, 7 = Lịch hẹn, 8 = Phiếu đặt cọc, 9 = Tin hệ thống"),
            ("Messages", "StatusId", "Trạng thái: 1 = Đã gửi (hiển thị), 2 = Admin ẩn, 3 = Người gửi thu hồi (IsDeleted = 1)"),
            ("Attachments", "StatusId", "Trạng thái tệp: 1 = Chờ gắn vào tin (quá 24h bị dọn), 2 = Đã gắn vào tin, 3 = Đã xoá"),
            ("MessageReports", "StatusId", "Trạng thái báo cáo: 1 = Chờ xử lý, 2 = Đã xử lý (chấp nhận), 3 = Từ chối"),
            ("MessageReports", "Reason", "Lý do báo cáo: 1 = Spam, 2 = Lăng mạ / quấy rối, 3 = Lừa đảo, 4 = Đòi thanh toán ngoài nền tảng, 5 = Khác"),
            ("DeviceTokens", "Platform", "Nền tảng thiết bị: 1 = iOS, 2 = Android, 3 = Web"),
            ("MessageTemplates", "TypeId", "Loại mẫu tin: 1 = Mẫu tin admin, 2 = Câu hỏi gợi ý, 3 = Mẫu tin cá nhân (môi giới / chủ nhà), 4 = Lời chào"),
            ("MessageTemplates", "TargetAppTypeId", "Vai trò áp dụng: NULL = mọi vai trò, 1 = Khách hàng, 2 = Môi giới, 3 = Chủ nhà, 4 = Admin"),
            ("Broadcasts", "StatusId", "Trạng thái thông báo: 1 = Đã lên lịch, 2 = Đang gửi, 3 = Đã gửi, 4 = Lỗi"),
            ("Broadcasts", "TargetAppTypeIds", "Danh sách vai trò nhận, dạng \"1,2,3\": 1 = Khách hàng, 2 = Môi giới, 3 = Chủ nhà"),
            ("ChatParticipants", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
            ("Conversations", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
            ("ConversationMembers", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
            ("Messages", "IsDeleted", "0 = Bình thường, 1 = Người gửi đã thu hồi"),
            ("Attachments", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
            ("UserBlocks", "IsDeleted", "0 = Đang chặn, 1 = Đã bỏ chặn"),
            ("MessageReports", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
            ("DeviceTokens", "IsDeleted", "0 = Đang nhận thông báo, 1 = Đã gỡ thiết bị"),
            ("MessageTemplates", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá"),
            ("Broadcasts", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
            ("AdminAuditLogs", "IsDeleted", "0 = Đang dùng, 1 = Đã xoá (xoá mềm)"),
        ];

        private static string SetDescription(string table, string column, string description)
        {
            var value = description.Replace("'", "''", System.StringComparison.Ordinal);
            return $"""
                IF EXISTS (SELECT 1 FROM sys.extended_properties WHERE major_id = OBJECT_ID(N'[dbo].[{table}]') AND name = N'MS_Description'
                           AND minor_id = COLUMNPROPERTY(OBJECT_ID(N'[dbo].[{table}]'), N'{column}', 'ColumnId'))
                    EXEC sys.sp_updateextendedproperty @name = N'MS_Description', @value = N'{value}',
                        @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'{table}', @level2type = N'COLUMN', @level2name = N'{column}';
                ELSE
                    EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = N'{value}',
                        @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'{table}', @level2type = N'COLUMN', @level2name = N'{column}';
                """;
        }
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Messages_Type",
                schema: "dbo",
                table: "Messages");

            migrationBuilder.DropIndex(
                name: "IX_MessageReports_Open",
                schema: "dbo",
                table: "MessageReports");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_AdminShared",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_Support_Assigned",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Conversations_PairKey",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Conversations_Type",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Participants_AppType",
                schema: "dbo",
                table: "ChatParticipants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatParticipants_AppType",
                schema: "dbo",
                table: "ChatParticipants");

            migrationBuilder.DropIndex(
                name: "IX_Attachments_Pending",
                schema: "dbo",
                table: "Attachments");

            migrationBuilder.RenameColumn(
                name: "TargetAppType",
                schema: "dbo",
                table: "MessageTemplates",
                newName: "TargetAppTypeId");

            migrationBuilder.RenameColumn(
                name: "Kind",
                schema: "dbo",
                table: "MessageTemplates",
                newName: "TypeId");

            migrationBuilder.RenameColumn(
                name: "Type",
                schema: "dbo",
                table: "Messages",
                newName: "TypeId");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "dbo",
                table: "Messages",
                newName: "StatusId");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "dbo",
                table: "MessageReports",
                newName: "StatusId");

            migrationBuilder.RenameColumn(
                name: "Type",
                schema: "dbo",
                table: "Conversations",
                newName: "TypeId");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "dbo",
                table: "Conversations",
                newName: "StatusId");

            migrationBuilder.RenameColumn(
                name: "ContextType",
                schema: "dbo",
                table: "Conversations",
                newName: "ContextTypeId");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "dbo",
                table: "ChatParticipants",
                newName: "StatusId");

            migrationBuilder.RenameColumn(
                name: "AppType",
                schema: "dbo",
                table: "ChatParticipants",
                newName: "AppTypeId");

            migrationBuilder.RenameColumn(
                name: "TargetAppTypes",
                schema: "dbo",
                table: "Broadcasts",
                newName: "TargetAppTypeIds");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "dbo",
                table: "Broadcasts",
                newName: "StatusId");

            migrationBuilder.RenameColumn(
                name: "Status",
                schema: "dbo",
                table: "Attachments",
                newName: "StatusId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Messages_Type",
                schema: "dbo",
                table: "Messages",
                sql: "[TypeId] BETWEEN 1 AND 9");

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_Open",
                schema: "dbo",
                table: "MessageReports",
                columns: new[] { "StatusId", "CreatedDate" },
                filter: "[StatusId] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_AdminShared",
                schema: "dbo",
                table: "Conversations",
                columns: new[] { "LastMessageAt", "Id" },
                descending: new bool[0],
                filter: "[TypeId] = 1 AND [AssignedAdminParticipantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_Support_Assigned",
                schema: "dbo",
                table: "Conversations",
                columns: new[] { "AssignedAdminParticipantId", "LastMessageAt", "Id" },
                descending: new[] { false, true, true },
                filter: "[TypeId] = 2");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Conversations_PairKey",
                schema: "dbo",
                table: "Conversations",
                sql: "([TypeId] = 1 AND [PairKey] IS NOT NULL) OR ([TypeId] = 2 AND [PairKey] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Conversations_Type",
                schema: "dbo",
                table: "Conversations",
                sql: "[TypeId] IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_Participants_AppType",
                schema: "dbo",
                table: "ChatParticipants",
                columns: new[] { "AppTypeId", "Id" })
                .Annotation("SqlServer:Include", new[] { "DisplayName", "StatusId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatParticipants_AppType",
                schema: "dbo",
                table: "ChatParticipants",
                sql: "[AppTypeId] BETWEEN 1 AND 4");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Pending",
                schema: "dbo",
                table: "Attachments",
                column: "CreatedDate",
                filter: "[StatusId] = 1");

            foreach (var (table, column, description) in Descriptions)
            {
                migrationBuilder.Sql(SetDescription(table, column, description));
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Messages_Type",
                schema: "dbo",
                table: "Messages");

            migrationBuilder.DropIndex(
                name: "IX_MessageReports_Open",
                schema: "dbo",
                table: "MessageReports");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_AdminShared",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_Support_Assigned",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Conversations_PairKey",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Conversations_Type",
                schema: "dbo",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Participants_AppType",
                schema: "dbo",
                table: "ChatParticipants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatParticipants_AppType",
                schema: "dbo",
                table: "ChatParticipants");

            migrationBuilder.DropIndex(
                name: "IX_Attachments_Pending",
                schema: "dbo",
                table: "Attachments");

            migrationBuilder.RenameColumn(
                name: "TypeId",
                schema: "dbo",
                table: "MessageTemplates",
                newName: "Kind");

            migrationBuilder.RenameColumn(
                name: "TargetAppTypeId",
                schema: "dbo",
                table: "MessageTemplates",
                newName: "TargetAppType");

            migrationBuilder.RenameColumn(
                name: "TypeId",
                schema: "dbo",
                table: "Messages",
                newName: "Type");

            migrationBuilder.RenameColumn(
                name: "StatusId",
                schema: "dbo",
                table: "Messages",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "StatusId",
                schema: "dbo",
                table: "MessageReports",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "TypeId",
                schema: "dbo",
                table: "Conversations",
                newName: "Type");

            migrationBuilder.RenameColumn(
                name: "StatusId",
                schema: "dbo",
                table: "Conversations",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "ContextTypeId",
                schema: "dbo",
                table: "Conversations",
                newName: "ContextType");

            migrationBuilder.RenameColumn(
                name: "StatusId",
                schema: "dbo",
                table: "ChatParticipants",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "AppTypeId",
                schema: "dbo",
                table: "ChatParticipants",
                newName: "AppType");

            migrationBuilder.RenameColumn(
                name: "TargetAppTypeIds",
                schema: "dbo",
                table: "Broadcasts",
                newName: "TargetAppTypes");

            migrationBuilder.RenameColumn(
                name: "StatusId",
                schema: "dbo",
                table: "Broadcasts",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "StatusId",
                schema: "dbo",
                table: "Attachments",
                newName: "Status");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Messages_Type",
                schema: "dbo",
                table: "Messages",
                sql: "[Type] BETWEEN 1 AND 9");

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_Open",
                schema: "dbo",
                table: "MessageReports",
                columns: new[] { "Status", "CreatedDate" },
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_AdminShared",
                schema: "dbo",
                table: "Conversations",
                columns: new[] { "LastMessageAt", "Id" },
                descending: new bool[0],
                filter: "[Type] = 1 AND [AssignedAdminParticipantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_Support_Assigned",
                schema: "dbo",
                table: "Conversations",
                columns: new[] { "AssignedAdminParticipantId", "LastMessageAt", "Id" },
                descending: new[] { false, true, true },
                filter: "[Type] = 2");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Conversations_PairKey",
                schema: "dbo",
                table: "Conversations",
                sql: "([Type] = 1 AND [PairKey] IS NOT NULL) OR ([Type] = 2 AND [PairKey] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Conversations_Type",
                schema: "dbo",
                table: "Conversations",
                sql: "[Type] IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_Participants_AppType",
                schema: "dbo",
                table: "ChatParticipants",
                columns: new[] { "AppType", "Id" })
                .Annotation("SqlServer:Include", new[] { "DisplayName", "Status" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatParticipants_AppType",
                schema: "dbo",
                table: "ChatParticipants",
                sql: "[AppType] BETWEEN 1 AND 4");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Pending",
                schema: "dbo",
                table: "Attachments",
                column: "CreatedDate",
                filter: "[Status] = 1");
        }
    }
}
