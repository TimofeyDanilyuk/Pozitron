using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pozitron.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedRelease_1_1_0 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AppReleases",
                columns: new[] { "Id", "Version", "Notes", "CreatedAt" },
                values: new object[]
                {
                    new Guid("a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d"),
                    "1.1.0",
                    "- Добавлены групповые чаты с выбором аватарки, участников и ролей (Участник, Редактор, Админ)\n- Редакторы и админы групп могут удалять чужие сообщения и закреплять/откреплять сообщения\n- Исправлены ошибки сборки и типизации",
                    new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc)
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AppReleases",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d"));
        }
    }
}
