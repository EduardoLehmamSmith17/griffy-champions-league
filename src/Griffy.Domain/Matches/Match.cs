using Griffy.Domain.Common;
using Griffy.Domain.Competition.Engine;

namespace Griffy.Domain.Matches;

public enum MatchStage
{
    Group = 0,
    League = 1,
    Knockout = 2,
}

/// <summary>Derived from the event history (never stored as a mutable column).</summary>
public enum MatchState
{
    Scheduled = 0,
    Confirmed = 1,
    Walkover = 2,
    Voided = 3,

    /// <summary>Fixed result: both lose 0 x 3 (and lose points in the table).</summary>
    DoubleDefeat = 4,

    /// <summary>Anti-game ("segurar o resultado"): the offender loses 1 x 0.</summary>
    Forfeit = 5,
}

public enum ResultEventType
{
    Confirmed = 0,
    Corrected = 1,
    Walkover = 2,
    Voided = 3,
    DoubleDefeat = 4,
    Forfeit = 5,
}

/// <summary>
/// A fixture. Its result is the append-only list of <see cref="ResultEvent"/> (ADR-002): nothing is ever updated or
/// deleted; corrections, walkovers and voids are new events with a public reason (D7).
/// </summary>
public sealed class Match
{
    private readonly List<ResultEvent> _events = [];

    private Match()
    {
    }

    public Guid Id { get; private set; }

    public Guid SeasonId { get; private set; }

    public Guid DivisionId { get; private set; }

    public MatchStage Stage { get; private set; }

    public string? GroupName { get; private set; }

    public int Round { get; private set; }

    public int Leg { get; private set; }

    public Guid HomeId { get; private set; }

    public Guid AwayId { get; private set; }

    public DateOnly? Deadline { get; private set; }

    /// <summary>D16: kick-off time (UTC). Null while the organizer has not set it (long events of MVP 1 use only the deadline).</summary>
    public DateTimeOffset? ScheduledAt { get; private set; }

    /// <summary>Knockout tie this match belongs to (bracket id such as "R1-2"); null outside the knockout.</summary>
    public string? TieId { get; private set; }

    /// <summary>History in recording order. The database does not guarantee load order, so always sort by sequence.</summary>
    public IReadOnlyList<ResultEvent> Events => [.. _events.OrderBy(e => e.Sequence)];

    public static Match Schedule(Guid seasonId, Guid divisionId, MatchStage stage, string? group, int round, int leg, Guid home, Guid away, DateOnly? deadline, string? tieId = null)
    {
        if (home == away)
        {
            throw new DomainValidationException("match", "Um jogador não pode enfrentar a si mesmo.");
        }

        return new Match
        {
            Id = Guid.CreateVersion7(),
            SeasonId = seasonId,
            DivisionId = divisionId,
            Stage = stage,
            GroupName = group,
            Round = round,
            Leg = leg,
            HomeId = home,
            AwayId = away,
            Deadline = deadline,
            TieId = tieId,
        };
    }

    /// <summary>D16: sets or clears the kick-off time. Only matches without a result can be rescheduled.</summary>
    public void ScheduleAt(DateTimeOffset? at)
    {
        Require(State == MatchState.Scheduled, "Só partidas sem resultado podem mudar de horário.");
        ScheduledAt = at?.ToUniversalTime();
    }

    /// <summary>
    /// D16: a match with a set time and no result becomes "WO pendente" once the tolerance is over (strictly after
    /// kick-off + tolerance). Derived on read, never stored: nothing changes until the organizer confirms it.
    /// </summary>
    public bool IsWalkoverPending(DateTimeOffset now, int toleranceMinutes) =>
        State == MatchState.Scheduled && ScheduledAt is { } at && now > at.AddMinutes(toleranceMinutes);

