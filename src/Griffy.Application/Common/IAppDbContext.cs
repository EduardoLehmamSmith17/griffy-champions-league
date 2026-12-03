using Griffy.Domain.Announcements;
using Griffy.Domain.Assets;
using Griffy.Domain.Audit;
using Griffy.Domain.Catalog;
using Griffy.Domain.Competition;
using Griffy.Domain.Draw;
using Griffy.Domain.Honours;
using Griffy.Domain.Matches;
using Griffy.Domain.Participants;
using Griffy.Domain.Regulations;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Common;

/// <summary>Persistence seam used by use cases. Implemented by the EF Core context in Infrastructure.</summary>
public interface IAppDbContext
{
    DbSet<Platform> Platforms { get; }

    DbSet<GameVersion> GameVersions { get; }

    DbSet<Club> Clubs { get; }

    DbSet<ClubEdition> ClubEditions { get; }

    DbSet<Participant> Participants { get; }

    DbSet<UltimateTeam> UltimateTeams { get; }

    DbSet<Griffy.Domain.Teams.Team> Teams { get; }

    DbSet<Griffy.Domain.Teams.RosterEntry> RosterEntries { get; }

    DbSet<Griffy.Domain.Teams.TeamMember> TeamMembers { get; }

    DbSet<Griffy.Domain.Teams.MatchSheet> MatchSheets { get; }

    DbSet<Griffy.Domain.Teams.AllStarSelection> AllStarSelections { get; }

    DbSet<Griffy.Domain.Inbox.Invite> Invites { get; }

    DbSet<Griffy.Domain.Inbox.InboxItem> InboxItems { get; }

    DbSet<Griffy.Domain.Inbox.MatchCheckIn> MatchCheckIns { get; }

    DbSet<Asset> Assets { get; }

    DbSet<Season> Seasons { get; }

    DbSet<LeagueEvent> Events { get; }

    DbSet<ParticipationClaim> ParticipationClaims { get; }

    DbSet<CompetitionTemplate> CompetitionTemplates { get; }

    DbSet<SeasonDraw> SeasonDraws { get; }

    DbSet<EventDistribution> EventDistributions { get; }

    DbSet<FinalDecision> FinalDecisions { get; }

    DbSet<Match> Matches { get; }

    DbSet<MatchEvidence> MatchEvidence { get; }

    DbSet<PointPenalty> PointPenalties { get; }

    DbSet<Announcement> Announcements { get; }

    DbSet<TitleRecord> TitleRecords { get; }

    DbSet<LeagueSettings> LeagueSettings { get; }

    DbSet<RegulationVersion> RegulationVersions { get; }

    DbSet<AuditEntry> AuditEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
