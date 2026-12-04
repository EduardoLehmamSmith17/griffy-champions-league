using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Griffy.Domain.Common;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Draw;
using Griffy.Domain.Teams;

namespace Griffy.Domain.Competition;

public enum SeasonStatus
{
    Draft = 0,
    Registration = 1,
    Draw = 2,
    InProgress = 3,
    Finished = 4,
    Archived = 5,
}

public enum CompetitionFormat
{
    League = 0,
    Groups = 1,
    Knockout = 2,
    GroupsThenKnockout = 3,
}

/// <summary>DP-12/DP-13: friendlies never give titles and stay out of the main career numbers.</summary>
public enum CompetitionCategory
{
    Main = 0,
    Cup = 1,
    Friendly = 2,
}

public enum ClubAllocationMode
{
    /// <summary>DP-03: verifiable draw from the star pool (PROMPT 04).</summary>
    DrawFromStarPool = 0,

    /// <summary>Deterministic rule — not defined yet by the organizer (DP-03b); rejected by validation.</summary>
    AutomaticByStars = 1,

    /// <summary>Organizer picks; always published as "definido pela organização".</summary>
    Manual = 2,
}

/// <summary>Engine parameters of one division (D5). Serialized as JSON and frozen with the season.</summary>
public sealed record DivisionConfig(
    CompetitionFormat Format,
    bool HomeAndAway,
    PlatformPolicy FirstStagePolicy,
    int TargetGroupSize,
    int QualifiersPerGroup,
    KnockoutConfig Knockout,
    PlatformPolicy KnockoutPolicy,
    ClubAllocationMode ClubAllocation,
    int MinimumStarsTenths,
    bool UniqueClubPerDivision,
    int? RoundDeadlineDays,
    int? TitleWeight = null,
    IReadOnlyList<Guid>? ClubPool = null,
    int? EntryFeeCents = null,
    int? MaximumStarsTenths = null)
{
    /// <summary>Highest accepted entry fee: R$ 10.000,00 per player.</summary>
    public const int MaxEntryFeeCents = 1_000_000;

    /// <summary>Most clubs the organizer can pick by hand for the draw.</summary>
    public const int MaxClubPool = 500;

    /// <summary>First edition defaults: groups + knockout (DP-01), same platform in the first stage (D1), star-pool draw (DP-03).</summary>
    public static DivisionConfig Default { get; } = new(
        CompetitionFormat.GroupsThenKnockout,
        HomeAndAway: true,
        PlatformPolicy.SamePlatform,
        TargetGroupSize: 4,
        QualifiersPerGroup: 2,
        KnockoutConfig.Default,
        PlatformPolicy.CompatiblePlatforms,
        ClubAllocationMode.DrawFromStarPool,
        MinimumStarsTenths: 0,
        UniqueClubPerDivision: true,
        RoundDeadlineDays: 7);

    public bool HasGroups => Format is CompetitionFormat.Groups or CompetitionFormat.GroupsThenKnockout;

    public bool HasKnockout => Format is CompetitionFormat.Knockout or CompetitionFormat.GroupsThenKnockout;

    public void Validate(Validator v, string prefix)
    {
        v.Require(Enum.IsDefined(Format), $"{prefix}.format", "Formato inválido.");
        v.Require(Enum.IsDefined(FirstStagePolicy) && Enum.IsDefined(KnockoutPolicy), $"{prefix}.policy", "Política de plataforma inválida.");
        if (HasGroups)
        {
            v.Require(TargetGroupSize is >= 2 and <= 16, $"{prefix}.targetGroupSize", "Tamanho de grupo deve ser de 2 a 16.");
        }

        if (Format == CompetitionFormat.GroupsThenKnockout)
        {
            v.Require(QualifiersPerGroup >= 1 && QualifiersPerGroup < TargetGroupSize, $"{prefix}.qualifiersPerGroup", "Classificados por grupo deve ser menor que o tamanho do grupo.");
        }

        v.Require(ClubAllocation != ClubAllocationMode.AutomaticByStars, $"{prefix}.clubAllocation",
            "Alocação automática ainda não tem regra definida pelo organizador. Use sorteio ou escolha manual.");
        v.Require(Enum.IsDefined(ClubAllocation), $"{prefix}.clubAllocation", "Modo de alocação inválido.");
        v.Require(MinimumStarsTenths is 0 || ClubEdition_IsValidStars(MinimumStarsTenths), $"{prefix}.minimumStars", "Estrelas mínimas inválidas.");
        v.Require(MaximumStarsTenths is null || (ClubEdition_IsValidStars(MaximumStarsTenths.Value) && MaximumStarsTenths >= MinimumStarsTenths),
            $"{prefix}.maximumStars", "Estrelas máximas inválidas (no mínimo as estrelas mínimas).");
        v.Require(RoundDeadlineDays is null or >= 1 and <= 60, $"{prefix}.roundDeadlineDays", "Prazo por rodada deve ser de 1 a 60 dias.");
        v.Require(TitleWeight is null or >= 1 and <= 5, $"{prefix}.titleWeight", "Peso do título deve ser de 1 a 5 estrelas.");
        v.Require(EntryFeeCents is null or >= 0 and <= MaxEntryFeeCents, $"{prefix}.entryFee", "Valor da inscrição deve ser de R$ 0 a R$ 10.000.");
        v.Require(ClubPool is null || (ClubPool.Count is >= 1 and <= MaxClubPool && ClubPool.Distinct().Count() == ClubPool.Count),
            $"{prefix}.clubPool", "Escolha pelo menos um clube (sem repetir).");
    }

    /// <summary>Clubs allowed in the draw: the organizer's selection when there is one, otherwise every club with the minimum stars.</summary>
    public bool AllowsClub(Guid clubEditionId, int starsTenths) =>
        starsTenths >= MinimumStarsTenths && starsTenths <= (MaximumStarsTenths ?? 50) && (ClubPool is null || ClubPool.Contains(clubEditionId));

    /// <summary>
    /// E3 tiered pool: the band starts at the maximum stars and, when it is short of clubs, goes down half a star at a
    /// time below the minimum (decided on 03/12/2026). Otherwise the minimum is a hard floor (DP-03).
    /// </summary>
    public bool AllowsClubInPool(Guid clubEditionId, int starsTenths, bool tiered) =>
        tiered
            ? starsTenths <= (MaximumStarsTenths ?? 50) && (ClubPool is null || ClubPool.Contains(clubEditionId))
            : AllowsClub(clubEditionId, starsTenths);

    /// <summary>Lowest stars the pool may reach (see <see cref="AllowsClubInPool"/>).</summary>
    public int PoolFloor(bool tiered) => tiered ? 0 : MinimumStarsTenths;

    private static bool ClubEdition_IsValidStars(int tenths) => Catalog.ClubEdition.IsValidStars(tenths);
}

