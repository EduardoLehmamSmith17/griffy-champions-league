using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203025128_MatchSheetsAndAllStars : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "all_star_selections",
            schema: "griffy",
            columns: table => new
            {
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Players = table.Column<string>(type: "jsonb", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_all_star_selections", x => x.SeasonId);
                table.ForeignKey(
                    name: "FK_all_star_selections_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "match_sheets",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Lines = table.Column<string>(type: "jsonb", nullable: false),
                HomeOwnGoals = table.Column<int>(type: "integer", nullable: false),
                AwayOwnGoals = table.Column<int>(type: "integer", nullable: false),
                ManOfTheMatchId = table.Column<Guid>(type: "uuid", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_sheets", x => x.Id);
                table.ForeignKey(
                    name: "FK_match_sheets_matches_MatchId",
                    column: x => x.MatchId,
                    principalSchema: "griffy",
                    principalTable: "matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_match_sheets_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_match_sheets_MatchId",
            schema: "griffy",
            table: "match_sheets",
            column: "MatchId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_match_sheets_SeasonId",
            schema: "griffy",
            table: "match_sheets",
            column: "SeasonId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "all_star_selections",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "match_sheets",
            schema: "griffy");
    }
}
