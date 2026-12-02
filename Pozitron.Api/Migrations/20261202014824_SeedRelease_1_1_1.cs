using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pozitron.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedRelease_1_1_1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AppReleases",
                columns: new[] { "Id", "Version", "Notes", "CreatedAt" },
                values: new object[]
                {
                    new Guid("b2c3d4e5-f6a7-4b8c-9d0e-1f2a3b4c5d6e"),
                    "1.1.1",
                    "- Исправлено отображение групповых чатов в общем списке чатов",
                    new DateTime(2026, 12, 2, 1, 48, 0, DateTimeKind.Utc)
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AppReleases",
                keyColumn: "Id",
                keyValue: new Guid("b2c3d4e5-f6a7-4b8c-9d0e-1f2a3b4c5d6e"));
        }
    }
}
