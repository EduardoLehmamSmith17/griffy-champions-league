using System.Text.Json;
using Griffy.Domain.Draw;
using Shouldly;

namespace Griffy.Domain.Tests.Draw;

/// <summary>E4 (D23): verifiable draw of new clubs for finalists in a club conflict (griffy-clubs/1).</summary>
public sealed class GriffyClubDrawTests
{
    private const string Seed = "0a1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3d4e5f60718293a4b5c6d7e8f9";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");

    private static DrawEntrant E(int n) => new(Id(n), $"Finalista {n}", "PS5");

    private static DrawClub C(int n, int stars) => new(Id(700 + n), $"Clube {n}", stars);

    public static ClubDrawInputs Sample(string name) => name switch
    {
        "one-band" => new ClubDrawInputs(GriffyClubDraw.Algorithm, Id(900), "Griffy Cup Dezembro", Id(950),
            [new ClubDrawBand(50, [E(1), E(2)], [C(1, 50), C(2, 50), C(3, 50), C(4, 50)])]),
        "two-bands" => new ClubDrawInputs(GriffyClubDraw.Algorithm, Id(901), "Copa do Streamer", Id(951),
            [
                new ClubDrawBand(45, [E(3)], [C(5, 45), C(6, 45)]),
                new ClubDrawBand(50, [E(1), E(2)], [C(1, 50), C(2, 50), C(3, 50)]),
            ]),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static DrawResult Run(ClubDrawInputs inputs, string seed = Seed) => GriffyClubDraw.Run(GriffyClubDraw.Canonicalize(inputs), seed);

    [Fact]
    public void Every_player_gets_a_distinct_club_of_the_same_band()
    {
        var inputs = Sample("two-bands");
        var result = Run(inputs);

        result.Groups.ShouldBeEmpty();
        result.Clubs.Count.ShouldBe(3);
        result.Clubs.Select(c => c.ClubId).Distinct().Count().ShouldBe(3);
        foreach (var band in inputs.Bands)
        {
            var clubs = band.Clubs.Select(c => c.Id).ToHashSet();
            foreach (var entrant in band.Entrants)
            {
                clubs.ShouldContain(result.Clubs.Single(c => c.ParticipantId == entrant.Id).ClubId);
            }
        }
    }

    [Fact]
    public void Same_inputs_and_seed_give_the_same_result_whatever_the_order()
    {
        var inputs = Sample("one-band");
        var reversed = inputs with { Bands = [inputs.Bands[0] with { Entrants = [.. inputs.Bands[0].Entrants.Reverse()], Clubs = [.. inputs.Bands[0].Clubs.Reverse()] }] };

        JsonSerializer.Serialize(Run(reversed)).ShouldBe(JsonSerializer.Serialize(Run(inputs)));
    }

    [Fact]
    public void A_band_without_enough_free_clubs_is_rejected()
    {
        var inputs = Sample("one-band");
        Should.Throw<ArgumentException>(() => Run(inputs with { Bands = [inputs.Bands[0] with { Clubs = [C(1, 50)] }] }));
        Should.Throw<ArgumentException>(() => Run(inputs with { Algorithm = "griffy-clubs/9" }));
    }

    /// <summary>Shared vectors for the TypeScript verifier. Regenerate (only when the algorithm changes) with GRIFFY_WRITE_DRAW_VECTORS=1.</summary>
    [Theory]
    [InlineData("one-band")]
    [InlineData("two-bands")]
    public void Matches_the_shared_test_vectors(string name)
    {
        var canonical = GriffyClubDraw.Canonicalize(Sample(name));
        var vector = new GriffyDrawTests.DrawVector(name, canonical, GriffyDraw.InputsHash(canonical), Seed, GriffyDraw.Commitment(Seed), GriffyClubDraw.Run(canonical, Seed));

        if (Environment.GetEnvironmentVariable("GRIFFY_WRITE_DRAW_VECTORS") == "1")
        {
            var repo = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(repo, "GriffyChampionsLeague.slnx")))
            {
                repo = Path.GetDirectoryName(repo.TrimEnd(Path.DirectorySeparatorChar))!;
            }

            var dir = Path.Combine(repo, "packages", "contracts", "test-vectors", "clubs");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"{name}.json"), JsonSerializer.Serialize(vector, Json) + "\n");
            return;
        }

        var stored = JsonSerializer.Deserialize<GriffyDrawTests.DrawVector>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "clubs", $"{name}.json")), Json)!;
        stored.InputsCanonical.ShouldBe(vector.InputsCanonical);
        stored.InputsHash.ShouldBe(vector.InputsHash);
        JsonSerializer.Serialize(stored.Expected).ShouldBe(JsonSerializer.Serialize(vector.Expected));
    }
}
