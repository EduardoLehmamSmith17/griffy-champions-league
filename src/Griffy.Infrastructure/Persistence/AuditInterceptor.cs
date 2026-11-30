using System.Diagnostics;
using Griffy.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Griffy.Infrastructure.Persistence;

/// <summary>
/// Writes the audit log on every SaveChanges (PROMPT 09): entity, key, action and changed field names. Values are
/// never copied (no private data, no image bytes). Runs inside the same transaction as the change.
/// </summary>
public sealed class AuditInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            Record(context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
        {
            Record(context);
        }

        return base.SavingChanges(eventData, result);
    }

    private void Record(DbContext context)
    {
        var now = clock.GetUtcNow();
        var reference = Activity.Current?.TraceId.ToString();
        var entries = context.ChangeTracker.Entries()
            .Where(e => e.Entity is not AuditEntry && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => AuditEntry.Create(now, Name(e), Key(e), e.State.ToString(), Fields(e), reference))
            .ToList();
        context.Set<AuditEntry>().AddRange(entries);
    }

    private static string Name(EntityEntry e) => e.Metadata.ClrType.Name;

    private static string Key(EntityEntry e) =>
        string.Join("/", e.Metadata.FindPrimaryKey()?.Properties.Select(p => e.Property(p.Name).CurrentValue?.ToString() ?? "?") ?? []);

    private static IEnumerable<string> Fields(EntityEntry e) => e.State == EntityState.Modified
        ? e.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name)
        : [];
}
