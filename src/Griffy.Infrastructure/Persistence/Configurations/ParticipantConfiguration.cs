using Griffy.Domain.Assets;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Griffy.Infrastructure.Persistence.Configurations;

internal sealed class ParticipantConfiguration : IEntityTypeConfiguration<Participant>
{
    public void Configure(EntityTypeBuilder<Participant> builder)
    {
        builder.ToTable("participants");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.DisplayName).HasMaxLength(40).IsRequired();
        builder.Property(p => p.FullName).HasMaxLength(120);
        builder.Property(p => p.AdminNotes).HasMaxLength(2000);
        builder.Property(p => p.PlatformIds).IsRequired();
        builder.HasIndex(p => p.DisplayName).IsUnique();
        builder.HasOne<Asset>().WithMany().HasForeignKey(p => p.PhotoAssetId).OnDelete(DeleteBehavior.SetNull);
        builder.OwnsMany(p => p.Identities, identity =>
        {
            identity.ToTable("participant_identities");
            identity.WithOwner().HasForeignKey("ParticipantId");
            identity.HasKey(i => i.Id);
            identity.Property(i => i.Id).ValueGeneratedNever();
            identity.Property(i => i.Value).HasMaxLength(64).IsRequired();
        });
        builder.Navigation(p => p.Identities).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>D13: one optional Ultimate Team per player and game version.</summary>
internal sealed class UltimateTeamConfiguration : IEntityTypeConfiguration<UltimateTeam>
{
    public void Configure(EntityTypeBuilder<UltimateTeam> builder)
    {
        builder.ToTable("ultimate_teams");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(UltimateTeam.MaxNameLength).IsRequired();
        builder.HasIndex(t => new { t.ParticipantId, t.GameVersionId }).IsUnique();
        builder.HasOne<Participant>().WithMany().HasForeignKey(t => t.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Griffy.Domain.Catalog.GameVersion>().WithMany().HasForeignKey(t => t.GameVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Asset>().WithMany().HasForeignKey(t => t.CrestAssetId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Griffy.Domain.Teams.Team>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Teams.Team> builder)
    {
        builder.ToTable("teams");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(40).IsRequired();
        builder.Property(t => t.ShortName).HasMaxLength(5).IsRequired();
        builder.Property(t => t.PrimaryColor).HasMaxLength(7).IsRequired();
        builder.Property(t => t.SecondaryColor).HasMaxLength(7);
        builder.HasIndex(t => t.Name).IsUnique();
        builder.HasOne<Griffy.Domain.Catalog.Platform>().WithMany().HasForeignKey(t => t.PlatformId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Asset>().WithMany().HasForeignKey(t => t.CrestAssetId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class RosterEntryConfiguration : IEntityTypeConfiguration<Griffy.Domain.Teams.RosterEntry>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Teams.RosterEntry> builder)
    {
        builder.ToTable("roster_entries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Ignore(e => e.IsActive);
        builder.HasIndex(e => new { e.SeasonId, e.TeamId });
        builder.HasIndex(e => e.ParticipantId);

        // D14: one team per player in a championship, guaranteed by the database too.
        builder.HasIndex(e => new { e.SeasonId, e.ParticipantId }).IsUnique().HasFilter("\"LeftAt\" IS NULL");
        builder.HasOne<Griffy.Domain.Competition.Season>().WithMany().HasForeignKey(e => e.SeasonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Griffy.Domain.Teams.Team>().WithMany().HasForeignKey(e => e.TeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Participant>().WithMany().HasForeignKey(e => e.ParticipantId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Permanent Pro Clubs squads: one active team per player, guaranteed by the database too.</summary>
internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<Griffy.Domain.Teams.TeamMember>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Teams.TeamMember> builder)
    {
        builder.ToTable("team_members");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Ignore(m => m.IsActive);
        builder.HasIndex(m => m.TeamId);
        // DP-58: several teams per player, but one active membership per team.
        builder.HasIndex(m => new { m.ParticipantId, m.TeamId }).IsUnique().HasFilter("\"LeftAt\" IS NULL");
        builder.HasOne<Griffy.Domain.Teams.Team>().WithMany().HasForeignKey(m => m.TeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Participant>().WithMany().HasForeignKey(m => m.ParticipantId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>D17: one sheet per match (lineups and individual numbers stored as jsonb).</summary>
internal sealed class MatchSheetConfiguration : IEntityTypeConfiguration<Griffy.Domain.Teams.MatchSheet>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Teams.MatchSheet> builder)
    {
        builder.ToTable("match_sheets");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Lines).AsJson().IsRequired();
        builder.HasIndex(s => s.MatchId).IsUnique();
        builder.HasIndex(s => s.SeasonId);
        builder.HasOne<Griffy.Domain.Matches.Match>().WithMany().HasForeignKey(s => s.MatchId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Griffy.Domain.Competition.Season>().WithMany().HasForeignKey(s => s.SeasonId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>D17: the organizer's team of the championship (one per season).</summary>
internal sealed class AllStarSelectionConfiguration : IEntityTypeConfiguration<Griffy.Domain.Teams.AllStarSelection>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Teams.AllStarSelection> builder)
    {
        builder.ToTable("all_star_selections");
        builder.HasKey(s => s.SeasonId);
        builder.Property(s => s.SeasonId).ValueGeneratedNever();
        builder.Property(s => s.Players).AsJson().IsRequired();
        builder.HasOne<Griffy.Domain.Competition.Season>().WithMany().HasForeignKey(s => s.SeasonId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>ADR-007: invite registry (the signed token itself is never stored).</summary>
internal sealed class InviteConfiguration : IEntityTypeConfiguration<Griffy.Domain.Inbox.Invite>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Inbox.Invite> builder)
    {
        builder.ToTable("invites");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.HasIndex(i => new { i.SeasonId, i.TeamId });
        builder.HasIndex(i => i.ParentId);
        builder.HasOne<Griffy.Domain.Competition.Season>().WithMany().HasForeignKey(i => i.SeasonId).OnDelete(DeleteBehavior.Restrict);
        // TeamId is a Clubs team (captain/player links) or a participant (competitor links in 1x1 and Ultimate Team):
        // no foreign key, the service checks the registration in the championship.
    }
}

/// <summary>ADR-007: pulled submissions (private; never part of a public read model).</summary>
internal sealed class InboxItemConfiguration : IEntityTypeConfiguration<Griffy.Domain.Inbox.InboxItem>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Inbox.InboxItem> builder)
    {
        builder.ToTable("inbox_items");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(i => i.Reason).HasMaxLength(400);
        builder.HasIndex(i => new { i.Status, i.SubmittedAt });
        builder.HasIndex(i => i.MatchId);
        builder.HasIndex(i => i.InviteId); // no foreign key: a refused item may name an invite this machine never made
    }
}

/// <summary>D18 check-ins (one per competitor and match).</summary>
internal sealed class MatchCheckInConfiguration : IEntityTypeConfiguration<Griffy.Domain.Inbox.MatchCheckIn>
{
    public void Configure(EntityTypeBuilder<Griffy.Domain.Inbox.MatchCheckIn> builder)
    {
        builder.ToTable("match_check_ins");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasIndex(c => new { c.MatchId, c.CompetitorId }).IsUnique();
        builder.HasOne<Griffy.Domain.Matches.Match>().WithMany().HasForeignKey(c => c.MatchId).OnDelete(DeleteBehavior.Cascade);
    }
}

