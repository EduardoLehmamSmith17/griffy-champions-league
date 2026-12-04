using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203032030_InvitesAndInbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "inbox_items",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InviteId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Payload = table.Column<string>(type: "jsonb", nullable: false),
                Image = table.Column<byte[]>(type: "bytea", nullable: true),
                SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PulledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Reason = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_inbox_items", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "invites",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                MaxUses = table.Column<int>(type: "integer", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_invites", x => x.Id);
                table.ForeignKey(
                    name: "FK_invites_seasons_SeasonId",
                    column: x => x.SeasonId,
                    principalSchema: "griffy",
                    principalTable: "seasons",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_invites_teams_TeamId",
                    column: x => x.TeamId,
                    principalSchema: "griffy",
                    principalTable: "teams",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_inbox_items_InviteId",
            schema: "griffy",
            table: "inbox_items",
            column: "InviteId");

        migrationBuilder.CreateIndex(
            name: "IX_inbox_items_Status_SubmittedAt",
            schema: "griffy",
            table: "inbox_items",
            columns: new[] { "Status", "SubmittedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_invites_SeasonId_TeamId",
            schema: "griffy",
            table: "invites",
            columns: new[] { "SeasonId", "TeamId" });

        migrationBuilder.CreateIndex(
            name: "IX_invites_TeamId",
            schema: "griffy",
            table: "invites",
            column: "TeamId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "inbox_items",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "invites",
            schema: "griffy");
    }
}
