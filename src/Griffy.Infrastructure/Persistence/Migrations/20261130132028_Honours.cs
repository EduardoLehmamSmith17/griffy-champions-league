using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261130132028_Honours : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Category",
            schema: "griffy",
            table: "seasons",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "FinishedAt",
            schema: "griffy",
            table: "seasons",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Bracket",
            schema: "griffy",
            table: "season_divisions",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "TieId",
            schema: "griffy",
            table: "matches",
            type: "character varying(12)",
            maxLength: 12,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "league_settings",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RivalryMinimumMatches = table.Column<int>(type: "integer", nullable: false),
                RankingMinimumMatches = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_league_settings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "title_records",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: true),
                DivisionId = table.Column<Guid>(type: "uuid", nullable: true),
                SeasonLabel = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                DivisionName = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                GameVersion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Category = table.Column<int>(type: "integer", nullable: false),
                Weight = table.Column<int>(type: "integer", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                HadFinal = table.Column<bool>(type: "boolean", nullable: false),
                Source = table.Column<int>(type: "integer", nullable: false),
                PublicReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_title_records", x => x.Id);
            });

        migrationBuilder.InsertData(
            schema: "griffy",
            table: "league_settings",
            columns: new[] { "Id", "RankingMinimumMatches", "RivalryMinimumMatches" },
            values: new object[] { new Guid("0193a000-0000-7000-8000-00000000f001"), 10, 10 });

        migrationBuilder.CreateIndex(
            name: "IX_title_records_ParticipantId",
            schema: "griffy",
            table: "title_records",
            column: "ParticipantId");

        migrationBuilder.CreateIndex(
            name: "IX_title_records_SeasonId",
            schema: "griffy",
            table: "title_records",
            column: "SeasonId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "league_settings",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "title_records",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "Category",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "FinishedAt",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "Bracket",
            schema: "griffy",
            table: "season_divisions");

        migrationBuilder.DropColumn(
            name: "TieId",
            schema: "griffy",
            table: "matches");
    }
}
