using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203202132_Finals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DivisionLevel",
            schema: "griffy",
            table: "seasons",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Qualification",
            schema: "griffy",
            table: "seasons",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "QualificationComplete",
            schema: "griffy",
            table: "seasons",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "Promotion",
            schema: "griffy",
            table: "events",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "Relegation",
            schema: "griffy",
            table: "events",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "final_decisions",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FinalSeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                Tied = table.Column<string>(type: "jsonb", nullable: false),
                PublicNote = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_final_decisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_final_decisions_seasons_FinalSeasonId",
                    column: x => x.FinalSeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_final_decisions_FinalSeasonId",
            schema: "griffy",
            table: "final_decisions",
            column: "FinalSeasonId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "final_decisions",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "DivisionLevel",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "Qualification",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "QualificationComplete",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "Promotion",
            schema: "griffy",
            table: "events");

        migrationBuilder.DropColumn(
            name: "Relegation",
            schema: "griffy",
            table: "events");
    }
}
