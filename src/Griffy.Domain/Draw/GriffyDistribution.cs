using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Griffy.Domain.Draw;

/// <summary>One competition that receives players in a distribution, in the published order.</summary>
public sealed record DistributionTarget(Guid Id, string Name);

/// <summary>Players distributed together: one per platform when the distribution is by platform, otherwise all of them.</summary>
public sealed record DistributionBucket(IReadOnlyList<string> Platforms, IReadOnlyList<DrawEntrant> Entrants);

/// <summary>Everything published before a distribution (E3, D20). For zigzag the order of each bucket is the ranking.</summary>
public sealed record DistributionInputs(
    string Algorithm,
    Guid EventId,
    string Event,
    string Mode,
    IReadOnlyList<DistributionTarget> Targets,
    IReadOnlyList<DistributionBucket> Buckets);

/// <summary>
/// Verifiable distribution of players between the parallel competitions of an event, algorithm
/// <c>griffy-distribution/1</c> (MVP 3, E3). Pure and deterministic; mirrored in TypeScript
/// (packages/contracts/src/distribution.ts) and checked against packages/contracts/test-vectors/distribution.
///
/// Modes:
/// <list type="bullet">
/// <item><c>random</c>: the first competition to receive a player is drawn, then each bucket is shuffled and dealt in
/// turn (A, B, C, A, B…), continuing across buckets so the sizes never differ by more than one.</item>
/// <item><c>zigzag</c>: snake by the published ranking (1st to A, 2nd to B… last competition twice, then back),
/// continuing across buckets. Uses no random numbers: the published order decides everything.</item>
/// </list>
/// Random numbers come from the same HMAC-SHA256 stream as the draw (<see cref="DrawRng"/>). The result reuses the
/// draw result shape: one group per competition, in the order of the targets.
/// </summary>
public static class GriffyDistribution
{
    public const string Algorithm = "griffy-distribution/1";
    public const string Random = "random";
    public const string ZigZag = "zigzag";

    private static readonly JsonSerializerOptions Canonical = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Canonical JSON: random buckets are sorted by id; zigzag buckets keep the ranking order.</summary>
    public static string Canonicalize(DistributionInputs inputs)
    {
        var sorted = inputs.Mode == Random
            ? inputs with { Buckets = inputs.Buckets.Select(b => b with { Entrants = [.. b.Entrants.OrderBy(e => e.Id.ToString(), StringComparer.Ordinal)] }).ToList() }
            : inputs;
        return JsonSerializer.Serialize(sorted, Canonical);
    }

    public static DistributionInputs ParseInputs(string canonical) =>
        JsonSerializer.Deserialize<DistributionInputs>(canonical, Canonical) ?? throw new ArgumentException("Invalid distribution inputs.", nameof(canonical));

    public static DrawResult Run(string canonicalInputs, string seedHex)
    {
        var inputs = ParseInputs(canonicalInputs);
        if (inputs.Algorithm != Algorithm)
        {
            throw new ArgumentException($"Unsupported algorithm {inputs.Algorithm}.", nameof(canonicalInputs));
        }

        if (inputs.Mode is not (Random or ZigZag))
        {
            throw new ArgumentException($"Unsupported mode {inputs.Mode}.", nameof(canonicalInputs));
        }

        var n = inputs.Targets.Count;
        if (n < 2)
        {
            throw new ArgumentException("A distribution needs at least two competitions.", nameof(canonicalInputs));
        }

        var rng = new DrawRng(Convert.FromHexString(seedHex), SHA256.HashData(Encoding.UTF8.GetBytes(canonicalInputs)));
        var members = inputs.Targets.Select(_ => new List<Guid>()).ToList();
        var steps = new List<DrawStep>();
        var start = inputs.Mode == Random ? rng.Uniform(n) : 0;
        var k = 0;

        foreach (var bucket in inputs.Buckets)
        {
            var order = inputs.Mode == Random ? rng.Shuffle(bucket.Entrants.Select(e => e.Id).ToList()) : bucket.Entrants.Select(e => e.Id).ToList();
            foreach (var id in order)
            {
                var target = inputs.Mode == Random ? (start + k) % n : Snake(k, n);
                k++;
                members[target].Add(id);
                steps.Add(new DrawStep(steps.Count + 1, "group", id, inputs.Targets[target].Name, null));
            }
        }

        var groups = inputs.Targets.Select((t, i) => new DrawGroup(t.Name, [], members[i])).ToList();
        return new DrawResult(groups, [], steps);
    }

    /// <summary>Position k of the snake over n competitions: 0, 1 … n-1, n-1 … 1, 0, 0, 1 …</summary>
    public static int Snake(int k, int n) => k / n % 2 == 0 ? k % n : n - 1 - (k % n);
}
