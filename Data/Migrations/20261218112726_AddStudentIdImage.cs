using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LaGilap.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentIdImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudentIdImage",
                columns: table => new
                {
                    VerificationId = table.Column<int>(type: "int", nullable: false),
                    Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentIdImage", x => x.VerificationId);
                    table.ForeignKey(
                        name: "FK_StudentIdImage_StudentVerifications_VerificationId",
                        column: x => x.VerificationId,
                        principalTable: "StudentVerifications",
                        principalColumn: "VerificationId",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentIdImage");
        }
    }
}
