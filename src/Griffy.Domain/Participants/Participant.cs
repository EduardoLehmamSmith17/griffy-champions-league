using Griffy.Domain.Common;

namespace Griffy.Domain.Participants;

public enum ParticipantStatus
{
    Active = 0,
    Inactive = 1,
    Suspended = 2,
}

public enum PlatformIdentityKind
{
    Psn = 0,
    XboxGamertag = 1,
    EaId = 2,
    Steam = 3,
    Nintendo = 4,
    Other = 5,
}

/// <summary>
/// A person who plays. Not a system user (no login in the MVP).
/// Public: display name, photo, platforms, consented identities. Private: full name, notes, status (DP-15),
/// identities without consent (DP-10). Demo participants are never published.
/// </summary>
public sealed class Participant
{
    private readonly List<PlatformIdentity> _identities = [];

    private Participant()
    {
    }

    public Guid Id { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string? FullName { get; private set; }

    public Guid? PhotoAssetId { get; private set; }

    public ParticipantStatus Status { get; private set; }

    public string? AdminNotes { get; private set; }

    public DateOnly RegisteredAt { get; private set; }

    public bool IsDemo { get; private set; }

    /// <summary>
    /// Soft delete (requested on 30/11/2026): an archived player is no longer offered anywhere (registrations, players
    /// page), but stays in the history of the championships and in the statistics. Never erased; can be restored.
    /// </summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    public List<Guid> PlatformIds { get; private set; } = [];

    public IReadOnlyList<PlatformIdentity> Identities => _identities;

    public static Participant Create(ParticipantData data, DateOnly registeredAt)
    {
        var participant = new Participant { Id = Guid.CreateVersion7(), RegisteredAt = registeredAt };
        participant.Update(data);
        return participant;
    }

    public void Update(ParticipantData data)
    {
        var v = new Validator();
        var displayName = v.Text(data.DisplayName, "displayName", "Nome de exibição", 2, 40);
        var fullName = v.OptionalText(data.FullName, "fullName", "Nome completo", 120);
        var notes = v.OptionalText(data.AdminNotes, "adminNotes", "Observações", 2000);
        v.Require(Enum.IsDefined(data.Status), "status", "Status inválido.");

        var identities = new List<PlatformIdentity>();
        var seen = new HashSet<(PlatformIdentityKind, string)>();
        for (var i = 0; i < data.Identities.Count; i++)
        {
            var identity = data.Identities[i];
            var field = $"identities[{i}]";
            v.Require(Enum.IsDefined(identity.Kind), $"{field}.kind", "Tipo de identidade inválido.");
            var value = v.Text(identity.Value, $"{field}.value", "Identificador", 1, 64);
            v.Require(seen.Add((identity.Kind, value.ToUpperInvariant())), $"{field}.value", "Identificador repetido.");
            identities.Add(new PlatformIdentity(identity.Kind, value, identity.PublicConsent));
        }

        v.ThrowIfInvalid();

        DisplayName = displayName;
        FullName = fullName;
        AdminNotes = notes;
        Status = data.Status;
        IsDemo = data.IsDemo;
        PlatformIds = [.. data.PlatformIds.Distinct()];
        _identities.Clear();
        _identities.AddRange(identities);
    }

    public void SetPhoto(Guid? assetId) => PhotoAssetId = assetId;

    /// <summary>E8 (LGPD, decided on 03/12/2026): when the person asked to be removed. Results and titles stay.</summary>
    public DateTimeOffset? AnonymizedAt { get; private set; }

    /// <summary>
    /// E8 (LGPD): removes every personal datum and keeps the official results, so tables, statistics and titles do not
    /// change. The name becomes "Participante removido" plus a short code (names are unique).
    /// </summary>
    public void Anonymize(DateTimeOffset now)
    {
        DisplayName = $"Participante removido {Id.ToString("N")[^6..]}";
        FullName = null;
        AdminNotes = null;
        PhotoAssetId = null;
        PlatformIds = [];
        _identities.Clear();
        Status = ParticipantStatus.Inactive;
        ArchivedAt ??= now;
        AnonymizedAt = now;
    }
}

public sealed class PlatformIdentity
{
    private PlatformIdentity()
    {
    }

    internal PlatformIdentity(PlatformIdentityKind kind, string value, bool publicConsent)
    {
        Id = Guid.CreateVersion7();
        Kind = kind;
        Value = value;
        PublicConsent = publicConsent;
    }

    public Guid Id { get; private set; }

    public PlatformIdentityKind Kind { get; private set; }

    /// <summary>Private unless <see cref="PublicConsent"/> is true (DP-10).</summary>
    public string Value { get; private set; } = string.Empty;

    public bool PublicConsent { get; private set; }
}

public sealed record ParticipantData(
    string DisplayName,
    string? FullName,
    ParticipantStatus Status,
    string? AdminNotes,
    bool IsDemo,
    IReadOnlyList<Guid> PlatformIds,
    IReadOnlyList<PlatformIdentityData> Identities);

public sealed record PlatformIdentityData(PlatformIdentityKind Kind, string Value, bool PublicConsent);
