using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128232924_SoftDelete : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ArchivedAt",
            schema: "griffy",
            table: "seasons",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ArchivedAt",
            schema: "griffy",
            table: "competition_templates",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ArchivedAt",
            schema: "griffy",
            table: "announcements",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ArchivedAt",
            schema: "griffy",
            table: "seasons");

        migrationBuilder.DropColumn(
            name: "ArchivedAt",
            schema: "griffy",
            table: "competition_templates");

        migrationBuilder.DropColumn(
            name: "ArchivedAt",
            schema: "griffy",
            table: "announcements");
    }
}
