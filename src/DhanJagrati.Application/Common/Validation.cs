using System.Text.RegularExpressions;

namespace DhanJagrati.Application.Common;

/// <summary>Field-level validation failure (keys are camelCase field names).</summary>
public sealed class ValidationFailedException(IReadOnlyDictionary<string, string[]> errors) : Exception("Validation failed.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>Collects field errors and throws them together.</summary>
public sealed class FieldValidator
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.OrdinalIgnoreCase);

    public bool HasErrors => _errors.Count > 0;

    public void Add(string field, string message) =>
        (_errors.TryGetValue(field, out var list) ? list : _errors[field] = []).Add(message);

    public void Required(object? value, string field)
    {
        if (value is null || value is string s && string.IsNullOrWhiteSpace(s)) Add(field, "Required.");
    }

    public void MaxLength(string? value, int max, string field)
    {
        if (value is not null && value.Length > max) Add(field, $"Maximum {max} characters.");
    }

    public void Pattern(string? value, string regex, string field, string message)
    {
        if (!string.IsNullOrEmpty(value) && !Regex.IsMatch(value, regex)) Add(field, message);
    }

    public void OneOf(string? value, IReadOnlyCollection<string> allowed, string field)
    {
        if (value is not null && !allowed.Contains(value)) Add(field, $"Must be one of: {string.Join(", ", allowed)}.");
    }

    public void ThrowIfAny()
    {
        if (HasErrors) throw new ValidationFailedException(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }
}

public static class Text
{
    /// <summary>Trim; empty becomes null; optional upper-casing (legacy data is upper case).</summary>
    public static string? Clean(string? value, bool upper = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return upper ? trimmed.ToUpperInvariant() : trimmed;
    }
}

/// <summary>First / Previous / Next / Last record navigation on the legacy-style screens.</summary>
public enum Navigate { First, Previous, Next, Last }

/// <summary>Result of deleting a row that other records may reference.</summary>
public enum DeleteOutcome { Deleted, NotFound, InUse }
