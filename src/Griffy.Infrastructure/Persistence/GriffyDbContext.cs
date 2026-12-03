using Griffy.Application.Common;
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

namespace Griffy.Infrastructure.Persistence;

public sealed class GriffyDbContext(DbContextOptions<GriffyDbContext> options) : DbContext(options), IAppDbContext
{
    public const string Schema = "griffy";

    public DbSet<Platform> Platforms => Set<Platform>();

    public DbSet<GameVersion> GameVersions => Set<GameVersion>();

    public DbSet<Club> Clubs => Set<Club>();

    public DbSet<ClubEdition> ClubEditions => Set<ClubEdition>();

    public DbSet<Participant> Participants => Set<Participant>();

    public DbSet<UltimateTeam> UltimateTeams => Set<UltimateTeam>();

    public DbSet<Griffy.Domain.Teams.Team> Teams => Set<Griffy.Domain.Teams.Team>();

    public DbSet<Griffy.Domain.Teams.RosterEntry> RosterEntries => Set<Griffy.Domain.Teams.RosterEntry>();

    public DbSet<Griffy.Domain.Teams.TeamMember> TeamMembers => Set<Griffy.Domain.Teams.TeamMember>();

    public DbSet<Griffy.Domain.Teams.MatchSheet> MatchSheets => Set<Griffy.Domain.Teams.MatchSheet>();

    public DbSet<Griffy.Domain.Teams.AllStarSelection> AllStarSelections => Set<Griffy.Domain.Teams.AllStarSelection>();

    public DbSet<Griffy.Domain.Inbox.Invite> Invites => Set<Griffy.Domain.Inbox.Invite>();

    public DbSet<Griffy.Domain.Inbox.InboxItem> InboxItems => Set<Griffy.Domain.Inbox.InboxItem>();

    public DbSet<Griffy.Domain.Inbox.MatchCheckIn> MatchCheckIns => Set<Griffy.Domain.Inbox.MatchCheckIn>();

    public DbSet<Asset> Assets => Set<Asset>();

    public DbSet<Season> Seasons => Set<Season>();

    public DbSet<CompetitionTemplate> CompetitionTemplates => Set<CompetitionTemplate>();

    public DbSet<SeasonDraw> SeasonDraws => Set<SeasonDraw>();

    public DbSet<Match> Matches => Set<Match>();

    public DbSet<MatchEvidence> MatchEvidence => Set<MatchEvidence>();

    public DbSet<PointPenalty> PointPenalties => Set<PointPenalty>();

    public DbSet<Announcement> Announcements => Set<Announcement>();

    public DbSet<TitleRecord> TitleRecords => Set<TitleRecord>();

    public DbSet<LeagueSettings> LeagueSettings => Set<LeagueSettings>();

    public DbSet<RegulationVersion> RegulationVersions => Set<RegulationVersion>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GriffyDbContext).Assembly);
    }
}
