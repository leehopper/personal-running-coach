using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RunCoach.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUserSettingsTimeZone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TimeZone",
                schema: "public",
                table: "UserSettings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TimeZone",
                schema: "public",
                table: "UserSettings");
        }
    }
}
