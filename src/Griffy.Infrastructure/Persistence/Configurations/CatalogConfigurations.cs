using Griffy.Domain.Assets;
using Griffy.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Griffy.Infrastructure.Persistence.Configurations;

internal sealed class PlatformConfiguration : IEntityTypeConfiguration<Platform>
{
    /// <summary>Initial platforms (DP-04: one per console). Editable by the organizer afterwards.</summary>
    public static readonly (Guid Id, string Code, string Name)[] Seed =
    [
        (new Guid("0193a000-0000-7000-8000-000000000001"), "PS5", "PlayStation 5"),
        (new Guid("0193a000-0000-7000-8000-000000000002"), "PS4", "PlayStation 4"),
        (new Guid("0193a000-0000-7000-8000-000000000003"), "XBOX_SERIES", "Xbox Series X|S"),
        (new Guid("0193a000-0000-7000-8000-000000000004"), "XBOX_ONE", "Xbox One"),
        (new Guid("0193a000-0000-7000-8000-000000000005"), "PC", "PC"),
        (new Guid("0193a000-0000-7000-8000-000000000006"), "SWITCH", "Nintendo Switch"),
        (new Guid("0193a000-0000-7000-8000-000000000007"), "SWITCH_2", "Nintendo Switch 2"),
    ];

    public void Configure(EntityTypeBuilder<Platform> builder)
    {
        builder.ToTable("platforms");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Code).HasMaxLength(20).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(40).IsRequired();
        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasData(Seed.Select(s => Platform.Create(s.Id, s.Code, s.Name)));
    }
}

internal sealed class GameVersionConfiguration : IEntityTypeConfiguration<GameVersion>
{
    public void Configure(EntityTypeBuilder<GameVersion> builder)
    {
        builder.ToTable("game_versions");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Name).HasMaxLength(80).IsRequired();
        builder.Property(v => v.ShortName).HasMaxLength(20).IsRequired();
        builder.HasIndex(v => v.ShortName).IsUnique();
        builder.OwnsMany(v => v.CompatibilityGroups, group =>
        {
            group.ToTable("platform_compatibility_groups");
            group.WithOwner().HasForeignKey(g => g.GameVersionId);
            group.HasKey(g => g.Id);
            group.Property(g => g.Name).HasMaxLength(60).IsRequired();
            group.Property(g => g.PlatformIds).IsRequired();
        });
        builder.Navigation(v => v.CompatibilityGroups).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ClubConfiguration : IEntityTypeConfiguration<Club>
{
    public void Configure(EntityTypeBuilder<Club> builder)
    {
        builder.ToTable("clubs");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(80).IsRequired();
        builder.Property(c => c.ShortName).HasMaxLength(20);
        builder.Property(c => c.Country).HasMaxLength(60);
        builder.Property(c => c.League).HasMaxLength(80);
        builder.Property(c => c.PrimaryColor).HasMaxLength(7).IsRequired();
        builder.Property(c => c.SecondaryColor).HasMaxLength(7);
        builder.HasIndex(c => new { c.Name, c.Country }).IsUnique().AreNullsDistinct(false);
        builder.HasOne<Asset>().WithMany().HasForeignKey(c => c.CrestAssetId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class ClubEditionConfiguration : IEntityTypeConfiguration<ClubEdition>
{
    public void Configure(EntityTypeBuilder<ClubEdition> builder)
    {
        builder.ToTable("club_editions", t =>
            t.HasCheckConstraint("ck_club_editions_stars", "\"StarsTenths\" BETWEEN 5 AND 50 AND \"StarsTenths\" % 5 = 0"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Source).HasMaxLength(200).IsRequired();
        builder.HasIndex(e => new { e.ClubId, e.GameVersionId }).IsUnique();
        builder.HasIndex(e => new { e.GameVersionId, e.StarsTenths });
        builder.HasOne<Club>().WithMany().HasForeignKey(e => e.ClubId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GameVersion>().WithMany().HasForeignKey(e => e.GameVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("assets");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.StorageKey).HasMaxLength(200).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(40).IsRequired();
        builder.Property(a => a.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasIndex(a => a.StorageKey).IsUnique();
    }
}
