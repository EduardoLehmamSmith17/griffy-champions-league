using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128164307_Matches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "matches",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                DivisionId = table.Column<Guid>(type: "uuid", nullable: false),
                Stage = table.Column<int>(type: "integer", nullable: false),
                GroupName = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                Round = table.Column<int>(type: "integer", nullable: false),
                Leg = table.Column<int>(type: "integer", nullable: false),
                HomeId = table.Column<Guid>(type: "uuid", nullable: false),
                AwayId = table.Column<Guid>(type: "uuid", nullable: false),
                Deadline = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_matches", x => x.Id);
                table.ForeignKey(
                    name: "FK_matches_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "match_evidence",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Image = table.Column<byte[]>(type: "bytea", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_evidence", x => x.Id);
                table.ForeignKey(
                    name: "FK_match_evidence_matches_MatchId",
                    column: x => x.MatchId,
                    principalSchema: "griffy",
                    principalTable: "matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "match_result_events",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                Sequence = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                HomeGoals = table.Column<int>(type: "integer", nullable: true),
                AwayGoals = table.Column<int>(type: "integer", nullable: true),
                ShootoutWinnerId = table.Column<Guid>(type: "uuid", nullable: true),
                WalkoverWinnerId = table.Column<Guid>(type: "uuid", nullable: true),
                PublicReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                PrivateNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_result_events", x => x.Id);
                table.ForeignKey(
                    name: "FK_match_result_events_matches_MatchId",
                    column: x => x.MatchId,
                    principalSchema: "griffy",
                    principalTable: "matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_match_evidence_MatchId",
            schema: "griffy",
            table: "match_evidence",
            column: "MatchId");

        migrationBuilder.CreateIndex(
            name: "IX_match_result_events_MatchId_Sequence",
            schema: "griffy",
            table: "match_result_events",
            columns: new[] { "MatchId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_matches_SeasonId_DivisionId_Round",
            schema: "griffy",
            table: "matches",
            columns: new[] { "SeasonId", "DivisionId", "Round" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "match_evidence",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "match_result_events",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "matches",
            schema: "griffy");
    }
}