    /// <summary>D16: one-click confirmation of a pending walkover; the organizer says who showed up.</summary>
    public ResultEvent ConfirmPendingWalkover(Guid winner, ScoringRules rules, int toleranceMinutes, DateTimeOffset now)
    {
        Require(IsWalkoverPending(now, toleranceMinutes), "Esta partida não está com WO pendente.");
        var local = Competition.LeagueTime.ToLocal(ScheduledAt!.Value);
        var reason = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"Adversário não compareceu: partida marcada para {local:dd/MM HH':'mm}, tolerância de {toleranceMinutes} min.");
        return Walkover(winner, rules, reason, now);
    }

    /// <summary>The last event that defines the result (a void after it cancels everything).</summary>
    public ResultEvent? Current => _events.MaxBy(e => e.Sequence);

    /// <summary>When the result was first recorded: the match position in streaks (corrections do not move it).</summary>
    public DateTimeOffset? FirstRecordedAt => _events.MinBy(e => e.Sequence)?.RecordedAt;

    /// <summary>When the current result was recorded (latest change).</summary>
    public DateTimeOffset? LastRecordedAt => Current?.RecordedAt;

    public MatchState State => Current?.Type switch
    {
        null => MatchState.Scheduled,
        ResultEventType.Voided => MatchState.Voided,
        ResultEventType.Walkover => MatchState.Walkover,
        ResultEventType.DoubleDefeat => MatchState.DoubleDefeat,
        ResultEventType.Forfeit => MatchState.Forfeit,
        _ => MatchState.Confirmed,
    };

    /// <summary>True when the match has a result that counts (everything except scheduled and voided).</summary>
    public bool HasOfficialResult => State is not (MatchState.Scheduled or MatchState.Voided);

    /// <summary>Official result for the engine, or null when the match has no valid result.</summary>
    public MatchResult? OfficialResult => HasOfficialResult && Current is { } e
        ? new MatchResult(HomeId, AwayId, e.HomeGoals!.Value, e.AwayGoals!.Value, State == MatchState.DoubleDefeat)
        : null;

    /// <param name="levelOnAggregate">Two-legged knockout: the tie is level on aggregate after this second leg, so a shootout is allowed even if this match was not a draw.</param>
    public ResultEvent Confirm(int homeGoals, int awayGoals, Guid? shootoutWinner, string? privateNote, DateTimeOffset now, bool levelOnAggregate = false)
    {
        Require(State == MatchState.Scheduled, "Esta partida já tem resultado. Use Corrigir.");
        return Append(ResultEventType.Confirmed, homeGoals, awayGoals, shootoutWinner, null, null, privateNote, now, levelOnAggregate);
    }

    public ResultEvent Correct(int homeGoals, int awayGoals, Guid? shootoutWinner, string publicReason, string? privateNote, DateTimeOffset now, bool levelOnAggregate = false)
    {
        Require(HasOfficialResult, "Só é possível corrigir uma partida com resultado.");
        return Append(ResultEventType.Corrected, homeGoals, awayGoals, shootoutWinner, null, RequireReason(publicReason), privateNote, now, levelOnAggregate);
    }

    /// <summary>DP-07: the walkover score (rules) counts everywhere, like a normal result.</summary>
    public ResultEvent Walkover(Guid winner, ScoringRules rules, string publicReason, DateTimeOffset now)
    {
        Require(State != MatchState.Voided, "Partida anulada não recebe WO.");
        Require(winner == HomeId || winner == AwayId, "O vencedor do WO precisa ser um dos jogadores da partida.");
        var homeWins = winner == HomeId;
        return Append(
            ResultEventType.Walkover,
            homeWins ? rules.WalkoverWinnerGoals : rules.WalkoverLoserGoals,
            homeWins ? rules.WalkoverLoserGoals : rules.WalkoverWinnerGoals,
            null,
            winner,
            RequireReason(publicReason),
            null,
            now);
    }

    /// <summary>Punishment for a fixed result (decided on 30/11/2026): both lose 0 x 3. In the knockout both are eliminated (DP-27, repechage).</summary>
    public ResultEvent DoubleDefeat(string publicReason, DateTimeOffset now)
    {
        Require(State != MatchState.Voided, "Partida anulada não recebe punição.");
        return Append(ResultEventType.DoubleDefeat, 0, 0, null, null, RequireReason(publicReason), null, now);
    }

    /// <summary>Anti-game ("segurar o resultado", decided on 30/11/2026): with evidence, the offender loses 1 x 0.</summary>
    public ResultEvent Forfeit(Guid offender, string publicReason, DateTimeOffset now)
    {
        Require(State != MatchState.Voided, "Partida anulada não recebe punição.");
        Require(offender == HomeId || offender == AwayId, "O punido precisa ser um dos jogadores da partida.");
        var homeLoses = offender == HomeId;
        return Append(ResultEventType.Forfeit, homeLoses ? 0 : 1, homeLoses ? 1 : 0, null, homeLoses ? AwayId : HomeId, RequireReason(publicReason), null, now);
    }

    public ResultEvent Void(string publicReason, DateTimeOffset now)
    {
        Require(State != MatchState.Voided, "A partida já está anulada.");
        return Append(ResultEventType.Voided, null, null, null, null, RequireReason(publicReason), null, now);
    }

    private ResultEvent Append(
        ResultEventType type, int? home, int? away, Guid? shootoutWinner, Guid? walkoverWinner, string? publicReason, string? privateNote, DateTimeOffset now, bool levelOnAggregate = false)
    {
        var v = new Validator();
        if (type != ResultEventType.Voided)
        {
            v.Require(home is >= 0 and <= 99 && away is >= 0 and <= 99, "score", "Placar deve ter de 0 a 99 gols por lado.");
        }

        v.Require(shootoutWinner is null || shootoutWinner == HomeId || shootoutWinner == AwayId, "shootoutWinner", "Vencedor nos pênaltis inválido.");
        v.Require(shootoutWinner is null || home == away || levelOnAggregate, "shootoutWinner", "Pênaltis só existem quando o confronto terminou empatado.");
        v.Require(shootoutWinner is null || Stage == MatchStage.Knockout, "shootoutWinner", "Pênaltis só existem no mata-mata.");
        var note = v.OptionalText(privateNote, "privateNote", "Observação", 500);
        v.ThrowIfInvalid();

        var e = new ResultEvent(Id, _events.Count + 1, type, home, away, shootoutWinner, walkoverWinner, publicReason, note, now);
        _events.Add(e);
        return e;
    }

    private static string RequireReason(string reason)
    {
        var v = new Validator();
        var text = v.Text(reason, "publicReason", "Motivo público", 5, 500);
        v.ThrowIfInvalid();
        return text;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new DomainValidationException("match", message);
        }
    }
}

