namespace Griffy.Application.Common;

/// <summary>
/// Feature flags (ADR-010): new features ship switched off and are turned on later in the configuration
/// (section "Features" of appsettings, user-secrets or environment). The same values reach the admin through
/// /api/health and the public site through the manifest, so both sides always agree. Unknown names are ignored.
/// </summary>
public sealed class FeatureFlags
{
    public const string SectionName = "Features";

    /// <summary>MVP 3 events: several championships grouped (parallel, final, divisions), hub and event pages.</summary>
    public const string Events = "events";

    /// <summary>Every flag the code knows, in the published order (camelCase, as the manifest and the admin read them).</summary>
    public static readonly IReadOnlyList<string> Known = [Events];

    private readonly HashSet<string> _enabled;

    public FeatureFlags(IReadOnlyDictionary<string, bool>? values = null)
    {
        _enabled = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, on) in values ?? new Dictionary<string, bool>())
        {
            var known = Known.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
            if (on && known is not null)
            {
                _enabled.Add(known);
            }
        }
    }

    /// <summary>Everything off (the default of production until the organizer turns a feature on).</summary>
    public static FeatureFlags None { get; } = new();

    public bool IsEnabled(string name) => _enabled.Contains(name);

    /// <summary>All known flags with their state (what the manifest and /api/health publish).</summary>
    public IReadOnlyDictionary<string, bool> Snapshot() => Known.ToDictionary(k => k, IsEnabled, StringComparer.Ordinal);
}