public sealed record RegistrationData(Guid ParticipantId, Guid PlatformId, Guid? ClubEditionId);

/// <summary>DP-02 exception: platforms allowed to share the first stage, with a public, audited reason.</summary>
public sealed record PlatformMergeData(IReadOnlyList<Guid> PlatformIds, string PublicReason);

/// <summary>A championship edition (PRD §6). Belongs to exactly one game version (D4).</summary>
public sealed class Season
{
    private static readonly JsonSerializerOptions ConfigJson = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly List<Division> _divisions = [];

    private Season()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Edition { get; private set; } = string.Empty;

    public Guid GameVersionId { get; private set; }

    public string? Description { get; private set; }

    public SeasonStatus Status { get; private set; }

    public DateOnly? StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public string TimeZone { get; private set; } = "America/Sao_Paulo";

    public bool IsDemo { get; private set; }

    public CompetitionCategory Category { get; private set; }

    /// <summary>D12: real clubs (default and value of every championship created before MVP 2), Ultimate Team or Clubs.</summary>
    public Modality Modality { get; private set; }

    /// <summary>What the engine ids of this championship are (ADR-006).</summary>
    public CompetitorKind CompetitorKind => Modality.CompetitorKind();

    /// <summary>D13: optional squad restrictions (Ultimate Team only; null otherwise).</summary>
    public SquadRules? SquadRules { get; private set; }

