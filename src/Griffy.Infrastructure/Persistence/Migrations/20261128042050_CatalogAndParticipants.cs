using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Griffy.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128042050_CatalogAndParticipants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "griffy");

        migrationBuilder.CreateTable(
            name: "assets",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                StorageKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ContentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                Width = table.Column<int>(type: "integer", nullable: false),
                Height = table.Column<int>(type: "integer", nullable: false),
                ByteSize = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_assets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "game_versions",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                ShortName = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ReleaseYear = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_game_versions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "platforms",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_platforms", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "clubs",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                ShortName = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Country = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                League = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                Type = table.Column<int>(type: "integer", nullable: false),
                PrimaryColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                SecondaryColor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                CrestAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_clubs", x => x.Id);
                table.ForeignKey(
                    name: "FK_clubs_assets_CrestAssetId",
                    column: x => x.CrestAssetId,
                    principalSchema: "griffy",
                    principalTable: "assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "participants",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                PhotoAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                AdminNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                RegisteredAt = table.Column<DateOnly>(type: "date", nullable: false),
                IsDemo = table.Column<bool>(type: "boolean", nullable: false),
                PlatformIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_participants", x => x.Id);
                table.ForeignKey(
                    name: "FK_participants_assets_PhotoAssetId",
                    column: x => x.PhotoAssetId,
                    principalSchema: "griffy",
                    principalTable: "assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "platform_compatibility_groups",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GameVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                PlatformIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_platform_compatibility_groups", x => x.Id);
                table.ForeignKey(
                    name: "FK_platform_compatibility_groups_game_versions_GameVersionId",
                    column: x => x.GameVersionId,
                    principalSchema: "griffy",
                    principalTable: "game_versions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "club_editions",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ClubId = table.Column<Guid>(type: "uuid", nullable: false),
                GameVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                StarsTenths = table.Column<int>(type: "integer", nullable: false),
                Attack = table.Column<int>(type: "integer", nullable: true),
                Midfield = table.Column<int>(type: "integer", nullable: true),
                Defence = table.Column<int>(type: "integer", nullable: true),
                Overall = table.Column<int>(type: "integer", nullable: true),
                Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CollectedAt = table.Column<DateOnly>(type: "date", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_club_editions", x => x.Id);
                table.CheckConstraint("ck_club_editions_stars", "\"StarsTenths\" BETWEEN 5 AND 50 AND \"StarsTenths\" % 5 = 0");
                table.ForeignKey(
                    name: "FK_club_editions_clubs_ClubId",
                    column: x => x.ClubId,
                    principalSchema: "griffy",
                    principalTable: "clubs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_club_editions_game_versions_GameVersionId",
                    column: x => x.GameVersionId,
                    principalSchema: "griffy",
                    principalTable: "game_versions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "participant_identities",
            schema: "griffy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Value = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                PublicConsent = table.Column<bool>(type: "boolean", nullable: false),
                ParticipantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_participant_identities", x => x.Id);
                table.ForeignKey(
                    name: "FK_participant_identities_participants_ParticipantId",
                    column: x => x.ParticipantId,
                    principalSchema: "griffy",
                    principalTable: "participants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            schema: "griffy",
            table: "platforms",
            columns: new[] { "Id", "Code", "IsActive", "Name" },
            values: new object[,]
            {
                { new Guid("0193a000-0000-7000-8000-000000000001"), "PS5", true, "PlayStation 5" },
                { new Guid("0193a000-0000-7000-8000-000000000002"), "PS4", true, "PlayStation 4" },
                { new Guid("0193a000-0000-7000-8000-000000000003"), "XBOX_SERIES", true, "Xbox Series X|S" },
                { new Guid("0193a000-0000-7000-8000-000000000004"), "XBOX_ONE", true, "Xbox One" },
                { new Guid("0193a000-0000-7000-8000-000000000005"), "PC", true, "PC" },
                { new Guid("0193a000-0000-7000-8000-000000000006"), "SWITCH", true, "Nintendo Switch" },
                { new Guid("0193a000-0000-7000-8000-000000000007"), "SWITCH_2", true, "Nintendo Switch 2" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_assets_StorageKey",
            schema: "griffy",
            table: "assets",
            column: "StorageKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_club_editions_ClubId_GameVersionId",
            schema: "griffy",
            table: "club_editions",
            columns: new[] { "ClubId", "GameVersionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_club_editions_GameVersionId_StarsTenths",
            schema: "griffy",
            table: "club_editions",
            columns: new[] { "GameVersionId", "StarsTenths" });

        migrationBuilder.CreateIndex(
            name: "IX_clubs_CrestAssetId",
            schema: "griffy",
            table: "clubs",
            column: "CrestAssetId");

        migrationBuilder.CreateIndex(
            name: "IX_clubs_Name_Country",
            schema: "griffy",
            table: "clubs",
            columns: new[] { "Name", "Country" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_game_versions_ShortName",
            schema: "griffy",
            table: "game_versions",
            column: "ShortName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_participant_identities_ParticipantId",
            schema: "griffy",
            table: "participant_identities",
            column: "ParticipantId");

        migrationBuilder.CreateIndex(
            name: "IX_participants_DisplayName",
            schema: "griffy",
            table: "participants",
            column: "DisplayName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_participants_PhotoAssetId",
            schema: "griffy",
            table: "participants",
            column: "PhotoAssetId");

        migrationBuilder.CreateIndex(
            name: "IX_platform_compatibility_groups_GameVersionId",
            schema: "griffy",
            table: "platform_compatibility_groups",
            column: "GameVersionId");

        migrationBuilder.CreateIndex(
            name: "IX_platforms_Code",
            schema: "griffy",
            table: "platforms",
            column: "Code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "club_editions",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "participant_identities",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "platform_compatibility_groups",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "platforms",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "clubs",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "participants",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "game_versions",
            schema: "griffy");

        migrationBuilder.DropTable(
            name: "assets",
            schema: "griffy");
    }
}
