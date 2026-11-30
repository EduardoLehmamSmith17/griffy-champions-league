namespace Griffy.Domain.Audit;

/// <summary>
/// Administrative audit log (PROMPT 09): one line per created, changed or removed record, written automatically on
/// every save. Stores only names (entity, key, changed fields), never values, so no private data is copied here.
/// Append-only; local admin only (the public history of corrections lives in the public files).
/// </summary>
public sealed class AuditEntry
{
    private AuditEntry()
    {
    }

    public long Id { get; private set; }

    public DateTimeOffset At { get; private set; }

    public string Entity { get; private set; } = string.Empty;

    public string EntityKey { get; private set; } = string.Empty;

    public string Action { get; private set; } = string.Empty;

    public string Fields { get; private set; } = string.Empty;

    /// <summary>Trace of the request (same reference shown to the user in errors), to find the detailed log.</summary>
    public string? Reference { get; private set; }

    public static AuditEntry Create(DateTimeOffset at, string entity, string key, string action, IEnumerable<string> fields, string? reference) => new()
    {
        At = at,
        Entity = Truncate(entity, 80),
        EntityKey = Truncate(key, 80),
        Action = Truncate(action, 20),
        Fields = Truncate(string.Join(", ", fields), 1000),
        Reference = reference is null ? null : Truncate(reference, 40),
    };

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
