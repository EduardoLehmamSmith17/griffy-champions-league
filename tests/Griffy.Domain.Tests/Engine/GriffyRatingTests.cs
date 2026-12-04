using System.Text.Json;
using Griffy.Domain.Competition.Engine;
using Shouldly;

namespace Griffy.Domain.Tests.Engine;

/// <summary>MVP 3 E6 (DP-49 to DP-51): Griffy Rating, classic Elo per category.</summary>
public sealed class GriffyRatingTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly DateTimeOffset Start = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    private static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");

    private static StatMatch M(int id, int home, int away, int hg, int ag, int minute, bool bothLose = false) =>
        new(Id(100 + id), Id(home), Id(away), hg, ag, Start.AddMinutes(minute), 3, 1, 0, bothLose);

    private static RatingEntry Of(IReadOnlyList<RatingEntry> list, int n) => list.Single(e => e.ParticipantId == Id(n));

    [Fact]
    public void A_win_between_equals_moves_sixteen_points_each_way()
    {
        var ratings = GriffyRating.Calculate([M(1, 1, 2, 3, 0, 1)]);

        Of(ratings, 1).Rating.ShouldBe(1516);
        Of(ratings, 2).Rating.ShouldBe(1484);
        (Of(ratings, 1).Wins, Of(ratings, 2).Losses).ShouldBe((1, 1));
    }

    [Fact]
    public void The_score_does_not_change_the_gain_and_a_draw_between_equals_changes_nothing()
    {
        var narrow = GriffyRating.Calculate([M(1, 1, 2, 1, 0, 1)]);
        var wide = GriffyRating.Calculate([M(1, 1, 2, 9, 0, 1)]);
        Of(narrow, 1).Rating.ShouldBe(Of(wide, 1).Rating);

        var draw = GriffyRating.Calculate([M(1, 1, 2, 2, 2, 1)]);
        Of(draw, 1).Rating.ShouldBe(1500);
        Of(draw, 1).Draws.ShouldBe(1);
    }

    [Fact]
    public void Beating_a_stronger_opponent_is_worth_more()
    {
        // 1 beats 3 twice (1 goes up), then 2 (still 1500) beats 1 and gains more than 16.
        var ratings = GriffyRating.Calculate([M(1, 1, 3, 1, 0, 1), M(2, 1, 3, 1, 0, 2), M(3, 2, 1, 1, 0, 3)]);
        var change = Of(ratings, 2).History.Single();
        (change.After - change.Before).ShouldBeGreaterThan(16);
    }

    [Fact]
    public void A_double_defeat_is_a_loss_for_both()
    {
        var ratings = GriffyRating.Calculate([M(1, 1, 2, 0, 0, 1, bothLose: true)]);
        Of(ratings, 1).Rating.ShouldBe(1484);
        Of(ratings, 2).Rating.ShouldBe(1484);
        Of(ratings, 1).Losses.ShouldBe(1);
    }

    [Fact]
    public void Same_results_in_any_input_order_give_the_same_ratings()
    {
        // Two matches recorded at the same minute: the match id decides, never the list position.
        StatMatch[] matches = [M(1, 1, 2, 1, 0, 1), M(2, 2, 3, 2, 1, 1), M(3, 3, 1, 0, 0, 2), M(4, 1, 3, 0, 3, 3)];
        var forward = GriffyRating.Calculate(matches);
        var backward = GriffyRating.Calculate(matches.Reverse());

        JsonSerializer.Serialize(backward).ShouldBe(JsonSerializer.Serialize(forward));
        forward.Sum(e => e.Rating).ShouldBe(1500 * 3, 1e-9); // classic Elo: points only change hands
        forward.Sum(e => e.Played).ShouldBe(matches.Length * 2);
    }

    [Fact]
    public void A_correction_changes_the_score_but_not_the_position_of_the_match()
    {
        var before = GriffyRating.Calculate([M(1, 1, 2, 1, 0, 1), M(2, 1, 2, 0, 1, 2)]);
        var corrected = GriffyRating.Calculate([M(1, 1, 2, 0, 1, 1), M(2, 1, 2, 0, 1, 2)]);

        Of(before, 1).History.Select(h => h.MatchId).ShouldBe(Of(corrected, 1).History.Select(h => h.MatchId));
        Of(corrected, 1).Rating.ShouldBeLessThan(Of(before, 1).Rating);
    }

    public sealed record VectorMatch(Guid MatchId, Guid Home, Guid Away, int HomeGoals, int AwayGoals, DateTimeOffset Order, bool BothLose);

    public sealed record VectorEntry(Guid ParticipantId, double Rating, int Played, int Wins, int Draws, int Losses);

    public sealed record RatingVector(string Name, double Initial, double K, IReadOnlyList<VectorMatch> Matches, IReadOnlyList<VectorEntry> Expected);

    private static List<VectorMatch> Sample() =>
    [
        new(Id(105), Id(1), Id(2), 2, 1, Start.AddMinutes(5), false),
        new(Id(101), Id(3), Id(4), 0, 0, Start.AddMinutes(1), false),
        new(Id(103), Id(1), Id(3), 1, 1, Start.AddMinutes(3), false), // penalties decided it: still a draw
        new(Id(102), Id(2), Id(4), 4, 0, Start.AddMinutes(3), false), // same minute as 103: id 102 goes first
        new(Id(104), Id(4), Id(1), 3, 0, Start.AddMinutes(4), false), // walkover counts like any result
        new(Id(106), Id(2), Id(3), 0, 0, Start.AddMinutes(6), true), // double defeat
        new(Id(107), Id(3), Id(1), 2, 5, Start.AddMinutes(7), false),
        new(Id(108), Id(4), Id(2), 1, 2, Start.AddMinutes(8), false),
    ];

    [Fact]
    public void Matches_the_shared_test_vector()
    {
        const string name = "basic";
        var matches = Sample();
        var ratings = GriffyRating.Calculate(matches.Select(m =>
            new StatMatch(m.MatchId, m.Home, m.Away, m.HomeGoals, m.AwayGoals, m.Order, 3, 1, 0, m.BothLose)));
        var vector = new RatingVector(name, GriffyRating.Initial, GriffyRating.K, matches,
            ratings.Select(e => new VectorEntry(e.ParticipantId, Math.Round(e.Rating, 6), e.Played, e.Wins, e.Draws, e.Losses)).ToList());

        if (Environment.GetEnvironmentVariable("GRIFFY_WRITE_DRAW_VECTORS") == "1")
        {
            var repo = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(repo, "GriffyChampionsLeague.slnx")))
            {
                repo = Path.GetDirectoryName(repo.TrimEnd(Path.DirectorySeparatorChar))!;
            }

            var dir = Path.Combine(repo, "packages", "contracts", "test-vectors", "rating");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"{name}.json"), JsonSerializer.Serialize(vector, Json) + "\n");
            return;
        }

        var stored = JsonSerializer.Deserialize<RatingVector>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "rating", $"{name}.json")), Json)!;
        stored.Expected.Select(e => e.ParticipantId).ShouldBe(vector.Expected.Select(e => e.ParticipantId));
        foreach (var (s, v) in stored.Expected.Zip(vector.Expected))
        {
            s.Rating.ShouldBe(v.Rating, 1e-6);
            (s.Played, s.Wins, s.Draws, s.Losses).ShouldBe((v.Played, v.Wins, v.Draws, v.Losses));
        }
    }
}
