using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pozitron.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAutoModerationAndLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Chats" ADD COLUMN IF NOT EXISTS "AutoModerationEnabled" boolean NOT NULL DEFAULT TRUE;
                ALTER TABLE "Chats" ADD COLUMN IF NOT EXISTS "ModerationThreshold" double precision NOT NULL DEFAULT 0.65;
                CREATE TABLE IF NOT EXISTS "ModerationLogs" (
                    "Id" uuid NOT NULL,
                    "ChatId" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "Username" text NOT NULL,
                    "ContentPreview" text NOT NULL,
                    "Category" text NOT NULL,
                    "Score" double precision NOT NULL,
                    "Reason" text NOT NULL,
                    "CreatedAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_ModerationLogs" PRIMARY KEY ("Id")
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModerationLogs");

            migrationBuilder.DropColumn(
                name: "AutoModerationEnabled",
                table: "Chats");

            migrationBuilder.DropColumn(
                name: "ModerationThreshold",
                table: "Chats");
        }
    }
}