    /// <summary>When the organizer confirmed the final standings (PRD §11). Finished seasons only change through audited actions.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>D16: long (different days) or short tournament (same day). Default of every existing championship: long.</summary>
    public EventType EventType { get; private set; }

    /// <summary>D16 parameters; null means the defaults (stored only when the organizer changes them).</summary>
    public ScheduleSettings? ScheduleOverrides { get; private set; }

    public ScheduleSettings Schedule => ScheduleOverrides ?? ScheduleSettings.Default;

    /// <summary>D14 squad parameters, only in Clubs championships.</summary>
    public ClubsRules? ClubsRules { get; private set; }

    /// <summary>Soft delete: archived championships leave every list and the public site, but nothing is erased.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    public bool IsArchived => ArchivedAt is not null;

    public ScoringRules Rules { get; private set; } = ScoringRules.Default;

    public Guid? ClonedFromSeasonId { get; private set; }

    /// <summary>
    /// R5 (D21): by default a person eliminated here is free to join another championship of the same modality
    /// (decided on 03/12/2026); when true, everyone stays held until this championship finishes.
    /// </summary>
    public bool KeepActiveUntilFinished { get; private set; }

    /// <summary>D20 (ADR-008): the event of this championship. A standalone event has the same id as the championship.</summary>
    public Guid EventId { get; private set; }

    /// <summary>D20: role inside the event (Main for a standalone event).</summary>
    public CompetitionRole Role { get; private set; }

    /// <summary>E4: Série A = 1, B = 2… for a championship with the Division role; null otherwise.</summary>
    public int? DivisionLevel { get; private set; }

    /// <summary>E4: how this final is fed by the other competitions of its event (Final role only).</summary>
    public QualificationRules? Qualification { get; private set; }

    /// <summary>E4: every slot of this final is defined (kept by the final service; the final can only be frozen then).</summary>
    public bool QualificationComplete { get; private set; }

    /// <summary>True when the championship was created with its own standalone event (same id) and still is in it.</summary>
    public bool OwnsItsEvent => EventId == Id;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? FrozenAt { get; private set; }

    /// <summary>Snapshot of rules + divisions at freeze time and its SHA-256 (published as the rules version).</summary>
    public string? FrozenConfig { get; private set; }

    public string? FrozenConfigHash { get; private set; }

    public IReadOnlyList<Division> Divisions => _divisions;

    public bool IsFrozen => FrozenAt is not null;

    public static Season Create(SeasonData data, DateTimeOffset now, Guid? clonedFrom = null)
    {
        var season = new Season { Id = Guid.CreateVersion7(), Status = SeasonStatus.Draft, CreatedAt = now, ClonedFromSeasonId = clonedFrom, Role = CompetitionRole.Main };
        season.EventId = season.Id; // standalone event (created alongside, ADR-008)
        season.Update(data);
        if (season._divisions.Count == 0)
        {
            season._divisions.Add(new Division(season.Id, "Divisão única", 1, DivisionConfig.Default));
        }

        return season;
    }

