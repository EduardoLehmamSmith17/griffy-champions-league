using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Griffy.Domain.Draw;

public sealed record DrawEntrant(Guid Id, string Name, string Platform);

/// <summary>A pot of entrants that may share groups (one per platform, or a cross-play merge) with its group sizes.</summary>
public sealed record DrawPool(IReadOnlyList<string> Platforms, IReadOnlyList<DrawEntrant> Entrants, IReadOnlyList<int> GroupSizes);

public sealed record DrawClub(Guid Id, string Name, int StarsTenths);

/// <summary>DP-03 star pool: whole bands are guaranteed; <see cref="CutoffSlots"/> clubs are drawn from the cut-off band.</summary>
public sealed record DrawClubs(IReadOnlyList<DrawClub> Guaranteed, IReadOnlyList<DrawClub> CutoffBand, int CutoffSlots);

/// <summary>
/// Everything that influences the result, published BEFORE the draw together with the commitment (D7).
/// Entrants and clubs are listed in canonical order (by id).
/// </summary>
public sealed record DrawInputs(
    string Algorithm,
    Guid SeasonId,
    Guid DivisionId,
    string Season,
    string Division,
    IReadOnlyList<DrawPool> Pools,
    DrawClubs? Clubs);

public sealed record DrawGroup(string Name, IReadOnlyList<string> Platforms, IReadOnlyList<Guid> ParticipantIds);

public sealed record DrawClubAssignment(Guid ParticipantId, Guid ClubId);

/// <summary>One reveal of the presentation, in draw order. The presentation only reveals; it never chooses.</summary>
public sealed record DrawStep(int Order, string Kind, Guid ParticipantId, string? Group, Guid? ClubId);

public sealed record DrawResult(IReadOnlyList<DrawGroup> Groups, IReadOnlyList<DrawClubAssignment> Clubs, IReadOnlyList<DrawStep> Steps);

/// <summary>
/// Verifiable draw, algorithm <c>griffy-draw/1</c> (ADR-003). Pure and deterministic: the same canonical inputs
/// and seed always give the same result. Mirrored in TypeScript (packages/contracts/src/draw.ts) for the public
/// verifier; both implementations are checked against the shared vectors in packages/contracts/test-vectors/draw.
///
/// Steps:
/// 1. Groups: for each pool in order (pools without group sizes are skipped), Fisher–Yates over its entrants;
///    fill groups A, B, C… in that order.
/// 2. Clubs: draw <c>CutoffSlots</c> clubs of the cut-off band; shuffle the final pool; shuffle all entrants
///    (canonical order); the i-th shuffled entrant receives the i-th shuffled club.
/// Random numbers: HMAC-SHA256(key = seed, message = SHA-256(inputs) || counter as 64-bit big-endian),
/// read as 32-bit big-endian integers; uniform integers by rejection sampling (no modulo bias).
/// </summary>
public static class GriffyDraw
{
    public const string Algorithm = "griffy-draw/1";

    private static readonly JsonSerializerOptions Canonical = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Canonical JSON of the inputs. The published string is hashed as-is (UTF-8) by both sides.</summary>
    public static string Canonicalize(DrawInputs inputs)
    {
        var sorted = inputs with
        {
            Pools = inputs.Pools.Select(p => p with { Entrants = [.. p.Entrants.OrderBy(e => e.Id.ToString(), StringComparer.Ordinal)] }).ToList(),
            Clubs = inputs.Clubs is null ? null : inputs.Clubs with
            {
                Guaranteed = [.. inputs.Clubs.Guaranteed.OrderBy(c => c.Id.ToString(), StringComparer.Ordinal)],
                CutoffBand = [.. inputs.Clubs.CutoffBand.OrderBy(c => c.Id.ToString(), StringComparer.Ordinal)],
            },
        };
        return JsonSerializer.Serialize(sorted, Canonical);
    }

    public static DrawInputs ParseInputs(string canonical) =>
        JsonSerializer.Deserialize<DrawInputs>(canonical, Canonical) ?? throw new ArgumentException("Invalid draw inputs.", nameof(canonical));

