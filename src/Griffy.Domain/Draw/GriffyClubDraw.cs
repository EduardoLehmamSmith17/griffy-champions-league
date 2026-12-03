using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Griffy.Domain.Draw;

/// <summary>Players that need a new club with the same stars, and the free clubs of that band.</summary>
public sealed record ClubDrawBand(int StarsTenths, IReadOnlyList<DrawEntrant> Entrants, IReadOnlyList<DrawClub> Clubs);

public sealed record ClubDrawInputs(string Algorithm, Guid EventId, string Event, Guid SeasonId, IReadOnlyList<ClubDrawBand> Bands);

/// <summary>
/// E4 (D23): verifiable draw of new clubs for finalists in a club conflict, algorithm <c>griffy-clubs/1</c>.
/// For each band in order: shuffle the free clubs, shuffle the players (canonical order), the i-th player gets the
/// i-th club. Same random stream as the draw (<see cref="DrawRng"/>); mirrored in TypeScript
/// (packages/contracts/src/draw.ts, <c>runClubDraw</c>) and checked against test-vectors/clubs.
/// </summary>
public static class GriffyClubDraw
{
    public const string Algorithm = "griffy-clubs/1";

    private static readonly JsonSerializerOptions Canonical = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Canonicalize(ClubDrawInputs inputs) => JsonSerializer.Serialize(inputs with
    {
        Bands = inputs.Bands.OrderByDescending(b => b.StarsTenths).Select(b => b with
        {
            Entrants = [.. b.Entrants.OrderBy(e => e.Id.ToString(), StringComparer.Ordinal)],
            Clubs = [.. b.Clubs.OrderBy(c => c.Id.ToString(), StringComparer.Ordinal)],
        }).ToList(),
    }, Canonical);

    public static ClubDrawInputs ParseInputs(string canonical) =>
        JsonSerializer.Deserialize<ClubDrawInputs>(canonical, Canonical) ?? throw new ArgumentException("Invalid club draw inputs.", nameof(canonical));

    public static DrawResult Run(string canonicalInputs, string seedHex)
    {
        var inputs = ParseInputs(canonicalInputs);
        if (inputs.Algorithm != Algorithm)
        {
            throw new ArgumentException($"Unsupported algorithm {inputs.Algorithm}.", nameof(canonicalInputs));
        }

        var rng = new DrawRng(Convert.FromHexString(seedHex), SHA256.HashData(Encoding.UTF8.GetBytes(canonicalInputs)));
        var clubs = new List<DrawClubAssignment>();
        var steps = new List<DrawStep>();
        foreach (var band in inputs.Bands)
        {
            if (band.Clubs.Count < band.Entrants.Count)
            {
                throw new ArgumentException("Not enough free clubs in the band.", nameof(canonicalInputs));
            }

            var shuffledClubs = rng.Shuffle(band.Clubs.Select(c => c.Id).ToList());
            var shuffledEntrants = rng.Shuffle(band.Entrants.Select(e => e.Id).ToList());
            for (var i = 0; i < shuffledEntrants.Count; i++)
            {
                clubs.Add(new DrawClubAssignment(shuffledEntrants[i], shuffledClubs[i]));
                steps.Add(new DrawStep(steps.Count + 1, "club", shuffledEntrants[i], null, shuffledClubs[i]));
            }
        }

        return new DrawResult([], clubs, steps);
    }
}
