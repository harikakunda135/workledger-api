using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkLedger.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSubmissionCreatorEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreatedByEmail",
                table: "Submissions",
                type: "nvarchar(320)",
                maxLength: 320,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedByEmail",
                table: "Submissions");
        }
    }
}
