using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203185435_ParticipationRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "KeepActiveUntilFinished",
            schema: "griffy",
            table: "seasons",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "participation_claims",
            schema: "griffy",
            columns: table => new
            {
                PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Modality = table.Column<int>(type: "integer", nullable: false),
                ClaimedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_participation_claims", x => new { x.PersonId, x.SeasonId });
                table.ForeignKey(
                    name: "FK_participation_claims_participants_PersonId",
                    column: x => x.PersonId,
                    principalSchema: "griffy",
                    principalTable: "participants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_participation_claims_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_participation_claims_PersonId_Modality",
            schema: "griffy",
            table: "participation_claims",
            columns: new[] { "PersonId", "Modality" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_participation_claims_SeasonId",
            schema: "griffy",
            table: "participation_claims",
            column: "SeasonId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "participation_claims",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "KeepActiveUntilFinished",
            schema: "griffy",
            table: "seasons");
    }
}