    public static string Sha256Hex(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    public static string InputsHash(string canonical) => Sha256Hex(Encoding.UTF8.GetBytes(canonical));

    /// <summary>32 bytes from the OS CSPRNG, as lowercase hex.</summary>
    public static string NewSeed() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>Published before the draw: SHA-256 of the seed bytes.</summary>
    public static string Commitment(string seedHex) => Sha256Hex(Convert.FromHexString(seedHex));

    public static DrawResult Run(string canonicalInputs, string seedHex)
    {
        var inputs = ParseInputs(canonicalInputs);
        if (inputs.Algorithm != Algorithm)
        {
            throw new ArgumentException($"Unsupported algorithm {inputs.Algorithm}.", nameof(canonicalInputs));
        }

        var rng = new DrawRng(Convert.FromHexString(seedHex), SHA256.HashData(Encoding.UTF8.GetBytes(canonicalInputs)));
        var groups = new List<DrawGroup>();
        var steps = new List<DrawStep>();
        var letter = 0;

        foreach (var pool in inputs.Pools)
        {
            // Formats without groups only draw clubs: their pools carry no group sizes.
            if (pool.GroupSizes.Count == 0)
            {
                continue;
            }

            if (pool.GroupSizes.Sum() != pool.Entrants.Count)
            {
                throw new ArgumentException("Group sizes must add up to the pool size.", nameof(canonicalInputs));
            }

            var order = rng.Shuffle(pool.Entrants.Select(e => e.Id).ToList());
            var offset = 0;
            foreach (var size in pool.GroupSizes)
            {
                var name = GroupName(letter++);
                var members = order.Skip(offset).Take(size).ToList();
                offset += size;
                groups.Add(new DrawGroup(name, pool.Platforms, members));
                steps.AddRange(members.Select(id => new DrawStep(steps.Count + 1, "group", id, name, null)));
            }
        }

        var clubs = new List<DrawClubAssignment>();
        if (inputs.Clubs is { } pool2)
        {
            var entrants = inputs.Pools.SelectMany(p => p.Entrants).Select(e => e.Id).OrderBy(id => id.ToString(), StringComparer.Ordinal).ToList();
            var cutoff = rng.Shuffle(pool2.CutoffBand.Select(c => c.Id).ToList()).Take(pool2.CutoffSlots);
            var finalPool = pool2.Guaranteed.Select(c => c.Id).Concat(cutoff).OrderBy(id => id.ToString(), StringComparer.Ordinal).ToList();
            if (finalPool.Count != entrants.Count)
            {
                throw new ArgumentException("The club pool must have one club per entrant.", nameof(canonicalInputs));
            }

            var shuffledClubs = rng.Shuffle(finalPool);
            var shuffledEntrants = rng.Shuffle(entrants);
            for (var i = 0; i < shuffledEntrants.Count; i++)
            {
                clubs.Add(new DrawClubAssignment(shuffledEntrants[i], shuffledClubs[i]));
                steps.Add(new DrawStep(steps.Count + 1, "club", shuffledEntrants[i], null, shuffledClubs[i]));
            }
        }

        return new DrawResult(groups, clubs, steps);
    }

    /// <summary>A, B, … Z, AA, AB …</summary>
    public static string GroupName(int index)
    {
        var name = string.Empty;
        index++;
        while (index > 0)
        {
            index--;
            name = (char)('A' + (index % 26)) + name;
            index /= 26;
        }

        return name;
    }
}

/// <summary>HMAC-SHA256 counter-mode byte stream (portable: Web Crypto has the same primitive).</summary>
public sealed class DrawRng(byte[] seed, byte[] inputsHash)
{
    private readonly byte[] _message = [.. inputsHash, .. new byte[8]];
    private byte[] _block = [];
    private int _position = 32;
    private ulong _counter;

    public uint NextUInt32()
    {
        if (_position + 4 > 32)
        {
            BinaryPrimitives.WriteUInt64BigEndian(_message.AsSpan(inputsHash.Length), _counter++);
            _block = HMACSHA256.HashData(seed, _message);
            _position = 0;
        }

        var value = BinaryPrimitives.ReadUInt32BigEndian(_block.AsSpan(_position));
        _position += 4;
        return value;
    }

    /// <summary>Uniform integer in [0, n) by rejection sampling.</summary>
    public int Uniform(int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        var limit = 4294967296UL / (ulong)n * (ulong)n;
        while (true)
        {
            ulong x = NextUInt32();
            if (x < limit)
            {
                return (int)(x % (ulong)n);
            }
        }
    }

    /// <summary>Fisher–Yates (Durstenfeld), from the last position down.</summary>
    public List<T> Shuffle<T>(IReadOnlyList<T> items)
    {
        var list = items.ToList();
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = Uniform(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }
}
