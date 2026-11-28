using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128052207_Competitions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "competition_templates",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Rules = table.Column<string>(type: "jsonb", nullable: false),
                Divisions = table.Column<string>(type: "jsonb", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_competition_templates", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "seasons",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Edition = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                GameVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                TimeZone = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                IsDemo = table.Column<bool>(type: "boolean", nullable: false),
                Rules = table.Column<string>(type: "jsonb", nullable: false),
                ClonedFromSeasonId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FrozenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FrozenConfig = table.Column<string>(type: "jsonb", nullable: true),
                FrozenConfigHash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_seasons", x => x.Id);
                table.ForeignKey(
                    name: "FK_seasons_game_versions_GameVersionId",
                    column: x => x.GameVersionId,
                    principalSchema: "griffy",
                    principalTable: "game_versions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "season_divisions",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Order = table.Column<int>(type: "integer", nullable: false),
                Config = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_season_divisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_season_divisions_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "platform_merges",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PlatformIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                PublicReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                DivisionId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_platform_merges", x => x.Id);
                table.ForeignKey(
                    name: "FK_platform_merges_season_divisions_DivisionId",
                    column: x => x.DivisionId,
                    principalSchema: "griffy",
                    principalTable: "season_divisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "registrations",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                PlatformId = table.Column<Guid>(type: "uuid", nullable: false),
                ClubEditionId = table.Column<Guid>(type: "uuid", nullable: true),
                DivisionId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_registrations", x => x.Id);
                table.ForeignKey(
                    name: "FK_registrations_season_divisions_DivisionId",
                    column: x => x.DivisionId,
                    principalSchema: "griffy",
                    principalTable: "season_divisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_competition_templates_Name",
            schema: "griffy",
            table: "competition_templates",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_platform_merges_DivisionId",
            schema: "griffy",
            table: "platform_merges",
            column: "DivisionId");

        migrationBuilder.CreateIndex(
            name: "IX_registrations_DivisionId_ParticipantId",
            schema: "griffy",
            table: "registrations",
            columns: new[] { "DivisionId", "ParticipantId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_season_divisions_SeasonId",
            schema: "griffy",
            table: "season_divisions",
            column: "SeasonId");

        migrationBuilder.CreateIndex(
            name: "IX_seasons_GameVersionId",
            schema: "griffy",
            table: "seasons",
            column: "GameVersionId");

        migrationBuilder.CreateIndex(
            name: "IX_seasons_Name_Edition",
            schema: "griffy",
            table: "seasons",
            columns: new[] { "Name", "Edition" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "competition_templates",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "platform_merges",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "registrations",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "season_divisions",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "seasons",
            schema: "griffy");
    }
}
