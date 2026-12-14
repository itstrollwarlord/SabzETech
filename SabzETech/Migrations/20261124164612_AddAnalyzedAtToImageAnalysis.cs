using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SabzETech.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalyzedAtToImageAnalysis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CapturedAt",
                table: "ImageAnalysis",
                newName: "AnalyzedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AnalyzedAt",
                table: "ImageAnalysis",
                newName: "CapturedAt");
        }
    }
}
