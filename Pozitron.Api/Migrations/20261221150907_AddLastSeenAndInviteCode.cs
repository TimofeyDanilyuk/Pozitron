using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pozitron.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLastSeenAndInviteCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "LastSeenAt" timestamp with time zone;
                ALTER TABLE "Chats" ADD COLUMN IF NOT EXISTS "InviteCode" text;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastSeenAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "InviteCode",
                table: "Chats");
        }
    }
}
