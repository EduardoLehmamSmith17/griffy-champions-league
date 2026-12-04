using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203041033_PublicFlows : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_invites_teams_TeamId",
            schema: "griffy",
            table: "invites");

        migrationBuilder.DropIndex(
            name: "IX_invites_TeamId",
            schema: "griffy",
            table: "invites");

        migrationBuilder.AddColumn<Guid>(
            name: "ParentId",
            schema: "griffy",
            table: "invites",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "Automatic",
            schema: "griffy",
            table: "inbox_items",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "MatchId",
            schema: "griffy",
            table: "inbox_items",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReportedAt",
            schema: "griffy",
            table: "inbox_items",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "match_check_ins",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                CompetitorId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_match_check_ins", x => x.Id);
                table.ForeignKey(
                    name: "FK_match_check_ins_matches_MatchId",
                    column: x => x.MatchId,
                    principalSchema: "griffy",
                    principalTable: "matches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_invites_ParentId",
            schema: "griffy",
            table: "invites",
            column: "ParentId");

        migrationBuilder.CreateIndex(
            name: "IX_inbox_items_MatchId",
            schema: "griffy",
            table: "inbox_items",
            column: "MatchId");

        migrationBuilder.CreateIndex(
            name: "IX_match_check_ins_MatchId_CompetitorId",
            schema: "griffy",
            table: "match_check_ins",
            columns: new[] { "MatchId", "CompetitorId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "match_check_ins",
            schema: "griffy");

        migrationBuilder.DropIndex(
            name: "IX_invites_ParentId",
            schema: "griffy",
            table: "invites");

        migrationBuilder.DropIndex(
            name: "IX_inbox_items_MatchId",
            schema: "griffy",
            table: "inbox_items");

        migrationBuilder.DropColumn(
            name: "ParentId",
            schema: "griffy",
            table: "invites");

        migrationBuilder.DropColumn(
            name: "Automatic",
            schema: "griffy",
            table: "inbox_items");

        migrationBuilder.DropColumn(
            name: "MatchId",
            schema: "griffy",
            table: "inbox_items");

        migrationBuilder.DropColumn(
            name: "ReportedAt",
            schema: "griffy",
            table: "inbox_items");

        migrationBuilder.CreateIndex(
            name: "IX_invites_TeamId",
            schema: "griffy",
            table: "invites",
            column: "TeamId");

        migrationBuilder.AddForeignKey(
            name: "FK_invites_teams_TeamId",
            schema: "griffy",
            table: "invites",
            column: "TeamId",
            principalSchema: "griffy",
            principalTable: "teams",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }
}
