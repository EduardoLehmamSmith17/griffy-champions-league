using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261130144236_RegulationAuditBrand : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "LeagueName",
            schema: "griffy",
            table: "league_settings",
            type: "character varying(80)",
            maxLength: 80,
            nullable: false,
            defaultValue: "Griffy Champions League");

        migrationBuilder.AddColumn<string>(
            name: "Tagline",
            schema: "griffy",
            table: "league_settings",
            type: "character varying(140)",
            maxLength: 140,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Entity = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                EntityKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Fields = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Reference = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_audit_log", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "regulation_versions",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SeasonId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                Markdown = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FrozenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PublicReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_regulation_versions", x => x.Id);
            });

        migrationBuilder.UpdateData(
            schema: "griffy",
            table: "league_settings",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-00000000f001"),
            columns: new[] { "LeagueName", "Tagline" },
            values: new object[] { "Griffy Champions League", null });

        migrationBuilder.CreateIndex(
            name: "IX_audit_log_At",
            schema: "griffy",
            table: "audit_log",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_regulation_versions_SeasonId_Number",
            schema: "griffy",
            table: "regulation_versions",
            columns: new[] { "SeasonId", "Number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "regulation_versions",
            schema: "griffy");

        migrationBuilder.DropColumn(
            name: "LeagueName",
            schema: "griffy",
            table: "league_settings");

        migrationBuilder.DropColumn(
            name: "Tagline",
            schema: "griffy",
            table: "league_settings");
    }
}