    public void Update(SeasonData data)
    {
        EnsureEditable();
        var v = new Validator();
        var name = v.Text(data.Name, "name", "Nome", 2, 80);
        var edition = v.Text(data.Edition, "edition", "Edição", 1, 40);
        var description = v.OptionalText(data.Description, "description", "Descrição", 2000);
        v.Require(data.StartDate is null || data.EndDate is null || data.EndDate >= data.StartDate, "endDate", "Fim deve ser depois do início.");
        v.Require(data.GameVersionId != Guid.Empty, "gameVersionId", "Escolha a versão do jogo.");
        v.Require(Enum.IsDefined(data.Category), "category", "Categoria inválida.");
        Modalities.Validate(v, data.Modality);
        v.Require(data.SquadRules is null || data.SquadRules.IsEmpty || data.Modality == Modality.UltimateTeam, "squadRules",
            "Restrições de elenco só existem no Ultimate Team.");
        var squadRules = data.Modality == Modality.UltimateTeam ? data.SquadRules?.Normalize(v) : null;
        v.Require(Enum.IsDefined(data.EventType), "eventType", "Tipo de evento inválido.");
        var schedule = data.Schedule?.Normalize(v);
        v.Require(data.ClubsRules is null || data.ClubsRules == ClubsRules.Default || data.Modality == Modality.Clubs, "clubsRules",
            "Parâmetros de elenco só existem em Clubs.");
        var clubsRules = data.Modality == Modality.Clubs ? (data.ClubsRules ?? ClubsRules.Default).Normalize(v) : null;
        data.Rules.Validate();

        var divisions = data.Divisions;
        if (divisions is not null)
        {
            v.Require(divisions.Count is >= 1 and <= 8, "divisions", "Um campeonato tem de 1 a 8 divisões.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < divisions.Count; i++)
            {
                var divisionName = v.Text(divisions[i].Name, $"divisions[{i}].name", "Nome da divisão", 1, 40);
                v.Require(names.Add(divisionName), $"divisions[{i}].name", "Nome de divisão repetido.");
                divisions[i].Config.Validate(v, $"divisions[{i}]");
            }
        }

        v.ThrowIfInvalid();

        Name = name;
        Edition = edition;
        Description = description;
        GameVersionId = data.GameVersionId;
        StartDate = data.StartDate;
        EndDate = data.EndDate;
        IsDemo = data.IsDemo;
        Category = data.Category;
        Rules = data.Rules;
        Modality = data.Modality;
        SquadRules = squadRules;
        EventType = data.EventType;
        ClubsRules = clubsRules;
        ScheduleOverrides = schedule is null || schedule.IsDefault ? null : schedule;
        KeepActiveUntilFinished = data.KeepActiveUntilFinished;

        if (divisions is not null)
        {
            // Keep existing divisions (and their registrations) by id; add new ones; remove the missing ones.
            var keep = new List<Division>();
            for (var i = 0; i < divisions.Count; i++)
            {
                var input = divisions[i];
                var existing = input.Id is { } id ? _divisions.FirstOrDefault(d => d.Id == id) : null;
                if (existing is null)
                {
                    keep.Add(new Division(Id, input.Name.Trim(), i + 1, input.Config));
                }
                else
                {
                    existing.Configure(input.Name.Trim(), i + 1, input.Config);
                    keep.Add(existing);
                }
            }

            _divisions.Clear();
            _divisions.AddRange(keep);
        }

        if (!Modality.UsesCatalogClubs())
        {
            // Ultimate Team and Clubs never receive a catalog club.
            foreach (var registration in _divisions.SelectMany(d => d.Registrations))
            {
                registration.ClearClub();
            }
        }
    }

    public Division Division(Guid divisionId) =>
        _divisions.FirstOrDefault(d => d.Id == divisionId) ?? throw new DomainValidationException("divisionId", "Divisão não encontrada.");

    public void SetRegistrations(Guid divisionId, IReadOnlyList<RegistrationData> registrations)
    {
        EnsureEditable();
        var others = _divisions.Where(d => d.Id != divisionId).SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToHashSet();
        var v = new Validator();
        for (var i = 0; i < registrations.Count; i++)
        {
            v.Require(!others.Contains(registrations[i].ParticipantId), $"registrations[{i}].participantId", "Participante já inscrito em outra divisão.");
            v.Require(registrations[i].ClubEditionId is null || Modality.UsesCatalogClubs(), $"registrations[{i}].clubEditionId",
                "Nesta modalidade ninguém recebe clube do catálogo.");
        }

        v.ThrowIfInvalid();
        Division(divisionId).SetRegistrations(registrations);
    }

    public void SetPlatformMerges(Guid divisionId, IReadOnlyList<PlatformMergeData> merges)
    {
        EnsureEditable();
        Division(divisionId).SetPlatformMerges(merges);
    }

    /// <summary>
    /// Any championship can be archived (decided on 03/12/2026): it leaves lists, the public site, statistics,
    /// rivalries, the Hall of Fame and profiles. Nothing is erased; <see cref="Restore"/> brings everything back.
    /// </summary>
    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    /// <summary>
    /// D20: places the championship in an event with a role. Grouping is organizational and allowed at any status;
    /// the event service keeps Main only for a championship that is alone in its event.
    /// </summary>
    public void MoveToEvent(Guid eventId, CompetitionRole role)
    {
        var v = new Validator();
        v.Require(eventId != Guid.Empty, "eventId", "Escolha o evento.");
        v.Require(Enum.IsDefined(role), "role", "Papel inválido.");
        v.ThrowIfInvalid();
        EventId = eventId;
        Role = role;
        if (role != CompetitionRole.Division)
        {
            DivisionLevel = null;
        }

        if (role != CompetitionRole.Final)
        {
            Qualification = null;
            QualificationComplete = false;
        }
    }

    /// <summary>E4: position of a Division championship in the event (1 = top).</summary>
    public void SetDivisionLevel(int level)
    {
        var v = new Validator();
        v.Require(Role == CompetitionRole.Division, "role", "Só uma série (papel Divisão) tem nível.");
        v.Require(level is >= 1 and <= 10, "level", "Nível da série: de 1 (Série A) a 10.");
        v.ThrowIfInvalid();
        DivisionLevel = level;
    }

    /// <summary>E4: qualification rules of a final; they cannot change after the final is frozen.</summary>
    public void SetQualification(QualificationRules rules)
    {
        var v = new Validator();
        v.Require(Role == CompetitionRole.Final, "role", "Só a final tem regras de classificação.");
        v.Require(Status is SeasonStatus.Draft or SeasonStatus.Registration, "status", "As regras da final não mudam depois de congelada.");
        rules.Validate(v);
        v.ThrowIfInvalid();
        Qualification = rules;
    }

    public void MarkQualification(bool complete) => QualificationComplete = complete;

    /// <summary>
    /// E4 (D23): the clubs of a Real Clubs final follow the conflict rule: the finalists bring their clubs (Manual) unless
    /// everyone draws again (star pool); a mirror allows the same club twice.
    /// </summary>
    public void ApplyClubConflictRule(ClubConflictRule rule)
    {
        if (!Modality.UsesCatalogClubs())
        {
            return;
        }

        foreach (var division in _divisions)
        {
            division.ChangeConfig(division.Config with
            {
                ClubAllocation = rule == ClubConflictRule.GeneralRedraw ? ClubAllocationMode.DrawFromStarPool : ClubAllocationMode.Manual,
                UniqueClubPerDivision = rule != ClubConflictRule.Mirror,
            });
        }
    }

    /// <summary>Closing (DP-22 decision): the organizer confirms the podium; afterwards the season is read-only.</summary>
    public void Finish(DateTimeOffset now)
    {
        Require(SeasonStatus.InProgress, "Só um campeonato em andamento pode ser encerrado.");
        Status = SeasonStatus.Finished;
        FinishedAt = now;
    }

    /// <summary>Audited action: the caller records the public reason and revokes the titles of this season.</summary>
    public void Reopen()
    {
        Require(SeasonStatus.Finished, "Só um campeonato encerrado pode ser reaberto.");
        Status = SeasonStatus.InProgress;
        FinishedAt = null;
    }

    public void OpenRegistration()
    {
        Require(SeasonStatus.Draft, "Só um rascunho pode abrir inscrições.");
        Status = SeasonStatus.Registration;
    }

    public void BackToDraft()
    {
        Require(SeasonStatus.Registration, "Só é possível voltar ao rascunho durante as inscrições.");
        Status = SeasonStatus.Draft;
    }

    /// <summary>
    /// Leaving registration freezes the engine rules and structure (PRD §6 "Congelamento", D7). A draft can be frozen
    /// directly, without publishing open registrations first (requested on 02/12/2026: players already chosen).
    /// The caller must have checked feasibility with the engine first.
    /// </summary>
    public void CloseRegistrationAndFreeze(DateTimeOffset now)
    {
        if (Status is not (SeasonStatus.Draft or SeasonStatus.Registration))
        {
            throw new DomainValidationException("status", "Só é possível congelar um rascunho ou um campeonato com inscrições abertas.");
        }

        if (_divisions.Any(d => d.Registrations.Count < 2))
        {
            throw new DomainValidationException("registrations", "Cada divisão precisa de pelo menos 2 inscritos.");
        }

        var divisions = _divisions.OrderBy(d => d.Order).Select(d => new
        {
            d.Id,
            d.Name,
            d.Order,
            d.Config,
            Registrations = d.Registrations.OrderBy(r => r.ParticipantId).Select(r => new { r.ParticipantId, r.PlatformId, r.ClubEditionId }),
            PlatformMerges = d.PlatformMerges,
        }).ToList();

        // A long real clubs championship with default schedule keeps the exact MVP 1 snapshot (same shape, same hash
        // rules); anything else adds the MVP 2 parameters.
        object frozen = Modality == Modality.RealClubs && EventType == EventType.MultiDay && ScheduleOverrides is null
            ? new { Id, Name, Edition, GameVersionId, Rules, Divisions = divisions }
            : new { Id, Name, Edition, GameVersionId, Modality, SquadRules, ClubsRules, EventType, Schedule, Rules, Divisions = divisions };
        var snapshot = JsonSerializer.Serialize(frozen, ConfigJson);
        FrozenConfig = snapshot;
        FrozenConfigHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)));
        FrozenAt = now;
        Status = SeasonStatus.Draw;
    }

    /// <summary>
    /// Applies a confirmed official draw to a division: groups and drawn clubs. When every division is drawn,
    /// the season moves to <see cref="SeasonStatus.InProgress"/> (fixtures come next, PROMPT 05).
    /// </summary>
    public void ApplyDraw(Guid divisionId, Guid drawId, DrawResult result)
    {
        Require(SeasonStatus.Draw, "O sorteio só é aplicado com as regras congeladas e antes do início.");
        var division = Division(divisionId);
        division.ApplyDraw(drawId, result);
        if (_divisions.All(d => d.DrawId is not null))
        {
            Status = SeasonStatus.InProgress;
        }
    }

    /// <summary>Undoes a confirmed draw (organizer action, before any result): groups, drawn clubs and bracket are cleared.</summary>
    public void UndoDraw(Guid divisionId)
    {
        if (Status is not (SeasonStatus.Draw or SeasonStatus.InProgress))
        {
            throw new DomainValidationException("status", "O sorteio só pode ser refeito com o campeonato em andamento e antes de qualquer resultado.");
        }

        Division(divisionId).UndoDraw();
        Status = SeasonStatus.Draw;
    }

    /// <summary>
    /// DP-28: late entry or withdrawal before the first result. The caller supersedes the confirmed draws and removes
    /// the unplayed fixtures first; the season goes back to registration (rules unfrozen) and needs a new freeze and draw.
    /// </summary>
    public void ReopenRegistration()
    {
        if (Status is not (SeasonStatus.Draw or SeasonStatus.InProgress))
        {
            throw new DomainValidationException("status", "Só é possível reabrir as inscrições depois do congelamento e antes do primeiro resultado.");
        }

        if (_divisions.Any(d => d.DrawId is not null))
        {
            throw new DomainValidationException("draw", "Refaça os sorteios confirmados antes de reabrir as inscrições.");
        }

        FrozenConfig = null;
        FrozenConfigHash = null;
        FrozenAt = null;
        Status = SeasonStatus.Registration;
    }

    private void Require(SeasonStatus expected, string message)
    {
        if (Status != expected)
        {
            throw new DomainValidationException("status", message);
        }
    }

    private void EnsureEditable()
    {
        if (Status is not (SeasonStatus.Draft or SeasonStatus.Registration))
        {
            throw new DomainValidationException("status", "Campeonato congelado: regras e inscrições não podem mais ser alteradas.");
        }
    }
}

