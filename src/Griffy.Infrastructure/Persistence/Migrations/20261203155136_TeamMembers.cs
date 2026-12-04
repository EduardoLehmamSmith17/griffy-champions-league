using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203155136_TeamMembers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "team_members",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Role = table.Column<int>(type: "integer", nullable: false),
                JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LeftAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_team_members", x => x.Id);
                table.ForeignKey(
                    name: "FK_team_members_participants_ParticipantId",
                    column: x => x.ParticipantId,
                    principalSchema: "griffy",
                    principalTable: "participants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_team_members_teams_TeamId",
                    column: x => x.TeamId,
                    principalSchema: "griffy",
                    principalTable: "teams",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_team_members_ParticipantId",
            schema: "griffy",
            table: "team_members",
            column: "ParticipantId",
            unique: true,
            filter: "\"LeftAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_team_members_TeamId",
            schema: "griffy",
            table: "team_members",
            column: "TeamId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "team_members",
            schema: "griffy");
    }
}
