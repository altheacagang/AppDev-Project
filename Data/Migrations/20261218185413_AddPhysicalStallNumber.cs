using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LaGilap.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPhysicalStallNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsStudentLatag",
                table: "Stalls",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "StallNumber",
                table: "Stalls",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stalls_StallNumber",
                table: "Stalls",
                column: "StallNumber",
                unique: true,
                filter: "[StallNumber] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Stall_StallNumber",
                table: "Stalls",
                sql: "[StallNumber] IS NULL OR [StallNumber] BETWEEN 1 AND 27");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Stall_StudentLatag",
                table: "Stalls",
                sql: "[IsStudentLatag] = 0 OR [StallNumber] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Stalls_StallNumber",
                table: "Stalls");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Stall_StallNumber",
                table: "Stalls");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Stall_StudentLatag",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "IsStudentLatag",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "StallNumber",
                table: "Stalls");
        }
    }
}
