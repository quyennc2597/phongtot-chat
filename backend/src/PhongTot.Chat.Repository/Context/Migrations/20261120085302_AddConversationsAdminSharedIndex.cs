using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhongTot.Chat.Repository.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddConversationsAdminSharedIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Conversations_AdminShared",
                schema: "chat",
                table: "Conversations",
                columns: new[] { "LastMessageAt", "Id" },
                descending: new bool[0],
                filter: "[Type] = 1 AND [AssignedAdminParticipantId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Conversations_AdminShared",
                schema: "chat",
                table: "Conversations");
        }
    }
}