public sealed record DivisionData(Guid? Id, string Name, DivisionConfig Config);

public sealed record SeasonData(
    string Name,
    string Edition,
    Guid GameVersionId,
    string? Description,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsDemo,
    ScoringRules Rules,
    IReadOnlyList<DivisionData>? Divisions,
    CompetitionCategory Category = CompetitionCategory.Main,
    Modality Modality = Modality.RealClubs,
    SquadRules? SquadRules = null,
    EventType EventType = EventType.MultiDay,
    ScheduleSettings? Schedule = null,
    ClubsRules? ClubsRules = null,
    bool KeepActiveUntilFinished = false);

public sealed class Division
{
    private readonly List<Registration> _registrations = [];
    private readonly List<PlatformMerge> _platformMerges = [];

    private Division()
    {
    }

    internal Division(Guid seasonId, string name, int order, DivisionConfig config)
    {
        Id = Guid.CreateVersion7();
        SeasonId = seasonId;
        Configure(name, order, config);
    }

    public Guid Id { get; private set; }

    public Guid SeasonId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int Order { get; private set; }

    public DivisionConfig Config { get; private set; } = DivisionConfig.Default;

    internal void ChangeConfig(DivisionConfig config) => Config = config;

    public IReadOnlyList<Registration> Registrations => _registrations;

