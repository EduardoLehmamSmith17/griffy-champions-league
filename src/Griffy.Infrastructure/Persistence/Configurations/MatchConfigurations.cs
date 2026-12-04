using Griffy.Domain.Announcements;
using Griffy.Domain.Audit;
using Griffy.Domain.Competition;
using Griffy.Domain.Honours;
using Griffy.Domain.Matches;
using Griffy.Domain.Regulations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Griffy.Infrastructure.Persistence.Configurations;

internal sealed class MatchConfiguration : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> builder)
    {
        builder.ToTable("matches");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.GroupName).HasMaxLength(4);
        builder.Property(m => m.TieId).HasMaxLength(12);
        builder.HasIndex(m => new { m.SeasonId, m.DivisionId, m.Round });
        builder.HasIndex(m => m.ScheduledAt);
        builder.HasOne<Season>().WithMany().HasForeignKey(m => m.SeasonId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(m => m.Current);
        builder.Ignore(m => m.State);
        builder.Ignore(m => m.OfficialResult);
        builder.Ignore(m => m.FirstRecordedAt);
        builder.Ignore(m => m.LastRecordedAt);

        // Append-only history (ADR-002): rows are only ever inserted.
        builder.OwnsMany(m => m.Events, e =>
        {
            e.ToTable("match_result_events");
            e.WithOwner().HasForeignKey(x => x.MatchId);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.PublicReason).HasMaxLength(500);
            e.Property(x => x.PrivateNote).HasMaxLength(500);
            e.HasIndex(x => new { x.MatchId, x.Sequence }).IsUnique();
        });
        builder.Navigation(m => m.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class MatchEvidenceConfiguration : IEntityTypeConfiguration<MatchEvidence>
{
    public void Configure(EntityTypeBuilder<MatchEvidence> builder)
    {
        builder.ToTable("match_evidence");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Url).HasMaxLength(500);
        builder.Property(e => e.Kind).HasDefaultValue(EvidenceKind.Result).HasSentinel((EvidenceKind)(-1));
        builder.HasIndex(e => e.MatchId);
        builder.HasOne<Match>().WithMany().HasForeignKey(e => e.MatchId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.ToTable("announcements");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Title).HasMaxLength(80);
        builder.Property(a => a.Body).HasMaxLength(500);
    }
}

internal sealed class TitleRecordConfiguration : IEntityTypeConfiguration<TitleRecord>
{
    public void Configure(EntityTypeBuilder<TitleRecord> builder)
    {
        builder.ToTable("title_records");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.SeasonLabel).HasMaxLength(140);
        builder.Property(t => t.DivisionName).HasMaxLength(40);
        builder.Property(t => t.GameVersion).HasMaxLength(80);
        builder.Property(t => t.PublicReason).HasMaxLength(500);
        builder.Property(t => t.RevokedReason).HasMaxLength(500);
        builder.HasIndex(t => t.SeasonId);
        builder.HasIndex(t => t.ParticipantId);
        builder.Ignore(t => t.IsActive);
    }
}

internal sealed class LeagueSettingsConfiguration : IEntityTypeConfiguration<LeagueSettings>
{
    public void Configure(EntityTypeBuilder<LeagueSettings> builder)
    {
        builder.ToTable("league_settings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.LeagueName).HasMaxLength(80);
        builder.Property(s => s.Tagline).HasMaxLength(140);
        builder.Property(s => s.Instagram).HasMaxLength(30);
        builder.Property(s => s.ContactEmail).HasMaxLength(254);
        builder.Property(s => s.FlaggedTerms).IsRequired();
        builder.HasData(new { Id = LeagueSettings.SingletonId, RivalryMinimumMatches = 10, RankingMinimumMatches = 10, LeagueName = LeagueSettings.DefaultLeagueName, FlaggedTerms = new List<string>() });
    }
}

internal sealed class PointPenaltyConfiguration : IEntityTypeConfiguration<PointPenalty>
{
    public void Configure(EntityTypeBuilder<PointPenalty> builder)
    {
        builder.ToTable("point_penalties");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicReason).HasMaxLength(500);
        builder.HasIndex(x => new { x.SeasonId, x.DivisionId });
        builder.Ignore(x => x.IsActive);
    }
}

internal sealed class RegulationVersionConfiguration : IEntityTypeConfiguration<RegulationVersion>
{
    public void Configure(EntityTypeBuilder<RegulationVersion> builder)
    {
        builder.ToTable("regulation_versions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Markdown).HasMaxLength(RegulationVersion.MaxLength);
        builder.Property(x => x.PublicReason).HasMaxLength(500);
        builder.HasIndex(x => new { x.SeasonId, x.Number }).IsUnique();
        builder.Ignore(x => x.IsFrozen);
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_log");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Entity).HasMaxLength(80);
        builder.Property(x => x.EntityKey).HasMaxLength(80);
        builder.Property(x => x.Action).HasMaxLength(20);
        builder.Property(x => x.Fields).HasMaxLength(1000);
        builder.Property(x => x.Reference).HasMaxLength(40);
        builder.HasIndex(x => x.At);
    }
}
