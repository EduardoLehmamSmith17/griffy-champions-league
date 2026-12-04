using System.Globalization;
using System.Text;
using Griffy.Application.Common;
using Griffy.Domain.Common;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Participants;

/// <summary>
/// R6 (D21): one person = one participant. EA ID, PSN, Xbox gamertag, Steam and Nintendo identifiers are unique per
/// kind across all players (case ignored); "Outro" is free text and never compared.
/// </summary>
public static class IdentityRules
{
    public static bool IsUnique(PlatformIdentityKind kind) => kind != PlatformIdentityKind.Other;

    /// <summary>The player who already has this identifier (archived ones included), or null.</summary>
    public static async Task<Participant?> FindAsync(IAppDbContext db, PlatformIdentityKind kind, string value, Guid? except, CancellationToken ct)
    {
        if (!IsUnique(kind) || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // Few players per league: compared in memory, ignoring case, without any pattern matching.
        var trimmed = value.Trim();
        var candidates = await db.Participants.Where(p => p.Id != except && p.Identities.Any(i => i.Kind == kind)).ToListAsync(ct);
        return candidates.FirstOrDefault(p => p.Identities.Any(i => i.Kind == kind && string.Equals(i.Value, trimmed, StringComparison.OrdinalIgnoreCase)));
    }

    public static async Task EnsureUniqueAsync(IAppDbContext db, Participant participant, CancellationToken ct)
    {
        var v = new Validator();
        for (var i = 0; i < participant.Identities.Count; i++)
        {
            var identity = participant.Identities[i];
            if (await FindAsync(db, identity.Kind, identity.Value, participant.Id, ct) is { } owner)
            {
                v.Require(false, $"identities[{i}].value",
                    $"R6: este identificador já é de {owner.DisplayName}{(owner.ArchivedAt is null ? string.Empty : " (arquivado)")}. Uma pessoa tem um único cadastro: use “Unificar” em Participantes.");
            }
        }

        v.ThrowIfInvalid();
    }

    /// <summary>Name key used to spot the same person written differently: no accents, case, spaces or punctuation.</summary>
    public static string NameKey(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}
