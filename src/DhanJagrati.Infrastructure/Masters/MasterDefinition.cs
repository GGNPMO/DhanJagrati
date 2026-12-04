using DhanJagrati.Application.Masters;

namespace DhanJagrati.Infrastructure.Masters;

/// <summary>A master screen's schema plus its SQL mapping (identifiers come only from code).</summary>
public sealed class MasterDefinition : MasterSchema
{
    public required string Table { get; init; }
    public required string Alias { get; init; }
    public required string IdColumn { get; init; }
    /// <summary>SELECT list (without the Id column), may reference joined tables.</summary>
    public required string SelectList { get; init; }
    /// <summary>FROM clause including joins, e.g. "mst.District d JOIN mst.State st ON ...".</summary>
    public required string From { get; init; }
    public required string OrderBy { get; init; }
    public required string SearchColumn { get; init; }
    /// <summary>Field used by ?parentId= filtering (e.g. StateId for districts).</summary>
    public string? ParentColumn { get; init; }
}
