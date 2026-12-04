using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203015841_EventScheduleAndTeams : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ClubsRules",
            schema: "griffy",
            table: "seasons",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "EventType",
            schema: "griffy",
            table: "seasons",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "ScheduleOverrides",
            schema: "griffy",
            table: "seasons",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ScheduledAt",
            schema: "griffy",
            table: "matches",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "teams",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ShortName = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                PrimaryColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                SecondaryColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                PlatformId = table.Column<Guid>(type: "uuid", nullable: false),
                CrestAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                IsDemo = table.Column<bool>(type: "boolean", nullable: false),
                ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_teams", x => x.Id);
                table.ForeignKey(
                    name: "FK_teams_assets_CrestAssetId",
                    column: x => x.CrestAssetId,
                    principalSchema: "griffy",
                    principalTable: "assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_teams_platforms_PlatformId",
                    column: x => x.PlatformId,
                    principalSchema: "griffy",
                    principalTable: "platforms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "roster_entries",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Role = table.Column<int>(type: "integer", nullable: false),
                JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LeftAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_roster_entries", x => x.Id);
                table.ForeignKey(
                    name: "FK_roster_entries_participants_ParticipantId",
                    column: x => x.ParticipantId,
                    principalSchema: "griffy",
                    principalTable: "participants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_roster_entries_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_roster_entries_teams_TeamId",
                    column: x => x.TeamId,
                    principalSchema: "griffy",
                    principalTable: "teams",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_matches_ScheduledAt",
            schema: "griffy",
            table: "matches",
            column: "ScheduledAt");

        migrationBuilder.CreateIndex(
            name: "IX_roster_entries_ParticipantId",
            schema: "griffy",
            table: "roster_entries",
            column: "ParticipantId");

        migrationBuilder.CreateIndex(
            name: "IX_roster_entries_SeasonId_ParticipantId",
            schema: "griffy",
            table: "roster_entries",
            columns: new[] { "SeasonId", "ParticipantId" },
            unique: true,
            filter: "\"LeftAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_roster_entries_SeasonId_TeamId",
            schema: "griffy",
            table: "roster_entries",
            columns: new[] { "SeasonId", "TeamId" });

        migrationBuilder.CreateIndex(
            name: "IX_roster_entries_TeamId",
            schema: "griffy",
            table: "roster_entries",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_teams_CrestAssetId",
            schema: "griffy",
            table: "teams",
            column: "CrestAssetId");

        migrationBuilder.CreateIndex(
            name: "IX_teams_Name",
            schema: "griffy",
            table: "teams",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_teams_PlatformId",
            schema: "griffy",
            table: "teams",
            column: "PlatformId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "roster_entries",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "teams",
            schema: "griffy");

        migrationBuilder.DropIndex(
            name: "IX_matches_ScheduledAt",
            schema: "griffy",
            table: "matches");

        migrationBuilder.DropColumn(
            name: "ClubsRules",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "EventType",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "ScheduleOverrides",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "ScheduledAt",
            schema: "griffy",
            table: "matches");
    }
}
