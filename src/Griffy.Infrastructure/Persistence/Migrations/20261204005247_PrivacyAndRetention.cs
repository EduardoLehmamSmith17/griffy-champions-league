using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204005247_PrivacyAndRetention : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AnonymizedAt",
            schema: "griffy",
            table: "participants",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ContactEmail",
            schema: "griffy",
            table: "league_settings",
            type: "character varying(254)",
            maxLength: 254,
            nullable: true);

        migrationBuilder.AddColumn<List<string>>(
            name: "FlaggedTerms",
            schema: "griffy",
            table: "league_settings",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'::text[]");

        migrationBuilder.UpdateData(
            schema: "griffy",
            table: "league_settings",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-00000000f001"),
            columns: new[] { "ContactEmail", "FlaggedTerms" },
            values: new object[] { null, new List<string>() });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AnonymizedAt",
            schema: "griffy",
            table: "participants");

        migrationBuilder.DropColumn(
            name: "ContactEmail",
            schema: "griffy",
            table: "league_settings");

        migrationBuilder.DropColumn(
            name: "FlaggedTerms",
            schema: "griffy",
            table: "league_settings");
    }
}
