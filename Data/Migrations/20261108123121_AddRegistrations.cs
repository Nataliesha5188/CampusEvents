using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusEvents.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRegistrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Registrations_EventId",
                table: "Registrations");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "Registrations",
                newName: "ParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_EventId_ParticipantId",
                table: "Registrations",
                columns: new[] { "EventId", "ParticipantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_ParticipantId",
                table: "Registrations",
                column: "ParticipantId");

            migrationBuilder.AddForeignKey(
                name: "FK_Registrations_AspNetUsers_ParticipantId",
                table: "Registrations",
                column: "ParticipantId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Registrations_AspNetUsers_ParticipantId",
                table: "Registrations");

            migrationBuilder.DropIndex(
                name: "IX_Registrations_EventId_ParticipantId",
                table: "Registrations");

            migrationBuilder.DropIndex(
                name: "IX_Registrations_ParticipantId",
                table: "Registrations");

            migrationBuilder.RenameColumn(
                name: "ParticipantId",
                table: "Registrations",
                newName: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_EventId",
                table: "Registrations",
                column: "EventId");
        }
    }
}
