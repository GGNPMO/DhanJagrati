using System.Text;
using Dapper;
using DhanJagrati.Application.Masters;
using Microsoft.Data.SqlClient;

namespace DhanJagrati.Infrastructure.Masters;

/// <summary>
/// Generic CRUD over <see cref="MasterRegistry"/>. Identifiers are taken from the definition only;
/// all values are parameterised.
/// </summary>
public sealed class MasterRepository(DbSession db) : IMasterRepository
{
    private const int MaxRows = 5000;

    public MasterSchema? Find(string key) => MasterRegistry.All.GetValueOrDefault(key);

    private static MasterDefinition Def(string key) => MasterRegistry.All[key];

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> ListAsync(string key, int branchId, int? parentId, string? search, bool activeOnly, CancellationToken ct)
    {
        var def = Def(key);
        var sql = new StringBuilder($"SELECT TOP ({MaxRows}) {def.Alias}.{def.IdColumn} AS Id, {def.SelectList} FROM {def.From} WHERE 1 = 1");
        var p = new DynamicParameters();
        if (def.BranchScoped) { sql.Append($" AND {def.Alias}.BranchId = @branchId"); p.Add("branchId", branchId); }
        if (parentId is not null && def.ParentColumn is not null) { sql.Append($" AND {def.Alias}.{def.ParentColumn} = @parentId"); p.Add("parentId", parentId); }
        if (!string.IsNullOrWhiteSpace(search)) { sql.Append($" AND {def.SearchColumn} LIKE @search"); p.Add("search", $"%{EscapeLike(search.Trim())}%"); }
        if (activeOnly && def.HasIsActive) sql.Append($" AND {def.Alias}.IsActive = 1");
        sql.Append($" ORDER BY {def.OrderBy}");

        var (c, tx) = await db.CurrentAsync(ct);
        var rows = await c.QueryAsync(new CommandDefinition(sql.ToString(), p, tx, cancellationToken: ct));
        return rows.Select(r => (IReadOnlyDictionary<string, object?>)ToDictionary(r)).ToList();
    }

    public async Task<IReadOnlyDictionary<string, object?>?> GetAsync(string key, int branchId, int id, CancellationToken ct)
    {
        var def = Def(key);
        var sql = $"SELECT {def.Alias}.{def.IdColumn} AS Id, {def.SelectList} FROM {def.From} WHERE {def.Alias}.{def.IdColumn} = @id"
                  + (def.BranchScoped ? $" AND {def.Alias}.BranchId = @branchId" : "");
        var (c, tx) = await db.CurrentAsync(ct);
        var row = await c.QuerySingleOrDefaultAsync(new CommandDefinition(sql, new { id, branchId }, tx, cancellationToken: ct));
        return row is null ? null : ToDictionary(row);
    }

    public async Task<int> InsertAsync(string key, int branchId, IReadOnlyDictionary<string, object?> values, CancellationToken ct)
    {
        var def = Def(key);
        var columns = def.Fields.Select(f => f.Column).ToList();
        var p = new DynamicParameters();
        foreach (var f in def.Fields) p.Add(f.Column, values[f.Column]);
        if (def.BranchScoped) { columns.Add("BranchId"); p.Add("BranchId", branchId); }

        var sql = $"INSERT {def.Table} ({string.Join(", ", columns)}) OUTPUT INSERTED.{def.IdColumn} VALUES ({string.Join(", ", columns.Select(col => "@" + col))})";
        var (c, tx) = await db.CurrentAsync(ct);
        return await SqlGuard.RunAsync(() => c.ExecuteScalarAsync<int>(new CommandDefinition(sql, p, tx, cancellationToken: ct)));
    }

    public async Task<bool> UpdateAsync(string key, int branchId, int id, IReadOnlyDictionary<string, object?> values, CancellationToken ct)
    {
        var def = Def(key);
        var p = new DynamicParameters();
        foreach (var f in def.Fields) p.Add(f.Column, values[f.Column]);
        p.Add("__id", id);
        p.Add("__branchId", branchId);

        var sql = $"UPDATE {def.Table} SET {string.Join(", ", def.Fields.Select(f => $"{f.Column} = @{f.Column}"))} WHERE {def.IdColumn} = @__id"
                  + (def.BranchScoped ? " AND BranchId = @__branchId" : "");
        var (c, tx) = await db.CurrentAsync(ct);
        return await SqlGuard.RunAsync(() => c.ExecuteAsync(new CommandDefinition(sql, p, tx, cancellationToken: ct))) == 1;
    }

    public async Task<DeleteOutcome> DeleteAsync(string key, int branchId, int id, CancellationToken ct)
    {
        var def = Def(key);
        var sql = $"DELETE FROM {def.Table} WHERE {def.IdColumn} = @id" + (def.BranchScoped ? " AND BranchId = @branchId" : "");
        var (c, tx) = await db.CurrentAsync(ct);
        try
        {
            return await c.ExecuteAsync(new CommandDefinition(sql, new { id, branchId }, tx, cancellationToken: ct)) == 1
                ? DeleteOutcome.Deleted : DeleteOutcome.NotFound;
        }
        catch (SqlException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            return DeleteOutcome.InUse;
        }
    }

    /// <summary>Dapper row -> dictionary; dates without a time part become DateOnly.</summary>
    private static Dictionary<string, object?> ToDictionary(dynamic row)
    {
        var source = (IDictionary<string, object?>)row;
        var result = new Dictionary<string, object?>(source.Count);
        foreach (var (key, value) in source)
            result[key] = value is DateTime dt && dt.TimeOfDay == TimeSpan.Zero ? DateOnly.FromDateTime(dt) : value;
        return result;
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
