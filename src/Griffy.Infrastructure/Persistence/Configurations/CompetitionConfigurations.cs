using System.Text.Json;
using System.Text.Json.Serialization;
using Griffy.Domain.Catalog;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Griffy.Infrastructure.Persistence.Configurations;

/// <summary>Engine parameters are stored as jsonb value objects (they are always read and replaced as a whole).</summary>
internal static class JsonValue
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static PropertyBuilder<T> AsJson<T>(this PropertyBuilder<T> property)
        where T : class?
    {
        var converter = new ValueConverter<T, string>(
            v => JsonSerializer.Serialize(v, Options),
            v => JsonSerializer.Deserialize<T>(v, Options)!);
        var comparer = new ValueComparer<T>(
            (a, b) => JsonSerializer.Serialize(a, Options) == JsonSerializer.Serialize(b, Options),
            v => JsonSerializer.Serialize(v, Options).GetHashCode(StringComparison.Ordinal),
            v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Options), Options)!);
        return property.HasConversion(converter, comparer).HasColumnType("jsonb");
    }
}

internal sealed class SeasonConfiguration : IEntityTypeConfiguration<Season>
{
    public void Configure(EntityTypeBuilder<Season> builder)
    {
        builder.ToTable("seasons");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(80).IsRequired();
        builder.Property(s => s.Edition).HasMaxLength(40).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(2000);
        builder.Property(s => s.TimeZone).HasMaxLength(60).IsRequired();
        builder.Property(s => s.Rules).AsJson().IsRequired();
        builder.Property(s => s.Modality).HasDefaultValue(Modality.RealClubs).HasSentinel((Modality)(-1));
        builder.Property(s => s.SquadRules).AsJson();
        builder.Property(s => s.EventType).HasDefaultValue(EventType.MultiDay).HasSentinel((EventType)(-1));
        builder.Property(s => s.ScheduleOverrides).AsJson();
        builder.Property(s => s.ClubsRules).AsJson();
        builder.Property(s => s.Qualification).AsJson();
        builder.Ignore(s => s.Schedule);
        builder.Property(s => s.FrozenConfig).HasColumnType("jsonb");
        builder.Property(s => s.FrozenConfigHash).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(s => new { s.Name, s.Edition }).IsUnique();
        builder.HasOne<GameVersion>().WithMany().HasForeignKey(s => s.GameVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(s => s.OwnsItsEvent);
        builder.Property(s => s.Role).HasDefaultValue(CompetitionRole.Main).HasSentinel((CompetitionRole)(-1));
        builder.HasIndex(s => s.EventId);
        builder.HasOne<LeagueEvent>().WithMany().HasForeignKey(s => s.EventId).OnDelete(DeleteBehavior.Restrict);

        builder.OwnsMany(s => s.Divisions, division =>
        {
            division.ToTable("season_divisions");
            division.WithOwner().HasForeignKey(d => d.SeasonId);
            division.HasKey(d => d.Id);
            division.Property(d => d.Id).ValueGeneratedNever();
            division.Property(d => d.Name).HasMaxLength(40).IsRequired();
            division.Property(d => d.Config).AsJson().IsRequired();
            division.Property(d => d.Groups).AsJson().IsRequired();
            division.Property(d => d.Bracket).AsJson().IsRequired();

            division.OwnsMany(d => d.Registrations, registration =>
            {
                registration.ToTable("registrations");
                registration.WithOwner().HasForeignKey("DivisionId");
                registration.HasKey(r => r.Id);
                registration.Property(r => r.Id).ValueGeneratedNever();
                registration.HasIndex("DivisionId", nameof(Registration.ParticipantId)).IsUnique();
            });
            division.Navigation(d => d.Registrations).UsePropertyAccessMode(PropertyAccessMode.Field);

            division.OwnsMany(d => d.PlatformMerges, merge =>
            {
                merge.ToTable("platform_merges");
                merge.WithOwner().HasForeignKey("DivisionId");
                merge.HasKey(m => m.Id);
                merge.Property(m => m.Id).ValueGeneratedNever();
                merge.Property(m => m.PublicReason).HasMaxLength(500).IsRequired();
            });
            division.Navigation(d => d.PlatformMerges).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        builder.Navigation(s => s.Divisions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SeasonDrawConfiguration : IEntityTypeConfiguration<SeasonDraw>
{
    public void Configure(EntityTypeBuilder<SeasonDraw> builder)
    {
        builder.ToTable("season_draws");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Algorithm).HasMaxLength(40).IsRequired();
        builder.Property(d => d.InputsCanonical).IsRequired();
        builder.Property(d => d.InputsHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(d => d.Commitment).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(d => d.Seed).HasMaxLength(64).IsFixedLength().IsRequired();
        // text, not jsonb: jsonb reorders keys and the public verifier compares the exact JSON.
        builder.Property(d => d.ResultJsonText).HasColumnName("ResultJson").HasColumnType("text").IsRequired();
        builder.Property(d => d.CancelReason).HasMaxLength(500);
        builder.Ignore(d => d.Result);
        builder.HasIndex(d => new { d.SeasonId, d.DivisionId, d.IsTest, d.Status });
        builder.HasOne<Season>().WithMany().HasForeignKey(d => d.SeasonId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CompetitionTemplateConfiguration : IEntityTypeConfiguration<CompetitionTemplate>
{
    public void Configure(EntityTypeBuilder<CompetitionTemplate> builder)
    {
        builder.ToTable("competition_templates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(80).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
        builder.Property(t => t.Rules).AsJson().IsRequired();
        builder.Property(t => t.Divisions).AsJson().IsRequired();
    }
}

internal sealed class LeagueEventConfiguration : IEntityTypeConfiguration<LeagueEvent>
{
    public void Configure(EntityTypeBuilder<LeagueEvent> builder)
    {
        builder.ToTable("events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).HasMaxLength(80).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Ignore(e => e.IsArchived);
    }
}

/// <summary>E4: organizer decisions about the slots of a final (declines and qualifier match winners).</summary>
internal sealed class FinalDecisionConfiguration : IEntityTypeConfiguration<FinalDecision>
{
    public void Configure(EntityTypeBuilder<FinalDecision> builder)
    {
        builder.ToTable("final_decisions");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.PublicNote).HasMaxLength(300).IsRequired();
        builder.Property(d => d.Tied).AsJson().IsRequired();
        builder.Ignore(d => d.IsActive);
        builder.HasIndex(d => d.FinalSeasonId);
        builder.HasOne<Season>().WithMany().HasForeignKey(d => d.FinalSeasonId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>E3: verifiable distributions between the parallels of an event (same storage rules as the draws).</summary>
internal sealed class EventDistributionConfiguration : IEntityTypeConfiguration<EventDistribution>
{
    public void Configure(EntityTypeBuilder<EventDistribution> builder)
    {
        builder.ToTable("event_distributions");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Algorithm).HasMaxLength(40).IsRequired();
        builder.Property(d => d.InputsCanonical).IsRequired();
        builder.Property(d => d.InputsHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(d => d.Commitment).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(d => d.Seed).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(d => d.ResultJsonText).HasColumnName("ResultJson").HasColumnType("text").IsRequired();
        builder.Property(d => d.PlatformsJson).HasColumnName("Platforms").HasColumnType("text").IsRequired();
        builder.Property(d => d.CancelReason).HasMaxLength(500);
        builder.Ignore(d => d.Result);
        builder.Ignore(d => d.Inputs);
        builder.Ignore(d => d.Platforms);
        builder.Ignore(d => d.IsClubDraw);
        builder.HasIndex(d => new { d.EventId, d.Status });
        builder.HasOne<LeagueEvent>().WithMany().HasForeignKey(d => d.EventId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>R9 (ADR-009): unique per person and championship (R2/R3) and per person and modality (R1).</summary>
internal sealed class ParticipationClaimConfiguration : IEntityTypeConfiguration<ParticipationClaim>
{
    public void Configure(EntityTypeBuilder<ParticipationClaim> builder)
    {
        builder.ToTable("participation_claims");
        builder.HasKey(c => new { c.PersonId, c.SeasonId });
        builder.HasIndex(c => new { c.PersonId, c.Modality }).IsUnique().HasDatabaseName(ParticipationClaim.OneActivePerModalityIndex);
        builder.HasIndex(c => c.SeasonId);
        builder.HasOne<Griffy.Domain.Participants.Participant>().WithMany().HasForeignKey(c => c.PersonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Season>().WithMany().HasForeignKey(c => c.SeasonId).OnDelete(DeleteBehavior.Cascade);
    }
}
