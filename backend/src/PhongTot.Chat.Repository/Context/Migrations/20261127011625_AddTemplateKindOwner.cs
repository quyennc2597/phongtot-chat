using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PhongTot.Chat.Repository.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddTemplateKindOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "Kind",
                schema: "chat",
                table: "MessageTemplates",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<long>(
                name: "OwnerParticipantId",
                schema: "chat",
                table: "MessageTemplates",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessageTemplates_Kind_Owner",
                schema: "chat",
                table: "MessageTemplates",
                columns: new[] { "Kind", "OwnerParticipantId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MessageTemplates_Kind_Owner",
                schema: "chat",
                table: "MessageTemplates");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "chat",
                table: "MessageTemplates");

            migrationBuilder.DropColumn(
                name: "OwnerParticipantId",
                schema: "chat",
                table: "MessageTemplates");
        }
    }
}
