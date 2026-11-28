namespace Griffy.Domain.Competition.Engine;

/// <summary>Who may face whom in a stage (D1). The first stage defaults to <see cref="SamePlatform"/>.</summary>
public enum PlatformPolicy
{
    SamePlatform = 0,
    CompatiblePlatforms = 1,
    Free = 2,
}

public sealed record Entrant(Guid ParticipantId, Guid PlatformId);

/// <summary>A pot of entrants that may be drawn into the same groups, with the planned group sizes.</summary>
public sealed record GroupPool(IReadOnlyList<Guid> PlatformIds, IReadOnlyList<Guid> ParticipantIds, IReadOnlyList<int> GroupSizes);

public enum PlanIssueCode
{
    /// <summary>A pool has fewer than 2 entrants: blocked until the organizer decides (DP-02).</summary>
    InsufficientEntrants = 0,

    /// <summary>An authorized merge mixes platforms that are not in the same compatibility group of the game version.</summary>
    MergeNotCompatible = 1,

    InvalidGroupSize = 2,
}

public sealed record PlanIssue(PlanIssueCode Code, IReadOnlyList<Guid> PlatformIds);

public sealed record GroupPlan(IReadOnlyList<GroupPool> Pools, IReadOnlyList<PlanIssue> Issues)
{
    public bool IsFeasible => Issues.Count == 0;
}

/// <summary>
/// Splits entrants into pools according to the platform policy and computes balanced group sizes per pool.
/// Never resolves an infeasible situation by itself: it reports issues and the organizer decides (PRD §6, DP-02).
/// </summary>
public static class GroupPlanner
{
    public const int MinGroupSize = 2;

    /// <param name="compatibilityGroups">Cross-play groups of the game version (data, not code).</param>
    /// <param name="authorizedMerges">DP-02 exceptions: platforms the organizer allowed to share a pool in a SamePlatform stage.</param>
    public static GroupPlan Plan(
        IReadOnlyList<Entrant> entrants,
        PlatformPolicy policy,
        int targetGroupSize,
        IReadOnlyList<IReadOnlyCollection<Guid>> compatibilityGroups,
        IReadOnlyList<IReadOnlyCollection<Guid>> authorizedMerges)
    {
        var issues = new List<PlanIssue>();
        if (targetGroupSize < MinGroupSize)
        {
            issues.Add(new PlanIssue(PlanIssueCode.InvalidGroupSize, []));
            return new GroupPlan([], issues);
        }

        var platformsWithEntrants = entrants.Select(e => e.PlatformId).Distinct().OrderBy(p => p).ToList();
        var poolPlatforms = policy switch
        {
            PlatformPolicy.Free => [platformsWithEntrants],
            PlatformPolicy.CompatiblePlatforms => Partition(platformsWithEntrants, compatibilityGroups),
            _ => Partition(platformsWithEntrants, ValidMerges(authorizedMerges, compatibilityGroups, issues)),
        };

        var pools = new List<GroupPool>();
        foreach (var platforms in poolPlatforms.Where(p => p.Count > 0))
        {
            var members = entrants.Where(e => platforms.Contains(e.PlatformId)).Select(e => e.ParticipantId).ToList();
            if (members.Count < MinGroupSize)
            {
                issues.Add(new PlanIssue(PlanIssueCode.InsufficientEntrants, platforms));
            }

            pools.Add(new GroupPool(platforms, members, GroupSizes(members.Count, targetGroupSize)));
        }

        return new GroupPlan(pools, issues);
    }

    /// <summary>Balanced sizes (differ by at most one) as close as possible to the target, never below 2.</summary>
    public static IReadOnlyList<int> GroupSizes(int entrants, int targetGroupSize)
    {
        if (entrants < MinGroupSize)
        {
            return entrants == 0 ? [] : [entrants];
        }

        var groups = Math.Max(1, (int)Math.Round((double)entrants / targetGroupSize, MidpointRounding.AwayFromZero));
        while (groups > 1 && entrants / groups < MinGroupSize)
        {
            groups--;
        }

        var baseSize = entrants / groups;
        var remainder = entrants % groups;
        return Enumerable.Range(0, groups).Select(i => baseSize + (i < remainder ? 1 : 0)).ToList();
    }

    private static List<IReadOnlyCollection<Guid>> ValidMerges(
        IReadOnlyList<IReadOnlyCollection<Guid>> merges,
        IReadOnlyList<IReadOnlyCollection<Guid>> compatibilityGroups,
        List<PlanIssue> issues)
    {
        var valid = new List<IReadOnlyCollection<Guid>>();
        foreach (var merge in merges)
        {
            if (compatibilityGroups.Any(group => merge.All(group.Contains)))
            {
                valid.Add(merge);
            }
            else
            {
                issues.Add(new PlanIssue(PlanIssueCode.MergeNotCompatible, [.. merge]));
            }
        }

        return valid;
    }

    /// <summary>Each platform goes to the first set containing it; platforms in no set form their own pool.</summary>
    private static List<List<Guid>> Partition(IReadOnlyList<Guid> platforms, IReadOnlyList<IReadOnlyCollection<Guid>> sets)
    {
        var result = new List<List<Guid>>();
        var assigned = new HashSet<Guid>();
        foreach (var set in sets)
        {
            var pool = platforms.Where(p => set.Contains(p) && !assigned.Contains(p)).ToList();
            if (pool.Count > 0)
            {
                assigned.UnionWith(pool);
                result.Add(pool);
            }
        }

        result.AddRange(platforms.Where(p => !assigned.Contains(p)).Select(p => new List<Guid> { p }));
        return result;
    }
}
