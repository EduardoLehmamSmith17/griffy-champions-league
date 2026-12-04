using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203010045_ModalityAndUltimateTeam : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Modality",
            schema: "griffy",
            table: "seasons",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "SquadRules",
            schema: "griffy",
            table: "seasons",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Kind",
            schema: "griffy",
            table: "match_evidence",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "ParticipantId",
            schema: "griffy",
            table: "match_evidence",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ultimate_teams",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                GameVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CrestAssetId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ultimate_teams", x => x.Id);
                table.ForeignKey(
                    name: "FK_ultimate_teams_assets_CrestAssetId",
                    column: x => x.CrestAssetId,
                    principalSchema: "griffy",
                    principalTable: "assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_ultimate_teams_game_versions_GameVersionId",
                    column: x => x.GameVersionId,
                    principalSchema: "griffy",
                    principalTable: "game_versions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ultimate_teams_participants_ParticipantId",
                    column: x => x.ParticipantId,
                    principalSchema: "griffy",
                    principalTable: "participants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ultimate_teams_CrestAssetId",
            schema: "griffy",
            table: "ultimate_teams",
            column: "CrestAssetId");

        migrationBuilder.CreateIndex(
            name: "IX_ultimate_teams_GameVersionId",
            schema: "griffy",
            table: "ultimate_teams",
            column: "GameVersionId");

        migrationBuilder.CreateIndex(
            name: "IX_ultimate_teams_ParticipantId_GameVersionId",
            schema: "griffy",
            table: "ultimate_teams",
            columns: new[] { "ParticipantId", "GameVersionId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ultimate_teams",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "Modality",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "SquadRules",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "Kind",
            schema: "griffy",
            table: "match_evidence");

        migrationBuilder.DropColumn(
            name: "ParticipantId",
            schema: "griffy",
            table: "match_evidence");
    }
}
