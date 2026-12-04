using Dapper;
using DhanJagrati.Application.Accounts;
using Microsoft.Data.SqlClient;

namespace DhanJagrati.Infrastructure.Accounts;

/// <summary>SQL Server implementation of <see cref="ILedgerRepository"/>.</summary>
public sealed class LedgerRepository(DbSession db) : ILedgerRepository
{
    private const string DuplicateName = "A ledger or group with this name already exists.";

    public async Task<IReadOnlyList<AccountNatureRow>> NaturesAsync(CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<AccountNatureRow>(new CommandDefinition(
            "SELECT NatureId, NatureCode, NatureName, ReportHead, NormalBalance FROM acc.AccountNature ORDER BY NatureId",
            transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlyList<LedgerRow>> ListAsync(int branchId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<LedgerRow>(new CommandDefinition("""
            SELECT l.LedgerId AS Id, l.LedgerName, l.NatureId, n.NatureName, l.IsGroup, l.ParentLedgerId, l.ReportHead, l.CashBankType,
                   l.BankAccountNo, l.IfscCode, l.IsEditable, l.IsVisibleInBranch, l.IsDefaultGroup, l.ApplySanction, l.IsSystem, l.IsActive,
                   o.OpeningBalance, o.BalType AS OpeningBalType, o.OpeningDate,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM acc.VoucherLine vl WHERE vl.LedgerId = l.LedgerId) THEN 1 ELSE 0 END AS BIT) AS HasPostings,
                   (SELECT STRING_AGG(m.MappingKey, ', ') FROM acc.LedgerMapping m WHERE m.LedgerId = l.LedgerId) AS MappingKeys
            FROM acc.Ledger l
            JOIN acc.AccountNature n ON n.NatureId = l.NatureId
            LEFT JOIN acc.LedgerOpening o ON o.LedgerId = l.LedgerId AND o.BranchId = @branchId
            ORDER BY l.IsGroup DESC, l.LedgerName
            """, new { branchId }, tx, cancellationToken: ct))).AsList();
    }

    public async Task<LedgerRow?> GetAsync(int id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<LedgerRow>(new CommandDefinition("""
            SELECT LedgerId AS Id, LedgerName, NatureId, IsGroup, ParentLedgerId, CashBankType, IsEditable, IsSystem
            FROM acc.Ledger WHERE LedgerId = @id
            """, new { id }, tx, cancellationToken: ct));
    }

    public async Task<LedgerParent?> GetParentAsync(int parentId, int? selfId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<LedgerParent>(new CommandDefinition("""
            WITH Chain AS (
                SELECT LedgerId, ParentLedgerId, 0 AS Depth FROM acc.Ledger WHERE LedgerId = @parentId
                UNION ALL
                SELECT l.LedgerId, l.ParentLedgerId, ch.Depth + 1 FROM Chain ch JOIN acc.Ledger l ON l.LedgerId = ch.ParentLedgerId WHERE ch.Depth < 30)
            SELECT p.NatureId, p.ReportHead, p.IsGroup,
                   CAST(CASE WHEN @selfId IS NOT NULL AND EXISTS (SELECT 1 FROM Chain WHERE LedgerId = @selfId) THEN 1 ELSE 0 END AS BIT) AS CreatesCycle
            FROM acc.Ledger p WHERE p.LedgerId = @parentId
            OPTION (MAXRECURSION 30);
            """, new { parentId, selfId }, tx, cancellationToken: ct));
    }

    public async Task<string?> NatureReportHeadAsync(byte natureId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT ReportHead FROM acc.AccountNature WHERE NatureId = @natureId", new { natureId }, tx, cancellationToken: ct));
    }

    public async Task<int> InsertAsync(LedgerRecord l, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await SqlGuard.RunAsync(() => c.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT acc.Ledger (LedgerName, NatureId, IsGroup, ParentLedgerId, ReportHead, CashBankType, BankAccountNo, IfscCode,
                               IsVisibleInBranch, IsDefaultGroup, ApplySanction, IsActive, CreatedBy)
            OUTPUT INSERTED.LedgerId
            VALUES (@LedgerName, @NatureId, @IsGroup, @ParentLedgerId, @ReportHead, @CashBankType, @BankAccountNo, @IfscCode,
                    @IsVisibleInBranch, @IsDefaultGroup, @ApplySanction, @IsActive, @userId)
            """, new
        {
            l.LedgerName, l.NatureId, l.IsGroup, l.ParentLedgerId, l.ReportHead, l.CashBankType, l.BankAccountNo, l.IfscCode,
            l.IsVisibleInBranch, l.IsDefaultGroup, l.ApplySanction, l.IsActive, userId
        }, tx, cancellationToken: ct)), DuplicateName);
    }

    public async Task UpdateAsync(int id, LedgerRecord l, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await SqlGuard.RunAsync(() => c.ExecuteAsync(new CommandDefinition("""
            UPDATE acc.Ledger
            SET LedgerName = @LedgerName, NatureId = @NatureId, ParentLedgerId = @ParentLedgerId, ReportHead = @ReportHead,
                CashBankType = @CashBankType, BankAccountNo = @BankAccountNo, IfscCode = @IfscCode, IsVisibleInBranch = @IsVisibleInBranch,
                IsDefaultGroup = @IsDefaultGroup, ApplySanction = @ApplySanction, IsActive = @IsActive
            WHERE LedgerId = @id
            """, new
        {
            id, l.LedgerName, l.NatureId, l.ParentLedgerId, l.ReportHead, l.CashBankType, l.BankAccountNo, l.IfscCode,
            l.IsVisibleInBranch, l.IsDefaultGroup, l.ApplySanction, l.IsActive
        }, tx, cancellationToken: ct)), DuplicateName);
    }

    public async Task SaveOpeningAsync(int ledgerId, int branchId, decimal? amount, string? balType, DateOnly date, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        if (amount is null or 0)
        {
            await c.ExecuteAsync(new CommandDefinition("DELETE FROM acc.LedgerOpening WHERE LedgerId = @ledgerId AND BranchId = @branchId",
                new { ledgerId, branchId }, tx, cancellationToken: ct));
            return;
        }
        await c.ExecuteAsync(new CommandDefinition("""
            MERGE acc.LedgerOpening AS t
            USING (SELECT @ledgerId AS LedgerId, @branchId AS BranchId) AS s ON t.LedgerId = s.LedgerId AND t.BranchId = s.BranchId
            WHEN MATCHED THEN UPDATE SET OpeningBalance = @amount, BalType = @balType, OpeningDate = @date
            WHEN NOT MATCHED THEN INSERT (LedgerId, BranchId, OpeningDate, OpeningBalance, BalType) VALUES (@ledgerId, @branchId, @date, @amount, @balType);
            """, new { ledgerId, branchId, amount, balType, date }, tx, cancellationToken: ct));
    }

    public async Task<LedgerUsage?> GetUsageAsync(int id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return await c.QuerySingleOrDefaultAsync<LedgerUsage>(new CommandDefinition("""
            SELECT IsSystem, IsEditable,
                   (SELECT COUNT(*) FROM acc.Ledger WHERE ParentLedgerId = @id) AS Children,
                   (SELECT COUNT(*) FROM acc.VoucherLine WHERE LedgerId = @id) AS Postings,
                   (SELECT COUNT(*) FROM acc.LedgerMapping WHERE LedgerId = @id) AS Mappings
            FROM acc.Ledger WHERE LedgerId = @id
            """, new { id }, tx, cancellationToken: ct));
    }

    public async Task<DeleteOutcome> DeleteAsync(int id, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        try
        {
            return await c.ExecuteAsync(new CommandDefinition(
                "DELETE FROM acc.LedgerOpening WHERE LedgerId = @id; DELETE FROM acc.Ledger WHERE LedgerId = @id;",
                new { id }, tx, cancellationToken: ct)) > 0 ? DeleteOutcome.Deleted : DeleteOutcome.NotFound;
        }
        catch (SqlException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            return DeleteOutcome.InUse;
        }
    }
}
