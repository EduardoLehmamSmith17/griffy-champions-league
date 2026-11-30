namespace Griffy.Domain.Common;

/// <summary>Invariant violations with field-level messages in Portuguese (shown to the organizer).</summary>
public sealed class DomainValidationException : Exception
{
    public DomainValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Dados inválidos.") => Errors = errors;

    public DomainValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] })
    {
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

/// <summary>Collects validation errors and throws once, so the organizer sees every problem at the same time.</summary>
public sealed class Validator
{
    private readonly Dictionary<string, List<string>> _errors = [];

    public Validator Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list))
        {
            list = [];
            _errors[field] = list;
        }

        list.Add(message);
        return this;
    }

    public Validator Require(bool condition, string field, string message) => condition ? this : Add(field, message);

    public string Text(string? value, string field, string label, int min, int max)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length < min)
        {
            Add(field, min <= 1 ? $"{label} é obrigatório." : $"{label} precisa ter pelo menos {min} caracteres.");
        }
        else if (text.Length > max)
        {
            Add(field, $"{label} pode ter no máximo {max} caracteres.");
        }
        else if (text.Any(char.IsControl))
        {
            Add(field, $"{label} contém caracteres inválidos.");
        }

        return text;
    }

    /// <summary>Like <see cref="Text"/>, but line breaks and tabs are allowed (regulation, notices). Other control characters are not.</summary>
    public string MultilineText(string? value, string field, string label, int min, int max)
    {
        var text = (value ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (text.Length < min)
        {
            Add(field, min <= 1 ? $"{label} é obrigatório." : $"{label} precisa ter pelo menos {min} caracteres.");
        }
        else if (text.Length > max)
        {
            Add(field, $"{label} pode ter no máximo {max} caracteres.");
        }
        else if (text.Any(c => char.IsControl(c) && c is not ('\n' or '\t')))
        {
            Add(field, $"{label} contém caracteres inválidos.");
        }

        return text;
    }

    public string? OptionalText(string? value, string field, string label, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        return Text(text, field, label, 1, max);
    }

    public bool HasErrors => _errors.Count > 0;

    public void ThrowIfInvalid()
    {
        if (HasErrors)
        {
            throw new DomainValidationException(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
        }
    }
}