    public IReadOnlyList<PlatformMerge> PlatformMerges => _platformMerges;

    /// <summary>Confirmed official draw applied to this division (null until drawn).</summary>
    public Guid? DrawId { get; private set; }

    /// <summary>Groups exactly as drawn (order of the draw).</summary>
    public List<DrawGroup> Groups { get; private set; } = [];

    /// <summary>Knockout bracket (DP-22), generated once from the final group standings; empty until then.</summary>
    public List<BracketTie> Bracket { get; private set; } = [];

    /// <summary>DP-13: title importance in stars (1 to 5). Default: division 1 = 5, division 2 = 4, and so on.</summary>
    public int TitleWeight => Config.TitleWeight ?? Math.Max(1, 6 - Order);

    /// <summary>Adds ties to the bracket (repechages, DP-27, and the next stage of a direct knockout, DP-23).</summary>
    public void AppendBracket(IReadOnlyList<BracketTie> ties)
    {
        if (ties.Count == 0)
        {
            return;
        }

        if (ties.Any(t => Bracket.Any(b => b.Id == t.Id)))
        {
            throw new DomainValidationException("bracket", "Confronto já existe no chaveamento.");
        }

        Bracket = [.. Bracket, .. ties];
    }

    public void SetBracket(IReadOnlyList<BracketTie> bracket)
    {
        if (Bracket.Count > 0)
        {
            throw new DomainValidationException("bracket", "O mata-mata desta divisão já foi gerado.");
        }

        Bracket = [.. bracket];
    }

