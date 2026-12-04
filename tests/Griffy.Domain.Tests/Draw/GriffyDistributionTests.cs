using System.Text.Json;
using Griffy.Domain.Draw;
using Shouldly;

namespace Griffy.Domain.Tests.Draw;

/// <summary>E3: verifiable distribution between parallels (griffy-distribution/1).</summary>
public sealed class GriffyDistributionTests
{
    private const string Seed = "6f1d2a9c4b7e8f00112233445566778899aabbccddeeff00112233445566770f";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");

    private static DrawEntrant E(int n, string platform = "PS5") => new(Id(n), $"Jogador {n}", platform);

    private static DistributionTarget T(int n) => new(Id(500 + n), $"Chave {(char)('A' + n)} · Dezembro");

    public static DistributionInputs Sample(string name) => name switch
    {
        "random-one-bucket" => new DistributionInputs(GriffyDistribution.Algorithm, Id(900), "Griffy Cup Dezembro", GriffyDistribution.Random,
            [T(0), T(1), T(2)], [new DistributionBucket(["PS5"], [.. Enumerable.Range(1, 10).Select(i => E(i))])]),
        "random-by-platform" => new DistributionInputs(GriffyDistribution.Algorithm, Id(901), "Griffy Cup Dezembro", GriffyDistribution.Random,
            [T(0), T(1)],
            [
                new DistributionBucket(["PC"], [E(1, "PC"), E(2, "PC"), E(3, "PC")]),
                new DistributionBucket(["PS5"], [.. Enumerable.Range(4, 6).Select(i => E(i))]),
            ]),
        "zigzag-by-platform" => new DistributionInputs(GriffyDistribution.Algorithm, Id(902), "Copa do Streamer", GriffyDistribution.ZigZag,
            [T(0), T(1), T(2)],
            [
                new DistributionBucket(["PS5"], [.. Enumerable.Range(1, 7).Select(i => E(i))]),
                new DistributionBucket(["XBOX_SERIES"], [E(8, "XBOX_SERIES"), E(9, "XBOX_SERIES")]),
            ]),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static DrawResult Run(DistributionInputs inputs, string seed = Seed) => GriffyDistribution.Run(GriffyDistribution.Canonicalize(inputs), seed);

    [Fact]
    public void Zigzag_is_a_deterministic_snake_by_the_published_ranking()
    {
        var inputs = new DistributionInputs(GriffyDistribution.Algorithm, Id(1), "Evento", GriffyDistribution.ZigZag,
            [T(0), T(1), T(2)], [new DistributionBucket(["PS5"], [.. Enumerable.Range(1, 8).Select(i => E(i))])]);

        var a = Run(inputs);
        var b = Run(inputs, "00" + Seed[2..]); // the seed plays no part

        a.Groups.Select(g => g.ParticipantIds).ShouldBe(b.Groups.Select(g => g.ParticipantIds));
        a.Groups[0].ParticipantIds.ShouldBe([Id(1), Id(6), Id(7)]);
        a.Groups[1].ParticipantIds.ShouldBe([Id(2), Id(5), Id(8)]);
        a.Groups[2].ParticipantIds.ShouldBe([Id(3), Id(4)]);
    }

    [Fact]
    public void The_zigzag_continues_across_platforms_and_keeps_each_platform_spread()
    {
        var result = Run(Sample("zigzag-by-platform"));

        result.Groups.Select(g => g.ParticipantIds.Count).ShouldBe([3, 3, 3]);
        // PS5 (7 players) at most one apart between competitions; the 2 Xbox players in different competitions.
        var ps5 = result.Groups.Select(g => g.ParticipantIds.Count(p => IdNumber(p) <= 7)).ToList();
        (ps5.Max() - ps5.Min()).ShouldBeLessThanOrEqualTo(1);
        result.Groups.Count(g => g.ParticipantIds.Any(p => IdNumber(p) >= 8)).ShouldBe(2);
    }

    [Fact]
    public void Random_is_balanced_and_platform_by_platform_spread()
    {
        var result = Run(Sample("random-by-platform"));

        result.Groups.Select(g => g.ParticipantIds.Count).Order().ShouldBe([4, 5]);
        foreach (var bucket in new[] { (1, 3), (4, 9) })
        {
            var counts = result.Groups.Select(g => g.ParticipantIds.Count(p => IdNumber(p) >= bucket.Item1 && IdNumber(p) <= bucket.Item2)).ToList();
            (counts.Max() - counts.Min()).ShouldBeLessThanOrEqualTo(1);
        }

        result.Groups.SelectMany(g => g.ParticipantIds).Distinct().Count().ShouldBe(9);
        result.Clubs.ShouldBeEmpty();
    }

    [Fact]
    public void Random_depends_on_the_seed_and_ignores_the_order_of_the_list()
    {
        var inputs = Sample("random-one-bucket");
        var reversed = inputs with { Buckets = [inputs.Buckets[0] with { Entrants = [.. inputs.Buckets[0].Entrants.Reverse()] }] };

        GriffyDistribution.Canonicalize(reversed).ShouldBe(GriffyDistribution.Canonicalize(inputs));
        JsonSerializer.Serialize(Run(reversed)).ShouldBe(JsonSerializer.Serialize(Run(inputs)));
        JsonSerializer.Serialize(Run(inputs, "11" + Seed[2..])).ShouldNotBe(JsonSerializer.Serialize(Run(inputs)));
    }

    [Fact]
    public void Inconsistent_inputs_are_rejected()
    {
        var inputs = Sample("random-one-bucket");
        Should.Throw<ArgumentException>(() => Run(inputs with { Targets = [T(0)] }));
        Should.Throw<ArgumentException>(() => Run(inputs with { Mode = "potes" }));
    }

    /// <summary>Shared vectors for the TypeScript verifier. Regenerate (only when the algorithm changes) with GRIFFY_WRITE_DRAW_VECTORS=1.</summary>
    [Theory]
    [InlineData("random-one-bucket")]
    [InlineData("random-by-platform")]
    [InlineData("zigzag-by-platform")]
    public void Matches_the_shared_test_vectors(string name)
    {
        var canonical = GriffyDistribution.Canonicalize(Sample(name));
        var vector = new GriffyDrawTests.DrawVector(name, canonical, GriffyDraw.InputsHash(canonical), Seed, GriffyDraw.Commitment(Seed), GriffyDistribution.Run(canonical, Seed));

        if (Environment.GetEnvironmentVariable("GRIFFY_WRITE_DRAW_VECTORS") == "1")
        {
            var repo = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(repo, "GriffyChampionsLeague.slnx")))
            {
                repo = Path.GetDirectoryName(repo.TrimEnd(Path.DirectorySeparatorChar))!;
            }

            var dir = Path.Combine(repo, "packages", "contracts", "test-vectors", "distribution");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"{name}.json"), JsonSerializer.Serialize(vector, Json) + "\n");
            return;
        }

        var stored = JsonSerializer.Deserialize<GriffyDrawTests.DrawVector>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "distribution", $"{name}.json")), Json)!;
        stored.InputsCanonical.ShouldBe(vector.InputsCanonical);
        stored.InputsHash.ShouldBe(vector.InputsHash);
        JsonSerializer.Serialize(stored.Expected).ShouldBe(JsonSerializer.Serialize(vector.Expected));
    }

    private static int IdNumber(Guid id) => int.Parse(id.ToString()[^12..], System.Globalization.CultureInfo.InvariantCulture);
}
