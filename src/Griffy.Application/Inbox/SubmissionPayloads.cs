using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Griffy.Domain.Common;
using Griffy.Domain.Inbox;
using Griffy.Domain.Participants;
using Griffy.Domain.Teams;

namespace Griffy.Application.Inbox;

/// <summary>D15 minimum data of a player registration (mirror of playerRegistrationSchema).</summary>
public sealed record PlayerRegistrationPayload(
    string Kind,
    Guid SeasonId,
    Guid TeamId,
    string DisplayName,
    PlatformIdentityKind IdentityKind,
    string Gamertag,
    string Platform,
    PlayerPosition Position,
    bool AcceptedTerms,
    string TermsVersion);

public sealed record TeamCrestPayload(string Kind, Guid SeasonId, Guid TeamId);

public sealed record TeamProfilePayload(string Kind, Guid SeasonId, Guid TeamId, string Name, string ShortName, string PrimaryColor, string? SecondaryColor);

public sealed record CheckInPayload(string Kind, Guid SeasonId, Guid TeamId, Guid MatchId);

public sealed record SheetLinePayload(Guid ParticipantId, int Goals, int Assists, bool Goalkeeper);

/// <param name="OwnGoalsFor">Own goals scored by the opponent in the sender's favour.</param>
public sealed record SheetPayload(IReadOnlyList<SheetLinePayload> Lines, int OwnGoalsFor, Guid? ManOfTheMatchId);

public sealed record MatchResultPayload(
    string Kind,
    Guid SeasonId,
    Guid TeamId,
    Guid MatchId,
    int HomeGoals,
    int AwayGoals,
    Guid? ShootoutWinnerId,
    SheetPayload? Sheet);

/// <param name="ExpiresAt">Unix milliseconds (Worker clock).</param>
public sealed record PlayerInvitePayload(string Kind, Guid SeasonId, Guid TeamId, Guid InviteId, long ExpiresAt, int MaxUses);