    internal void Configure(string name, int order, DivisionConfig config)
    {
        Name = name;
        Order = order;
        Config = config;
        if (config.ClubAllocation != ClubAllocationMode.Manual)
        {
            foreach (var registration in _registrations)
            {
                registration.ClearClub();
            }
        }
    }

    internal void SetRegistrations(IReadOnlyList<RegistrationData> registrations)
    {
        var v = new Validator();
        var participants = new HashSet<Guid>();
        var clubs = new HashSet<Guid>();
        for (var i = 0; i < registrations.Count; i++)
        {
            var r = registrations[i];
            v.Require(participants.Add(r.ParticipantId), $"registrations[{i}].participantId", "Participante inscrito duas vezes.");
            v.Require(r.PlatformId != Guid.Empty, $"registrations[{i}].platformId", "Informe a plataforma da edição.");
            if (r.ClubEditionId is { } club)
            {
                v.Require(Config.ClubAllocation == ClubAllocationMode.Manual, $"registrations[{i}].clubEditionId", "Clube só é escolhido aqui no modo manual.");
                v.Require(!Config.UniqueClubPerDivision || clubs.Add(club), $"registrations[{i}].clubEditionId", "Clube repetido na divisão.");
            }
        }

        v.ThrowIfInvalid();

        // Update in place (keeps row identity; avoids delete+insert clashes on the unique participant index).
        var incoming = registrations.ToDictionary(r => r.ParticipantId);
        _registrations.RemoveAll(r => !incoming.ContainsKey(r.ParticipantId));
        foreach (var data in registrations)
        {
            var existing = _registrations.FirstOrDefault(r => r.ParticipantId == data.ParticipantId);
            if (existing is null)
            {
                _registrations.Add(new Registration(data.ParticipantId, data.PlatformId, data.ClubEditionId));
            }
            else
            {
                existing.Update(data.PlatformId, data.ClubEditionId);
            }
        }
    }

