using System.Globalization;
using System.Text.Json;

namespace DhanJagrati.Application.Masters;

public enum FieldKind { Text, Int, Decimal, Bool, Date, Choice }

/// <summary>An editable column of a master table. Column names come only from code, never from requests.</summary>
public sealed record MasterField(
    string Column,
    FieldKind Kind,
    bool Required = false,
    int MaxLength = 0,
    decimal? Min = null,
    decimal? Max = null,
    IReadOnlyList<string>? Choices = null,
    bool Upper = false,
    object? Default = null);

/// <summary>What a master screen edits and the rules for it; Infrastructure adds the table mapping.</summary>
public class MasterSchema
{
    public required string Key { get; init; }
    public required IReadOnlyList<MasterField> Fields { get; init; }
    /// <summary>Rows belong to the session branch (BranchId is set by the server, never by the client).</summary>
    public bool BranchScoped { get; init; }
    public bool HasIsActive { get; init; } = true;
    public IReadOnlyList<string> WriteRoles { get; init; } = ["ADMIN", "MANAGER"];
    /// <summary>Cross-field validation; returns (field, message) pairs.</summary>
    public Func<IReadOnlyDictionary<string, object?>, IEnumerable<(string Field, string Message)>>? Validate { get; init; }
}

public interface IMasterRepository
{
    MasterSchema? Find(string key);
    Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> ListAsync(string key, int branchId, int? parentId, string? search, bool activeOnly, CancellationToken ct);
    Task<IReadOnlyDictionary<string, object?>?> GetAsync(string key, int branchId, int id, CancellationToken ct);
    Task<int> InsertAsync(string key, int branchId, IReadOnlyDictionary<string, object?> values, CancellationToken ct);
    Task<bool> UpdateAsync(string key, int branchId, int id, IReadOnlyDictionary<string, object?> values, CancellationToken ct);
    Task<DeleteOutcome> DeleteAsync(string key, int branchId, int id, CancellationToken ct);
}

/// <summary>MASTER menu: generic CRUD for every <see cref="MasterSchema"/>. Methods return null when the entity is unknown.</summary>
public sealed class MasterService(IMasterRepository masters, IUserContext user)
{
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>?> ListAsync(string entity, int? parentId, string? search, bool activeOnly, CancellationToken ct) =>
        masters.Find(entity) is { } schema ? await masters.ListAsync(schema.Key, user.BranchId, parentId, search, activeOnly, ct) : null;

    public async Task<(bool Known, IReadOnlyDictionary<string, object?>? Row)> GetAsync(string entity, int id, CancellationToken ct) =>
        masters.Find(entity) is { } schema ? (true, await masters.GetAsync(schema.Key, user.BranchId, id, ct)) : (false, null);

    /// <summary>New id, or null when the entity is unknown.</summary>
    public async Task<(string Key, int Id)?> CreateAsync(string entity, IReadOnlyDictionary<string, JsonElement> body, CancellationToken ct)
    {
        if (masters.Find(entity) is not { } schema) return null;
        EnsureCanWrite(schema);
        return (schema.Key, await masters.InsertAsync(schema.Key, user.BranchId, Parse(schema, body), ct));
    }

    /// <summary>null = unknown entity, false = row not found.</summary>
    public async Task<bool?> UpdateAsync(string entity, int id, IReadOnlyDictionary<string, JsonElement> body, CancellationToken ct)
    {
        if (masters.Find(entity) is not { } schema) return null;
        EnsureCanWrite(schema);
        return await masters.UpdateAsync(schema.Key, user.BranchId, id, Parse(schema, body), ct);
    }

    /// <summary>null = unknown entity, false = row not found.</summary>
    public async Task<bool?> DeleteAsync(string entity, int id, CancellationToken ct)
    {
        if (masters.Find(entity) is not { } schema) return null;
        EnsureCanWrite(schema);
        return await masters.DeleteAsync(schema.Key, user.BranchId, id, ct) switch
        {
            DeleteOutcome.InUse => throw new DomainException(schema.HasIsActive
                ? "This record is in use and cannot be deleted. Mark it inactive instead."
                : "This record is in use and cannot be deleted.", 409),
            var outcome => outcome == DeleteOutcome.Deleted
        };
    }

    private void EnsureCanWrite(MasterSchema schema)
    {
        if (!user.IsInRole(schema.WriteRoles)) throw new DomainException("Your role cannot change master data.", 403);
    }

    /// <summary>Converts and validates the JSON body against the field definitions.</summary>
    public static Dictionary<string, object?> Parse(MasterSchema schema, IReadOnlyDictionary<string, JsonElement> body)
    {
        var lookup = new Dictionary<string, JsonElement>(body, StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var errors = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        void Error(string field, string message) =>
            (errors.TryGetValue(field, out var list) ? list : errors[field] = []).Add(message);

        foreach (var f in schema.Fields)
        {
            lookup.TryGetValue(f.Column, out var element);
            object? value;
            try
            {
                value = Convert(f, element);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentOutOfRangeException or InvalidOperationException)
            {
                Error(f.Column, "Invalid value.");
                continue;
            }

            value ??= f.Default;
            if (value is null && f.Required) { Error(f.Column, "Required."); continue; }

            switch (value)
            {
                case string s when f.MaxLength > 0 && s.Length > f.MaxLength:
                    Error(f.Column, $"Maximum {f.MaxLength} characters."); break;
                case string s when f.Choices is not null && !f.Choices.Contains(s):
                    Error(f.Column, $"Must be one of: {string.Join(", ", f.Choices)}."); break;
                case int i when (f.Min is { } min && i < min) || (f.Max is { } max && i > max):
                case decimal d when (f.Min is { } dmin && d < dmin) || (f.Max is { } dmax && d > dmax):
                    Error(f.Column, $"Must be between {f.Min?.ToString(CultureInfo.InvariantCulture) ?? "-"} and {f.Max?.ToString(CultureInfo.InvariantCulture) ?? "-"}."); break;
            }
            values[f.Column] = value;
        }

        if (errors.Count == 0 && schema.Validate is not null)
            foreach (var (field, message) in schema.Validate(values))
                Error(field, message);

        if (errors.Count > 0)
            throw new ValidationFailedException(errors.ToDictionary(e => JsonNamingPolicy.CamelCase.ConvertName(e.Key), e => e.Value.ToArray()));
        return values;
    }

    private static object? Convert(MasterField f, JsonElement e)
    {
        if (e.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
        if (e.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(e.GetString()) && f.Kind != FieldKind.Bool) return null;

        return f.Kind switch
        {
            FieldKind.Text or FieldKind.Choice => e.ValueKind == JsonValueKind.String
                ? (f.Upper ? e.GetString()!.Trim().ToUpperInvariant() : e.GetString()!.Trim())
                : throw new FormatException(),
            FieldKind.Int => e.ValueKind == JsonValueKind.Number ? e.GetInt32() : int.Parse(e.GetString()!, CultureInfo.InvariantCulture),
            FieldKind.Decimal => e.ValueKind == JsonValueKind.Number ? e.GetDecimal() : decimal.Parse(e.GetString()!, CultureInfo.InvariantCulture),
            FieldKind.Bool => e.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => throw new FormatException()
            },
            FieldKind.Date => DateOnly.ParseExact(e.GetString()![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => throw new FormatException()
        };
    }
}
