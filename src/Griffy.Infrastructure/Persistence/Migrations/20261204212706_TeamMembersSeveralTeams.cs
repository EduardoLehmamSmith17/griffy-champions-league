using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204212706_TeamMembersSeveralTeams : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_team_members_ParticipantId",
            schema: "griffy",
            table: "team_members");

        migrationBuilder.CreateIndex(
            name: "IX_team_members_ParticipantId_TeamId",
            schema: "griffy",
            table: "team_members",
            columns: new[] { "ParticipantId", "TeamId" },
            unique: true,
            filter: "\"LeftAt\" IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_team_members_ParticipantId_TeamId",
            schema: "griffy",
            table: "team_members");

        migrationBuilder.CreateIndex(
            name: "IX_team_members_ParticipantId",
            schema: "griffy",
            table: "team_members",
            column: "ParticipantId",
            unique: true,
            filter: "\"LeftAt\" IS NULL");
    }
}