    internal void ApplyDraw(Guid drawId, DrawResult result)
    {
        if (DrawId is not null)
        {
            throw new DomainValidationException("draw", "Esta divisão já tem um sorteio oficial confirmado.");
        }

        var registered = _registrations.Select(r => r.ParticipantId).ToHashSet();
        if (!result.Groups.SelectMany(g => g.ParticipantIds).Concat(result.Clubs.Select(c => c.ParticipantId)).All(registered.Contains))
        {
            throw new DomainValidationException("draw", "O sorteio tem participantes que não estão inscritos nesta divisão.");
        }

        DrawId = drawId;
        Groups = [.. result.Groups];
        foreach (var assignment in result.Clubs)
        {
            _registrations.Single(r => r.ParticipantId == assignment.ParticipantId).AssignDrawnClub(assignment.ClubId);
        }
    }

    internal void UndoDraw()
    {
        if (DrawId is null)
        {
            throw new DomainValidationException("draw", "Esta divisão ainda não tem sorteio confirmado.");
        }

        DrawId = null;
        Groups = [];
        Bracket = [];
        foreach (var registration in _registrations.Where(r => r.ClubSource == ClubSource.Draw))
        {
            registration.ClearClub();
        }
    }

    internal void SetPlatformMerges(IReadOnlyList<PlatformMergeData> merges)
    {
        var v = new Validator();
        var result = new List<PlatformMerge>();
        for (var i = 0; i < merges.Count; i++)
        {
            v.Require(merges[i].PlatformIds.Distinct().Count() >= 2, $"platformMerges[{i}].platformIds", "Informe pelo menos 2 plataformas.");
            var reason = v.Text(merges[i].PublicReason, $"platformMerges[{i}].publicReason", "Motivo público", 10, 500);
            result.Add(new PlatformMerge([.. merges[i].PlatformIds.Distinct()], reason));
        }

        v.ThrowIfInvalid();
        _platformMerges.Clear();
        _platformMerges.AddRange(result);
    }
}

public enum ClubSource
{
    None = 0,
    Organizer = 1,
    Draw = 2,
}

public sealed class Registration
{
    private Registration()
    {
    }

    internal Registration(Guid participantId, Guid platformId, Guid? clubEditionId)
    {
        Id = Guid.CreateVersion7();
        ParticipantId = participantId;
        PlatformId = platformId;
        ClubEditionId = clubEditionId;
        ClubSource = clubEditionId is null ? ClubSource.None : ClubSource.Organizer;
    }

    public Guid Id { get; private set; }

    public Guid ParticipantId { get; private set; }

    /// <summary>Platform declared for this edition (D1).</summary>
    public Guid PlatformId { get; private set; }

    /// <summary>Club of this edition: chosen by the organizer (manual mode) or by the verifiable draw.</summary>
    public Guid? ClubEditionId { get; private set; }

    /// <summary>Who defined the club. Organizer choices are always published as "definido pela organização" (D7).</summary>
    public ClubSource ClubSource { get; private set; }

    internal void ClearClub()
    {
        ClubEditionId = null;
        ClubSource = ClubSource.None;
    }

    internal void AssignDrawnClub(Guid clubEditionId)
    {
        ClubEditionId = clubEditionId;
        ClubSource = ClubSource.Draw;
    }

    internal void Update(Guid platformId, Guid? clubEditionId)
    {
        PlatformId = platformId;
        ClubEditionId = clubEditionId;
        ClubSource = clubEditionId is null ? ClubSource.None : ClubSource.Organizer;
    }
}

public sealed class PlatformMerge
{
    private PlatformMerge()
    {
    }

    internal PlatformMerge(List<Guid> platformIds, string publicReason)
    {
        Id = Guid.CreateVersion7();
        PlatformIds = platformIds;
        PublicReason = publicReason;
    }

    public Guid Id { get; private set; }

    public List<Guid> PlatformIds { get; private set; } = [];

    public string PublicReason { get; private set; } = string.Empty;
}