/// <summary>
/// Second validation (ADR-007), on this machine, of what the Worker already accepted: same rules as
/// packages/contracts submissions.ts, plus the invite scope from the local registry. Unknown fields, numbers for
/// enums and missing fields are refused.
/// </summary>
public static partial class SubmissionPayloads
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    /// <summary>Validates the payload for the invite and returns its normalized JSON (texts trimmed, NFC).</summary>
    public static string Check(SubmissionKind kind, string payload, Invite invite)
    {
        if (!invite.Allows(kind))
        {
            throw new DomainValidationException("scope", "Este convite não permite este tipo de envio.");
        }

        return kind switch
        {
            SubmissionKind.PlayerRegistration => CheckRegistration(Parse<PlayerRegistrationPayload>(payload), invite),
            SubmissionKind.TeamCrest => CheckCrest(Parse<TeamCrestPayload>(payload), invite),
            SubmissionKind.TeamProfile => CheckProfile(Parse<TeamProfilePayload>(payload), invite),
            SubmissionKind.CheckIn => CheckCheckIn(Parse<CheckInPayload>(payload), invite),
            SubmissionKind.MatchResult => CheckResult(Parse<MatchResultPayload>(payload), invite),
            SubmissionKind.PlayerInvite => CheckPlayerInvite(Parse<PlayerInvitePayload>(payload), invite),
            _ => throw new DomainValidationException("kind", "Tipo de envio desconhecido."),
        };
    }

    public static PlayerRegistrationPayload Registration(string payload) => Parse<PlayerRegistrationPayload>(payload);

    public static TeamProfilePayload Profile(string payload) => Parse<TeamProfilePayload>(payload);

    public static CheckInPayload CheckIn(string payload) => Parse<CheckInPayload>(payload);

    public static MatchResultPayload Result(string payload) => Parse<MatchResultPayload>(payload);

    public static PlayerInvitePayload PlayerInvite(string payload) => Parse<PlayerInvitePayload>(payload);

    private static T Parse<T>(string payload)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(payload, Options) ?? throw new DomainValidationException("payload", "Envio vazio.");
        }
        catch (JsonException)
        {
            throw new DomainValidationException("payload", "Envio com campos inválidos ou desconhecidos.");
        }
    }

    private static string CheckRegistration(PlayerRegistrationPayload p, Invite invite)
    {
        var v = new Validator();
        v.Require(p.Kind == nameof(SubmissionKind.PlayerRegistration), "kind", "Tipo de envio inválido.");
        Scope(v, p.SeasonId, p.TeamId, invite);
        var name = SafeText(v, p.DisplayName, "displayName", "Nome de exibição");
        var gamertag = SafeText(v, p.Gamertag, "gamertag", "Identificador no jogo");
        v.Require(Enum.IsDefined(p.IdentityKind), "identityKind", "Tipo de identificador inválido.");
        v.Require(PlatformCode().IsMatch(p.Platform), "platform", "Plataforma inválida.");
        v.Require(Enum.IsDefined(p.Position), "position", "Posição inválida.");
        v.Require(p.AcceptedTerms, "acceptedTerms", "É preciso aceitar os termos.");
        v.Require(DateOnly.TryParseExact(p.TermsVersion, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "termsVersion", "Versão dos termos inválida.");
        v.ThrowIfInvalid();
        return JsonSerializer.Serialize(p with { DisplayName = name, Gamertag = gamertag }, Options);
    }

    private static string CheckCrest(TeamCrestPayload p, Invite invite)
    {
        var v = new Validator();
        v.Require(p.Kind == nameof(SubmissionKind.TeamCrest), "kind", "Tipo de envio inválido.");
        Scope(v, p.SeasonId, p.TeamId, invite);
        v.ThrowIfInvalid();
        return JsonSerializer.Serialize(p, Options);
    }

    private static string CheckProfile(TeamProfilePayload p, Invite invite)
    {
        var v = new Validator();
        v.Require(p.Kind == nameof(SubmissionKind.TeamProfile), "kind", "Tipo de envio inválido.");
        Scope(v, p.SeasonId, p.TeamId, invite);
        var name = SafeText(v, p.Name, "name", "Nome do time");
        v.Require(ShortNamePattern().IsMatch(p.ShortName), "shortName", "Sigla deve ter de 2 a 5 letras maiúsculas ou números.");
        v.Require(ColorPattern().IsMatch(p.PrimaryColor), "primaryColor", "Cor principal inválida.");
        v.Require(p.SecondaryColor is null || ColorPattern().IsMatch(p.SecondaryColor), "secondaryColor", "Cor secundária inválida.");
        v.ThrowIfInvalid();
        return JsonSerializer.Serialize(p with { Name = name }, Options);
    }

    private static string CheckCheckIn(CheckInPayload p, Invite invite)
    {
        var v = new Validator();
        v.Require(p.Kind == nameof(SubmissionKind.CheckIn), "kind", "Tipo de envio inválido.");
        Scope(v, p.SeasonId, p.TeamId, invite);
        v.ThrowIfInvalid();
        return JsonSerializer.Serialize(p, Options);
    }

    private static string CheckResult(MatchResultPayload p, Invite invite)
    {
        var v = new Validator();
        v.Require(p.Kind == nameof(SubmissionKind.MatchResult), "kind", "Tipo de envio inválido.");
        Scope(v, p.SeasonId, p.TeamId, invite);
        v.Require(p.HomeGoals is >= 0 and <= 99 && p.AwayGoals is >= 0 and <= 99, "goals", "Placar inválido.");
        if (p.Sheet is { } sheet)
        {
            v.Require(sheet.Lines.Count is >= 1 and <= 11, "sheet", "Súmula com 1 a 11 jogadores.");
            v.Require(sheet.Lines.All(l => l.Goals is >= 0 and <= 30 && l.Assists is >= 0 and <= 30), "sheet", "Gols e assistências de 0 a 30.");
            v.Require(sheet.Lines.Select(l => l.ParticipantId).Distinct().Count() == sheet.Lines.Count, "sheet", "Jogador repetido na súmula.");
            v.Require(sheet.OwnGoalsFor is >= 0 and <= 30, "sheet", "Gols contra de 0 a 30.");
        }

        v.ThrowIfInvalid();
        return JsonSerializer.Serialize(p, Options);
    }

    private static string CheckPlayerInvite(PlayerInvitePayload p, Invite invite)
    {
        var v = new Validator();
        v.Require(p.Kind == nameof(SubmissionKind.PlayerInvite), "kind", "Tipo de envio inválido.");
        Scope(v, p.SeasonId, p.TeamId, invite);
        v.Require(p.MaxUses is >= 1 and <= Invite.MaxUsesLimit, "maxUses", "Usos inválidos.");
        v.ThrowIfInvalid();
        return JsonSerializer.Serialize(p, Options);
    }

    private static void Scope(Validator v, Guid seasonId, Guid teamId, Invite invite) =>
        v.Require(seasonId == invite.SeasonId && teamId == invite.TeamId, "scope", "Envio fora do escopo do convite.");

    /// <summary>Letters, digits, spaces and . ' _ - only (no markup, no SQL punctuation), 2 to 40 characters.</summary>
    private static string SafeText(Validator v, string? value, string field, string label)
    {
        var text = MultipleSpaces().Replace((value ?? string.Empty).Normalize(NormalizationForm.FormC).Trim(), " ");
        v.Require(text.Length is >= 2 and <= 40, field, $"{label} deve ter de 2 a 40 caracteres.");
        v.Require(SafeCharacters().IsMatch(text), field, $"{label} só aceita letras, números, espaço e . ' _ -");
        return text;
    }

    [GeneratedRegex(@"^[\p{L}\p{M}\p{N} .'_-]+$")]
    private static partial Regex SafeCharacters();

    [GeneratedRegex(" {2,}")]
    private static partial Regex MultipleSpaces();

    [GeneratedRegex("^[A-Z0-9_]{2,20}$")]
    private static partial Regex PlatformCode();

    [GeneratedRegex("^[A-Z0-9]{2,5}$")]
    private static partial Regex ShortNamePattern();

    [GeneratedRegex("^#[0-9A-F]{6}$")]
    private static partial Regex ColorPattern();
}
