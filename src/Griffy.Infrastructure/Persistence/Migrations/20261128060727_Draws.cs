using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128060727_Draws : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "DrawId",
            schema: "griffy",
            table: "season_divisions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Groups",
            schema: "griffy",
            table: "season_divisions",
            type: "jsonb",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<int>(
            name: "ClubSource",
            schema: "griffy",
            table: "registrations",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "season_draws",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                DivisionId = table.Column<Guid>(type: "uuid", nullable: false),
                IsTest = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Algorithm = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                InputsCanonical = table.Column<string>(type: "text", nullable: false),
                InputsHash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                Commitment = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                Seed = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                ResultJson = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_season_draws", x => x.Id);
                table.ForeignKey(
                    name: "FK_season_draws_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_season_draws_SeasonId_DivisionId_IsTest_Status",
            schema: "griffy",
            table: "season_draws",
            columns: new[] { "SeasonId", "DivisionId", "IsTest", "Status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "season_draws",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "DrawId",
            schema: "griffy",
            table: "season_divisions");

        migrationBuilder.DropColumn(
            name: "Groups",
            schema: "griffy",
            table: "season_divisions");

        migrationBuilder.DropColumn(
            name: "ClubSource",
            schema: "griffy",
            table: "registrations");
    }
}
