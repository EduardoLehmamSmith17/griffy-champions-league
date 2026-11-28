using Griffy.Domain.Competition;
using Griffy.Domain.Matches;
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
        builder.HasIndex(m => new { m.SeasonId, m.DivisionId, m.Round });
        builder.HasOne<Season>().WithMany().HasForeignKey(m => m.SeasonId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(m => m.Current);
        builder.Ignore(m => m.State);
        builder.Ignore(m => m.OfficialResult);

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
        builder.HasIndex(e => e.MatchId);
        builder.HasOne<Match>().WithMany().HasForeignKey(e => e.MatchId).OnDelete(DeleteBehavior.Cascade);
    }
}
