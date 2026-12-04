using Dapper;
using DhanJagrati.Application.Admin;
using Microsoft.Data.SqlClient;

namespace DhanJagrati.Infrastructure.Admin;

public sealed class AdminRepository(DbSession db) : IAdminRepository
{
    public async Task<IReadOnlyList<AppSetting>> GetSettingsAsync(CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<AppSetting>(new CommandDefinition(
            "SELECT SettingKey, SettingValue, DataType, Description FROM sec.AppSetting ORDER BY SettingKey",
            transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<bool> UpdateSettingAsync(string key, string value, int userId, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteAsync(new CommandDefinition("""
            UPDATE sec.AppSetting SET SettingValue = @value, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            WHERE SettingKey = @key
            """, new { key, value, userId }, transaction: tx, cancellationToken: ct)) == 1;
    }

    public async Task<IReadOnlyList<DayClosingRow>> GetDayClosingsAsync(int branchId, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<DayClosingRow>(new CommandDefinition("""
            SELECT TOP (60) dc.BusinessDate, u.DisplayName AS ClosedByName, dc.ClosedAt, dc.Remarks
            FROM sec.DayClosing dc JOIN sec.AppUser u ON u.UserId = dc.ClosedBy
            WHERE dc.BranchId = @branchId
            ORDER BY dc.BusinessDate DESC
            """, new { branchId }, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<bool> CloseDayAsync(int branchId, DateOnly date, int userId, string? remarks, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        try
        {
            await c.ExecuteAsync(new CommandDefinition("""
                INSERT sec.DayClosing (BranchId, BusinessDate, ClosedBy, Remarks) VALUES (@branchId, @date, @userId, @remarks)
                """, new { branchId, date, userId, remarks }, transaction: tx, cancellationToken: ct));
            return true;
        }
        catch (SqlException ex) when (SqlErrors.IsDuplicate(ex))
        {
            return false;
        }
    }

    public async Task<bool> ReopenDayAsync(int branchId, DateOnly date, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sec.DayClosing WHERE BranchId = @branchId AND BusinessDate = @date",
            new { branchId, date }, transaction: tx, cancellationToken: ct)) == 1;
    }

    /// <summary>Plan EMI configuration plus the interest rate effective on <paramref name="onDate"/>.</summary>
    public async Task<LoanPlanEmiConfig?> GetPlanEmiConfigAsync(int planId, DateOnly onDate, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.QuerySingleOrDefaultAsync<LoanPlanEmiConfig>(new CommandDefinition("""
            SELECT p.PlanId, p.PlanCode, p.EmiMode, p.TenureMonths, p.NoOfInstallments, p.ProcessingFeePct,
                   p.EmiCalcMethod, p.EmiFactor, p.RateBasis, p.EmiRounding, p.EmiRoundTo, p.InterestSplit,
                   p.AllowEmiOverride, r.RateMale, r.RateFemale
            FROM mst.LoanPlan p
            OUTER APPLY (SELECT TOP (1) ir.RateMale, ir.RateFemale FROM mst.InterestRate ir
                         WHERE ir.PlanId = p.PlanId AND ir.EffectiveFrom <= @onDate
                           AND (ir.EffectiveTo IS NULL OR ir.EffectiveTo >= @onDate)
                         ORDER BY ir.EffectiveFrom DESC) r
            WHERE p.PlanId = @planId
            """, new { planId, onDate }, transaction: tx, cancellationToken: ct));
    }

    public async Task<bool> CanConnectAsync(CancellationToken ct)
    {
        try
        {
            var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
            return await c.ExecuteScalarAsync<int>(new CommandDefinition("SELECT 1", transaction: tx, cancellationToken: ct)) == 1;
        }
        catch (Exception ex) when (ex is SqlException or DatabaseUnavailableException)
        {
            return false;
        }
    }
}
