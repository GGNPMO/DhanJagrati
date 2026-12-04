using Dapper;
using DhanJagrati.Application.Employees;

namespace DhanJagrati.Infrastructure.Employees;

/// <summary>SQL Server implementation of <see cref="IEmployeeRepository"/>.</summary>
public sealed class EmployeeRepository(DbSession db) : IEmployeeRepository
{
    private static readonly string[] Columns =
    [
        "JoiningDate", "InitialRankId", "CurrentRankId", "EmployeeName", "GuardianName", "DateOfBirth", "Gender",
        "AddressLine", "CityId", "StateId", "CountryId", "PinCode", "MobileNo", "PhoneNo", "Email", "PassportNo",
        "NomineeName", "NomineeDob", "NomineeRelationId", "JoiningFee", "JoiningFeeMode", "JoiningFeeRefNo", "IsActive"
    ];


    public async Task<IReadOnlyList<EmployeeListItem>> SearchAsync(int? branchId, string? term, bool activeOnly, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<EmployeeListItem>(new CommandDefinition("""
            SELECT TOP (300) e.EmployeeId AS Id, e.EmployeeCode, e.EmployeeName, r.RankCode, e.MobileNo, e.JoiningDate,
                   i.EmployeeCode AS IntroducerCode, b.BranchName, e.IsActive
            FROM emp.Employee e
            JOIN sec.Branch b ON b.BranchId = e.BranchId
            LEFT JOIN emp.AdvisorRank r ON r.RankId = e.CurrentRankId
            LEFT JOIN emp.Employee i ON i.EmployeeId = e.IntroducerId
            WHERE (@branchId IS NULL OR e.BranchId = @branchId)
              AND (@activeOnly = 0 OR e.IsActive = 1)
              AND (@term IS NULL OR e.EmployeeCode LIKE @like OR e.EmployeeName LIKE @like OR e.MobileNo LIKE @like)
            ORDER BY e.EmployeeCode
            """, new { branchId, activeOnly, term, like = $"%{term}%" }, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<EmployeeDetail?> GetAsync(int branchId, int id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.QuerySingleOrDefaultAsync<EmployeeDetail>(new CommandDefinition($"""
            SELECT e.EmployeeId AS Id, e.EmployeeCode, e.BranchId, b.BranchName, i.EmployeeCode AS IntroducerCode,
                   i.EmployeeName AS IntroducerName, e.IntroducerRankNo, m.MemberNo,
                   {string.Join(", ", Columns.Select(col => "e." + col))}
            FROM emp.Employee e
            JOIN sec.Branch b ON b.BranchId = e.BranchId
            LEFT JOIN emp.Employee i ON i.EmployeeId = e.IntroducerId
            LEFT JOIN loan.Member m ON m.MemberId = e.MemberId
            WHERE e.EmployeeId = @id AND e.BranchId = @branchId
            """, new { id, branchId }, transaction: tx, cancellationToken: ct));
    }

    /// <summary>Lookup by advisor code in any branch (introducers, loan relationship managers).</summary>
    public async Task<EmployeeSummary?> FindByCodeAsync(string code, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.QuerySingleOrDefaultAsync<EmployeeSummary>(new CommandDefinition("""
            SELECT e.EmployeeId AS Id, e.EmployeeCode, e.EmployeeName, e.BranchId, b.BranchName, r.RankNo, r.RankCode, e.IsActive
            FROM emp.Employee e
            JOIN sec.Branch b ON b.BranchId = e.BranchId
            LEFT JOIN emp.AdvisorRank r ON r.RankId = e.CurrentRankId
            WHERE e.EmployeeCode = @code
            """, new { code }, transaction: tx, cancellationToken: ct));
    }

    public async Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromCode, CancellationToken ct)
    {
        var sql = direction switch
        {
            Navigate.First => "SELECT TOP (1) EmployeeId FROM emp.Employee WHERE BranchId = @branchId ORDER BY EmployeeCode",
            Navigate.Last => "SELECT TOP (1) EmployeeId FROM emp.Employee WHERE BranchId = @branchId ORDER BY EmployeeCode DESC",
            Navigate.Next => "SELECT TOP (1) EmployeeId FROM emp.Employee WHERE BranchId = @branchId AND EmployeeCode > @from ORDER BY EmployeeCode",
            _ => "SELECT TOP (1) EmployeeId FROM emp.Employee WHERE BranchId = @branchId AND EmployeeCode < @from ORDER BY EmployeeCode DESC"
        };
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteScalarAsync<int?>(new CommandDefinition(sql, new { branchId, from = fromCode ?? "" }, transaction: tx, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<ChainLink>> GetParentChainAsync(int id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<ChainLink>(new CommandDefinition("emp.usp_EmployeeParentChain", new { EmployeeId = id },
            commandType: System.Data.CommandType.StoredProcedure, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<EmployeeLinks> ResolveLinksAsync(string? introducerCode, string? memberNo, int? selfId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleAsync<EmployeeLinks>(new CommandDefinition("""
            DECLARE @IntroducerId INT = (SELECT EmployeeId FROM emp.Employee WHERE EmployeeCode = @introducerCode);
            WITH Chain AS
            (
                SELECT EmployeeId, IntroducerId, 0 AS Depth FROM emp.Employee WHERE EmployeeId = @IntroducerId
                UNION ALL
                SELECT p.EmployeeId, p.IntroducerId, ch.Depth + 1 FROM Chain ch JOIN emp.Employee p ON p.EmployeeId = ch.IntroducerId
                WHERE ch.Depth < 50
            )
            SELECT @IntroducerId AS IntroducerId,
                   (SELECT r.RankNo FROM emp.Employee i JOIN emp.AdvisorRank r ON r.RankId = i.CurrentRankId WHERE i.EmployeeId = @IntroducerId) AS IntroducerRankNo,
                   (SELECT MemberId FROM loan.Member WHERE MemberNo = @memberNo) AS MemberId,
                   CASE WHEN @selfId IS NOT NULL AND EXISTS (SELECT 1 FROM Chain WHERE EmployeeId = @selfId) THEN 1 ELSE 0 END AS CreatesCycle
            OPTION (MAXRECURSION 50);
            """, new { introducerCode, memberNo, selfId }, tx, cancellationToken: ct));
    }

    public async Task<int> InsertAsync(string employeeCode, int branchId, int userId, EmployeeInput input, EmployeeLinks links, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var p = new DynamicParameters(input);
        p.AddDynamicParams(new { EmployeeCode = employeeCode, BranchId = branchId, CreatedBy = userId, links.IntroducerId, links.IntroducerRankNo, links.MemberId });
        var sql = $"""
            INSERT emp.Employee (EmployeeCode, BranchId, CreatedBy, IntroducerId, IntroducerRankNo, MemberId, {string.Join(", ", Columns)})
            OUTPUT INSERTED.EmployeeId
            VALUES (@EmployeeCode, @BranchId, @CreatedBy, @IntroducerId, @IntroducerRankNo, @MemberId, {string.Join(", ", Columns.Select(col => "@" + col))})
            """;
        return await SqlGuard.RunAsync(() => c.ExecuteScalarAsync<int>(new CommandDefinition(sql, p, tx, cancellationToken: ct)));
    }

    public async Task<bool> UpdateAsync(int branchId, int userId, int id, EmployeeInput input, EmployeeLinks links, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        var p = new DynamicParameters(input);
        p.AddDynamicParams(new { Id = id, BranchId = branchId, ModifiedBy = userId, links.IntroducerId, links.IntroducerRankNo, links.MemberId });
        var sql = $"""
            UPDATE emp.Employee
            SET {string.Join(", ", Columns.Select(col => $"{col} = @{col}"))},
                IntroducerId = @IntroducerId,
                IntroducerRankNo = CASE WHEN ISNULL(IntroducerId, 0) = ISNULL(@IntroducerId, 0) THEN IntroducerRankNo ELSE @IntroducerRankNo END,
                MemberId = @MemberId, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @ModifiedBy
            WHERE EmployeeId = @Id AND BranchId = @BranchId
            """;
        return await SqlGuard.RunAsync(() => c.ExecuteAsync(new CommandDefinition(sql, p, tx, cancellationToken: ct))) == 1;
    }

    public async Task<DeleteOutcome> DeleteAsync(int branchId, int id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        try
        {
            return await c.ExecuteAsync(new CommandDefinition(
                "DELETE FROM emp.Employee WHERE EmployeeId = @id AND BranchId = @branchId", new { id, branchId }, tx, cancellationToken: ct)) == 1
                ? DeleteOutcome.Deleted : DeleteOutcome.NotFound;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            return DeleteOutcome.InUse;
        }
    }
}
