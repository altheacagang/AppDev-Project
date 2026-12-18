using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LaGilap.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewAnonymousOption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAnonymous",
                table: "Reviews",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsAnonymous",
                table: "Reviews");
        }
    }
}
