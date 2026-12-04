using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203182441_Events : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "griffy",
            table: "seasons",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<int>(
            name: "Role",
            schema: "griffy",
            table: "seasons",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "events",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_events", x => x.Id);
            });

        // ADR-008: every existing championship becomes a standalone event with the same id and name (additive,
        // nothing else changes: standings, statistics, Hall of Fame and publication read the same rows).
        migrationBuilder.Sql("""
            INSERT INTO griffy.events ("Id", "Name", "Description", "CreatedAt", "ArchivedAt")
            SELECT "Id", "Name", NULL, "CreatedAt", "ArchivedAt" FROM griffy.seasons;
            UPDATE griffy.seasons SET "EventId" = "Id", "Role" = 0;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_seasons_EventId",
            schema: "griffy",
            table: "seasons",
            column: "EventId");

        migrationBuilder.AddForeignKey(
            name: "FK_seasons_events_EventId",
            schema: "griffy",
            table: "seasons",
            column: "EventId",
            principalSchema: "griffy",
            principalTable: "events",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_seasons_events_EventId",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropTable(
            name: "events",
            schema: "griffy");

        migrationBuilder.DropIndex(
            name: "IX_seasons_EventId",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "Role",
            schema: "griffy",
            table: "seasons");
    }
}
