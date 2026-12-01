using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201015509_BrandLogoInstagram : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Instagram",
            schema: "griffy",
            table: "league_settings",
            type: "character varying(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LogoAssetId",
            schema: "griffy",
            table: "league_settings",
            type: "uuid",
            nullable: true);

        migrationBuilder.UpdateData(
            schema: "griffy",
            table: "league_settings",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-00000000f001"),
            columns: new[] { "Instagram", "LogoAssetId" },
            values: new object[] { null, null });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Instagram",
            schema: "griffy",
            table: "league_settings");

        migrationBuilder.DropColumn(
            name: "LogoAssetId",
            schema: "griffy",
            table: "league_settings");
    }
}
