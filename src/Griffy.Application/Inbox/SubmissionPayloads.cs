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
            _ => throw new DomainValidationException("kind", "Tipo de envio desconhecido."),
        };
    }

    public static PlayerRegistrationPayload Registration(string payload) => Parse<PlayerRegistrationPayload>(payload);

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
}
