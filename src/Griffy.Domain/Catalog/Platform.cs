using System.Text.RegularExpressions;
using Griffy.Domain.Common;

namespace Griffy.Domain.Catalog;

/// <summary>
/// A console or system. DP-04: each console is its own platform (PS5 and PS4 are different platforms).
/// Which platforms may face each other is data of each game version (compatibility groups), never code.
/// </summary>
public sealed partial class Platform
{
    private Platform()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public static Platform Create(string code, string name) =>
        Create(Guid.CreateVersion7(), code, name);

    public static Platform Create(Guid id, string code, string name)
    {
        var platform = new Platform { Id = id, IsActive = true };
        platform.Update(code, name, isActive: true);
        return platform;
    }

    public void Update(string code, string name, bool isActive)
    {
        var v = new Validator();
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        v.Require(CodePattern().IsMatch(normalizedCode), "code", "Código deve ter de 2 a 20 letras maiúsculas, números ou _.");
        var normalizedName = v.Text(name, "name", "Nome", 1, 40);
        v.ThrowIfInvalid();

        Code = normalizedCode;
        Name = normalizedName;
        IsActive = isActive;
    }

    [GeneratedRegex("^[A-Z0-9_]{2,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
