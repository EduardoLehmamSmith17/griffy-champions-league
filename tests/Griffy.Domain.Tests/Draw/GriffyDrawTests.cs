using System.Text.Json;
using Griffy.Domain.Draw;
using Shouldly;

namespace Griffy.Domain.Tests.Draw;

public sealed class GriffyDrawTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");

    private static DrawEntrant E(int n, string platform = "PS5") => new(Id(n), $"Jogador {n}", platform);

    private static DrawClub C(int n, int stars) => new(Id(1000 + n), $"Clube {n}", stars);

    public static DrawInputs Sample(string name) => name switch
    {
        "two-pools-groups-and-clubs" => new DrawInputs(GriffyDraw.Algorithm, Id(900), Id(901), "Griffy Champions League · Temporada 1", "Divisão única",
            [
                new DrawPool(["PS5"], [.. Enumerable.Range(1, 8).Select(i => E(i))], [4, 4]),
                new DrawPool(["XBOX_SERIES", "PC"], [E(9, "XBOX_SERIES"), E(10, "XBOX_SERIES"), E(11, "PC"), E(12, "XBOX_SERIES")], [4]),
            ],
            new DrawClubs([C(1, 50), C(2, 50), C(3, 50), C(4, 50), C(5, 50), C(6, 50), C(7, 50), C(8, 50), C(9, 50), C(10, 50)],
                [C(11, 45), C(12, 45), C(13, 45), C(14, 45), C(15, 45)], 2)),
        "uneven-groups-only" => new DrawInputs(GriffyDraw.Algorithm, Id(902), Id(903), "Liga Teste", "Série A",
            [new DrawPool(["PS5"], [.. Enumerable.Range(1, 7).Select(i => E(i))], [4, 3])], null),
        "clubs-only" => new DrawInputs(GriffyDraw.Algorithm, Id(904), Id(905), "Copa Teste", "Única",
            [new DrawPool(["PS5", "PC"], [E(1), E(2, "PC"), E(3)], [3])],
            new DrawClubs([C(1, 50)], [C(2, 45), C(3, 45), C(4, 45)], 2)),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private const string Seed = "6f1d2a9c4b7e8f00112233445566778899aabbccddeeff00112233445566770f";

    [Fact]
    public void Same_seed_and_inputs_give_the_same_result()
    {
        var canonical = GriffyDraw.Canonicalize(Sample("two-pools-groups-and-clubs"));
        var a = GriffyDraw.Run(canonical, Seed);
        var b = GriffyDraw.Run(canonical, Seed);
        JsonSerializer.Serialize(a).ShouldBe(JsonSerializer.Serialize(b));
    }

    [Fact]
    public void Different_seed_gives_a_different_result()
    {
        var canonical = GriffyDraw.Canonicalize(Sample("two-pools-groups-and-clubs"));
        var other = "00" + Seed[2..];
        JsonSerializer.Serialize(GriffyDraw.Run(canonical, Seed)).ShouldNotBe(JsonSerializer.Serialize(GriffyDraw.Run(canonical, other)));
    }

    [Fact]
    public void Restrictions_are_respected_by_construction()
    {
        var inputs = Sample("two-pools-groups-and-clubs");
        var result = GriffyDraw.Run(GriffyDraw.Canonicalize(inputs), Seed);

        result.Groups.Select(g => g.Name).ShouldBe(["A", "B", "C"]);
        result.Groups.Select(g => g.ParticipantIds.Count).ShouldBe([4, 4, 4]);
        // D1: PS5 players only share groups with PS5 players; the cross-play pool stays separate.
        var ps5 = inputs.Pools[0].Entrants.Select(e => e.Id).ToHashSet();
        result.Groups.Take(2).SelectMany(g => g.ParticipantIds).ShouldAllBe(id => ps5.Contains(id));
        result.Groups[2].ParticipantIds.ShouldBe(inputs.Pools[1].Entrants.Select(e => e.Id), ignoreOrder: true);

        // Every entrant gets exactly one club; clubs never repeat; the 10 guaranteed clubs are all used.
        result.Clubs.Select(c => c.ParticipantId).ShouldBe(inputs.Pools.SelectMany(p => p.Entrants).Select(e => e.Id), ignoreOrder: true);
        result.Clubs.Select(c => c.ClubId).Distinct().Count().ShouldBe(12);
        inputs.Clubs!.Guaranteed.Select(c => c.Id).ShouldAllBe(id => result.Clubs.Any(c => c.ClubId == id));
        result.Clubs.Count(c => inputs.Clubs.CutoffBand.Any(b => b.Id == c.ClubId)).ShouldBe(2);

        result.Steps.Select(s => s.Order).ShouldBe(Enumerable.Range(1, 24));
    }

    [Fact]
    public void Canonical_form_ignores_input_order()
    {
        var inputs = Sample("uneven-groups-only");
        var reversed = inputs with { Pools = [inputs.Pools[0] with { Entrants = [.. inputs.Pools[0].Entrants.Reverse()] }] };
        GriffyDraw.Canonicalize(inputs).ShouldBe(GriffyDraw.Canonicalize(reversed));
    }

    [Fact]
    public void Commitment_is_the_sha256_of_the_seed_bytes() =>
        GriffyDraw.Commitment("00".PadRight(64, '0')).ShouldBe("66687aadf862bd776c8fc18b8e9f8e20089714856ee233b3902a591d0d5f2925");

    [Fact]
    public void Uniform_has_no_obvious_bias()
    {
        // 3 items → 6 permutations; 6000 independent shuffles should spread evenly (loose bound, deterministic seeds).
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < 6000; i++)
        {
            var rng = new DrawRng(BitConverter.GetBytes(i), new byte[32]);
            var key = string.Concat(rng.Shuffle([1, 2, 3]));
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        counts.Count.ShouldBe(6);
        counts.Values.ShouldAllBe(c => c > 850 && c < 1150);
    }

    [Fact]
    public void Group_names_continue_after_z()
    {
        GriffyDraw.GroupName(0).ShouldBe("A");
        GriffyDraw.GroupName(25).ShouldBe("Z");
        GriffyDraw.GroupName(26).ShouldBe("AA");
    }

    [Fact]
    public void Inconsistent_inputs_are_rejected()
    {
        var inputs = Sample("uneven-groups-only");
        var broken = inputs with { Pools = [inputs.Pools[0] with { GroupSizes = [4, 4] }] };
        Should.Throw<ArgumentException>(() => GriffyDraw.Run(GriffyDraw.Canonicalize(broken), Seed));
    }

    /// <summary>
    /// Shared vectors: the TypeScript verifier must reproduce exactly these results.
    /// Regenerate (only when the algorithm version changes) with GRIFFY_WRITE_DRAW_VECTORS=1.
    /// </summary>
    [Theory]
    [InlineData("two-pools-groups-and-clubs")]
    [InlineData("uneven-groups-only")]
    [InlineData("clubs-only")]
    public void Matches_the_shared_test_vectors(string name)
    {
        var canonical = GriffyDraw.Canonicalize(Sample(name));
        var vector = new DrawVector(name, canonical, GriffyDraw.InputsHash(canonical), Seed, GriffyDraw.Commitment(Seed), GriffyDraw.Run(canonical, Seed));
        var path = Path.Combine(AppContext.BaseDirectory, "test-vectors", "draw", $"{name}.json");

        if (Environment.GetEnvironmentVariable("GRIFFY_WRITE_DRAW_VECTORS") == "1")
        {
            var repo = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(repo, "GriffyChampionsLeague.slnx")))
            {
                repo = Path.GetDirectoryName(repo.TrimEnd(Path.DirectorySeparatorChar))!;
            }

            File.WriteAllText(Path.Combine(repo, "packages", "contracts", "test-vectors", "draw", $"{name}.json"), JsonSerializer.Serialize(vector, Json) + "\n");
            return;
        }

        var stored = JsonSerializer.Deserialize<DrawVector>(File.ReadAllText(path), Json)!;
        stored.InputsCanonical.ShouldBe(vector.InputsCanonical);
        stored.InputsHash.ShouldBe(vector.InputsHash);
        stored.Commitment.ShouldBe(vector.Commitment);
        JsonSerializer.Serialize(stored.Expected).ShouldBe(JsonSerializer.Serialize(vector.Expected));
    }

    public sealed record DrawVector(string Name, string InputsCanonical, string InputsHash, string Seed, string Commitment, DrawResult Expected);
}
