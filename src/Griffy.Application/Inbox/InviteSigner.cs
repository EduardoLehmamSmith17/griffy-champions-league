using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Griffy.Domain.Inbox;

namespace Griffy.Application.Inbox;

/// <summary>
/// Invite signing keys (ADR-007), only from user-secrets/environment, never from the repository:
/// <c>Invites:CurrentKid</c> and <c>Invites:Keys:&lt;kid&gt;</c> (base64, at least 32 bytes). The inbox Worker
/// holds the same keys in its secrets and only verifies.
/// </summary>
public sealed class InviteOptions
{
    public const string SectionName = "Invites";

    public string? CurrentKid { get; init; }

    public Dictionary<string, string> Keys { get; init; } = [];
}

/// <summary>
/// Signs invite links: <c>v1.&lt;base64url claims&gt;.&lt;base64url HMAC-SHA256 of "v1.&lt;claims&gt;"&gt;</c>.
/// Claims are written in a fixed order so the Worker (Web Crypto) verifies exactly these bytes; the shared test
/// vector is packages/contracts/fixtures/invite-vector.example.json.
/// </summary>
public sealed class InviteSigner(InviteOptions options)
{
    public bool IsConfigured =>
        options.CurrentKid is { } kid && KidPattern(kid) && options.Keys.TryGetValue(kid, out var text) && Decode(text) is { Length: >= 32 };

    public string Sign(Invite invite)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Invite keys are not configured.");
        }

        var kid = options.CurrentKid!;
        return Sign(kid, Decode(options.Keys[kid])!, invite.Id, KindClaim(invite.Kind),
            invite.SeasonId, invite.TeamId, invite.ExpiresAt.ToUnixTimeSeconds());
    }

    /// <summary>The kind in the signed claims must match the kind registered in the Worker (captain, player, competitor).</summary>
    public static string KindClaim(InviteKind kind) => kind switch
    {
        InviteKind.Captain => "captain",
        InviteKind.Player => "player",
        InviteKind.Competitor => "competitor",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Sign(string kid, byte[] secret, Guid invite, string kind, Guid season, Guid team, long expiresAt)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("kid", kid);
            writer.WriteString("inv", invite.ToString("D"));
            writer.WriteString("kind", kind);
            writer.WriteString("season", season.ToString("D"));
            writer.WriteString("team", team.ToString("D"));
            writer.WriteNumber("exp", expiresAt);
            writer.WriteEndObject();
        }

        var claims = Base64Url(buffer.WrittenSpan);
        var mac = HMACSHA256.HashData(secret, Encoding.ASCII.GetBytes($"v1.{claims}"));
        return $"v1.{claims}.{Base64Url(mac)}";
    }

    private static string Base64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool KidPattern(string kid) => kid.Length is >= 1 and <= 16 && kid.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c));

    private static byte[]? Decode(string text)
    {
        try
        {
            return Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
