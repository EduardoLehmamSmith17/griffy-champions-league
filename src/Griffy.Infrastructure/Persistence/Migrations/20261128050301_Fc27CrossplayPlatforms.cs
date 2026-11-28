using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128050301_Fc27CrossplayPlatforms : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            schema: "griffy",
            table: "platforms",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-000000000002"));

        migrationBuilder.DeleteData(
            schema: "griffy",
            table: "platforms",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-000000000004"));

        migrationBuilder.DeleteData(
            schema: "griffy",
            table: "platforms",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-000000000006"));

        migrationBuilder.DeleteData(
            schema: "griffy",
            table: "platforms",
            keyColumn: "Id",
            keyValue: new Guid("0193a000-0000-7000-8000-000000000007"));

        // Remove references to the deleted platforms (uuid[] columns have no foreign keys).
        const string removed = "ARRAY['0193a000-0000-7000-8000-000000000002','0193a000-0000-7000-8000-000000000004','0193a000-0000-7000-8000-000000000006','0193a000-0000-7000-8000-000000000007']::uuid[]";
        migrationBuilder.Sql($"""
            UPDATE griffy.participants
               SET "PlatformIds" = ARRAY(SELECT unnest("PlatformIds") EXCEPT SELECT unnest({removed}));
            UPDATE griffy.platform_compatibility_groups
               SET "PlatformIds" = ARRAY(SELECT unnest("PlatformIds") EXCEPT SELECT unnest({removed}));
            DELETE FROM griffy.platform_compatibility_groups WHERE cardinality("PlatformIds") < 2;
            """);

        // EA SPORTS FC 27 with the PS5 cross-play group (PS5, Xbox Series X|S, PC). Skipped if "FC 27" already exists.
        migrationBuilder.Sql("""
            INSERT INTO griffy.game_versions ("Id", "Name", "ShortName", "ReleaseYear", "Status")
            VALUES ('0193a000-0000-7000-8000-000000000127', 'EA SPORTS FC 27', 'FC 27', 2026, 0)
            ON CONFLICT ("ShortName") DO NOTHING;
            INSERT INTO griffy.platform_compatibility_groups ("Id", "GameVersionId", "Name", "PlatformIds")
            SELECT '0193a000-0000-7000-8000-000000001127', '0193a000-0000-7000-8000-000000000127', 'Geração atual (crossplay)',
                   ARRAY['0193a000-0000-7000-8000-000000000001','0193a000-0000-7000-8000-000000000003','0193a000-0000-7000-8000-000000000005']::uuid[]
            WHERE EXISTS (SELECT 1 FROM griffy.game_versions WHERE "Id" = '0193a000-0000-7000-8000-000000000127')
              AND NOT EXISTS (SELECT 1 FROM griffy.platform_compatibility_groups WHERE "GameVersionId" = '0193a000-0000-7000-8000-000000000127');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DELETE FROM griffy.game_versions WHERE "Id" = '0193a000-0000-7000-8000-000000000127';""");

        migrationBuilder.InsertData(
            schema: "griffy",
            table: "platforms",
            columns: new[] { "Id", "Code", "IsActive", "Name" },
            values: new object[,]
            {
                { new Guid("0193a000-0000-7000-8000-000000000002"), "PS4", true, "PlayStation 4" },
                { new Guid("0193a000-0000-7000-8000-000000000004"), "XBOX_ONE", true, "Xbox One" },
                { new Guid("0193a000-0000-7000-8000-000000000006"), "SWITCH", true, "Nintendo Switch" },
                { new Guid("0193a000-0000-7000-8000-000000000007"), "SWITCH_2", true, "Nintendo Switch 2" }
            });
    }
}
