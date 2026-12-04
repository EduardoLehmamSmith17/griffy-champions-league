using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203194459_Distributions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ClubPool",
            schema: "griffy",
            table: "events",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "event_distributions",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Algorithm = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                InputsCanonical = table.Column<string>(type: "text", nullable: false),
                InputsHash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                Commitment = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                Seed = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                ResultJson = table.Column<string>(type: "text", nullable: false),
                Platforms = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_event_distributions", x => x.Id);
                table.ForeignKey(
                    name: "FK_event_distributions_events_EventId",
                    column: x => x.EventId,
                    principalSchema: "griffy",
                    principalTable: "events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_event_distributions_EventId_Status",
            schema: "griffy",
            table: "event_distributions",
            columns: new[] { "EventId", "Status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "event_distributions",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "ClubPool",
            schema: "griffy",
            table: "events");
    }
}
