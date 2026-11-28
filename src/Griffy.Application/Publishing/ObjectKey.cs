using System.Text.RegularExpressions;

namespace Griffy.Application.Publishing;

/// <summary>Validates object keys so that nothing can escape the publication root (path traversal) or use unexpected characters.</summary>
public static partial class ObjectKey
{
    public const int MaxLength = 512;

    public static bool IsValid(string? key) =>
        !string.IsNullOrEmpty(key)
        && key.Length <= MaxLength
        && AllowedPattern().IsMatch(key)
        && !key.Contains("..", StringComparison.Ordinal)
        && !key.Contains("//", StringComparison.Ordinal)
        && !key.EndsWith('/');

    public static string EnsureValid(string? key) =>
        IsValid(key) ? key! : throw new ArgumentException("Invalid object key.", nameof(key));

    [GeneratedRegex("^[a-z0-9][a-z0-9._/-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedPattern();
}
