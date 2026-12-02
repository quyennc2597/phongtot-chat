using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhongTot.Chat.Repository.Context.Migrations
{
    /// <inheritdoc />
    public partial class ReportIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Messages_CreatedDate",
                schema: "dbo",
                table: "Messages",
                column: "CreatedDate")
                .Annotation("SqlServer:Include", new[] { "ConversationId", "SenderParticipantId", "TypeId", "StatusId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_CreatedDate",
                schema: "dbo",
                table: "Conversations",
                column: "CreatedDate")
                .Annotation("SqlServer:Include", new[] { "TypeId", "StatusId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Messages_CreatedDate",
                schema: "dbo",
                table: "Messages");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_CreatedDate",
                schema: "dbo",
                table: "Conversations");
        }
    }
}