/// <summary>Immutable result event. Public reason is published in the corrections history; private note never is.</summary>
public sealed class ResultEvent
{
    private ResultEvent()
    {
    }

    internal ResultEvent(Guid matchId, int sequence, ResultEventType type, int? homeGoals, int? awayGoals, Guid? shootoutWinner, Guid? walkoverWinner, string? publicReason, string? privateNote, DateTimeOffset recordedAt)
    {
        Id = Guid.CreateVersion7();
        MatchId = matchId;
        Sequence = sequence;
        Type = type;
        HomeGoals = homeGoals;
        AwayGoals = awayGoals;
        ShootoutWinnerId = shootoutWinner;
        WalkoverWinnerId = walkoverWinner;
        PublicReason = publicReason;
        PrivateNote = privateNote;
        RecordedAt = recordedAt;
    }

    public Guid Id { get; private set; }

    public Guid MatchId { get; private set; }

    public int Sequence { get; private set; }

    public ResultEventType Type { get; private set; }

    /// <summary>Includes extra time (DP-08). Penalty shootouts are never goals.</summary>
    public int? HomeGoals { get; private set; }

    public int? AwayGoals { get; private set; }

    public Guid? ShootoutWinnerId { get; private set; }

    public Guid? WalkoverWinnerId { get; private set; }

    public string? PublicReason { get; private set; }

    public string? PrivateNote { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }
}

/// <summary>What a piece of evidence proves.</summary>
public enum EvidenceKind
{
    /// <summary>The score (DP-09).</summary>
    Result = 0,

    /// <summary>D13: the Ultimate Team squad of one player, checked against the squad restrictions.</summary>
    Squad = 1,

    /// <summary>D17: print of the Clubs match sheet (lineups, goals, assists and man of the match).</summary>
    Sheet = 2,
}

/// <summary>Private evidence of a result (DP-09): score photo stored privately, or a link to the recording.</summary>
public sealed class MatchEvidence
{
    private MatchEvidence()
    {
    }

    public Guid Id { get; private set; }

    public Guid MatchId { get; private set; }

    public string? Url { get; private set; }

    public byte[]? Image { get; private set; }

    public EvidenceKind Kind { get; private set; }

    /// <summary>Whose squad the evidence shows (squad evidence only).</summary>
    public Guid? ParticipantId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>DP-09 upper bound; DP-53 (E8): deleted 180 days after the championship ends (RetentionService).</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public static MatchEvidence Photo(Guid matchId, byte[] webp, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), MatchId = matchId, Image = webp, CreatedAt = now, ExpiresAt = now.AddYears(1) };

    /// <summary>D13: private screenshot of one player's Ultimate Team squad for this match.</summary>
    public static MatchEvidence SquadPhoto(Guid matchId, Guid participantId, byte[] webp, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            MatchId = matchId,
            Image = webp,
            Kind = EvidenceKind.Squad,
            ParticipantId = participantId,
            CreatedAt = now,
            ExpiresAt = now.AddYears(1),
        };

    /// <summary>D17: private print of the Clubs match sheet.</summary>
    public static MatchEvidence SheetPhoto(Guid matchId, byte[] webp, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), MatchId = matchId, Image = webp, Kind = EvidenceKind.Sheet, CreatedAt = now, ExpiresAt = now.AddYears(1) };

    public static MatchEvidence Link(Guid matchId, string url, DateTimeOffset now)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || url!.Length > 500)
        {
            throw new DomainValidationException("url", "Informe um link https válido para a gravação.");
        }

        return new() { Id = Guid.CreateVersion7(), MatchId = matchId, Url = uri.ToString(), CreatedAt = now, ExpiresAt = now.AddYears(1) };
    }
}
