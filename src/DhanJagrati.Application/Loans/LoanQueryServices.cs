using DhanJagrati.Application.Security;

namespace DhanJagrati.Application.Loans;

public interface ILoanCardQueries
{
    Task<IReadOnlyList<CardSearchItem>> SearchAsync(int branchId, DateOnly from, DateOnly to, string? fileNo, string? loanNo, CancellationToken ct);
    Task<LoanCard?> GetAsync(int branchId, int loanId, CancellationToken ct);
    Task LogPrintAsync(int branchId, int loanId, string cardType, DateOnly printDate, int userId, CancellationToken ct);
}

/// <summary>Rows are column/value maps for the generic report grid.</summary>
public interface ILoanReportQueries
{
    Task<IReadOnlyList<IDictionary<string, object?>>> ApplicationsAsync(int branchId, DateOnly from, DateOnly to, string reportType,
        string? loanNo, string? memberNo, int? planId, CancellationToken ct);
    Task<IReadOnlyList<IDictionary<string, object?>>> RecoveryDueAsync(int branchId, DateOnly from, DateOnly to, string? employeeCode, int? groupId, string? emiMode, CancellationToken ct);
    Task<IReadOnlyList<IDictionary<string, object?>>> EmployeeWiseAsync(string? employeeCode, string? employeeName, int? rankId, CancellationToken ct);
    Task<IReadOnlyList<IDictionary<string, object?>>> RecoveryLedgerAsync(int branchId, DateOnly from, DateOnly to, string? employeeCode, string? loanNo, CancellationToken ct);
    /// <summary>Loans closed in the period, whether by settlement or by full repayment.</summary>
    Task<IReadOnlyList<IDictionary<string, object?>>> ClosuresAsync(int branchId, DateOnly from, DateOnly to, string? loanNo, CancellationToken ct);
}

/// <summary>LOAN MASTER > Loan Card / Signature Card.</summary>
public sealed class LoanCardService(ILoanCardQueries cards, IUserContext user)
{
    public Task<IReadOnlyList<CardSearchItem>> SearchAsync(DateOnly? from, DateOnly? to, string? fileNo, string? loanNo, CancellationToken ct) =>
        cards.SearchAsync(user.BranchId, from ?? user.BusinessDate.AddDays(-30), to ?? user.BusinessDate,
            Text.Clean(fileNo, upper: true), Text.Clean(loanNo, upper: true), ct);

    public Task<LoanCard?> GetAsync(int loanId, CancellationToken ct) => cards.GetAsync(user.BranchId, loanId, ct);

    public Task LogPrintAsync(int loanId, CardPrintRequest request, CancellationToken ct)
    {
        var type = request.CardType?.ToUpperInvariant();
        if (type is not ("LOAN" or "SIGNATURE"))
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["cardType"] = ["LOAN or SIGNATURE."] });
        return cards.LogPrintAsync(user.BranchId, loanId, type, user.BusinessDate, user.UserId, ct);
    }
}

/// <summary>LOAN MASTER reports 7.1 - 7.5 and EMPLOYEE > employee-wise loan report.</summary>
public sealed class LoanReportService(ILoanReportQueries reports, BranchAccessPolicy branches, IUserContext user)
{
    private static readonly string[] ApplicationTypes = ["APPLICATION", "SANCTION", "PAYMENT", "WITH_SAVING"];

    public async Task<IReadOnlyList<IDictionary<string, object?>>> ApplicationsAsync(int? branchId, DateOnly? from, DateOnly? to, string? reportType,
        string? loanNo, string? memberNo, int? planId, CancellationToken ct)
    {
        var branch = await branches.SingleBranchAsync(branchId, ct);
        var type = Text.Clean(reportType, upper: true);
        if (type is null || !ApplicationTypes.Contains(type)) type = "APPLICATION";
        return await reports.ApplicationsAsync(branch, from ?? MonthStart(), to ?? user.BusinessDate, type,
            Text.Clean(loanNo, upper: true), Text.Clean(memberNo, upper: true), planId, ct);
    }

    public async Task<IReadOnlyList<IDictionary<string, object?>>> RecoveryDueAsync(int? branchId, DateOnly? from, DateOnly? to, string? employeeCode,
        int? groupId, string? emiMode, CancellationToken ct)
    {
        var branch = await branches.SingleBranchAsync(branchId, ct);
        var mode = Text.Clean(emiMode, upper: true) is { Length: 1 } m && "DWFM".Contains(m) ? m : null;
        return await reports.RecoveryDueAsync(branch, from ?? user.BusinessDate, to ?? user.BusinessDate, Text.Clean(employeeCode, upper: true), groupId, mode, ct);
    }

    public async Task<IReadOnlyList<IDictionary<string, object?>>> RecoveryLedgerAsync(int? branchId, DateOnly? from, DateOnly? to, string? employeeCode,
        string? loanNo, CancellationToken ct)
    {
        var branch = await branches.SingleBranchAsync(branchId, ct);
        return await reports.RecoveryLedgerAsync(branch, from ?? user.BusinessDate, to ?? user.BusinessDate,
            Text.Clean(employeeCode, upper: true), Text.Clean(loanNo, upper: true), ct);
    }

    public async Task<IReadOnlyList<IDictionary<string, object?>>> ClosuresAsync(int? branchId, DateOnly? from, DateOnly? to, string? loanNo, CancellationToken ct)
    {
        var branch = await branches.SingleBranchAsync(branchId, ct);
        return await reports.ClosuresAsync(branch, from ?? MonthStart(), to ?? user.BusinessDate, Text.Clean(loanNo, upper: true), ct);
    }

    /// <summary>Company-wide (advisors span branches).</summary>
    public Task<IReadOnlyList<IDictionary<string, object?>>> EmployeeWiseAsync(string? employeeCode, string? employeeName, int? rankId, CancellationToken ct) =>
        reports.EmployeeWiseAsync(Text.Clean(employeeCode, upper: true), Text.Clean(employeeName, upper: true), rankId, ct);

    private DateOnly MonthStart() => new(user.BusinessDate.Year, user.BusinessDate.Month, 1);
}
