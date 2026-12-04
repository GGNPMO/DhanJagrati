using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Loans;

namespace DhanJagrati.Api.Endpoints;

/// <summary>LOAN MASTER reports 7.1 - 7.5 and EMPLOYEE > employee-wise loan report.</summary>
public static class LoanReportEndpoints
{
    private static readonly string[] ReportRoles = ["ADMIN", "MANAGER", "ACCOUNTANT", "OPERATOR"];

    public static void MapLoanReportEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/loan-reports").WithTags("Loan reports")
            .RequireAuthorization()
            .AddEndpointFilter<PasswordChangedFilter>()
            .AddEndpointFilter(new RoleFilter(ReportRoles));

        g.MapGet("/applications", (int? branchId, DateOnly? from, DateOnly? to, string? reportType, string? loanNo, string? memberNo, int? planId,
            LoanReportService reports, CancellationToken ct) => reports.ApplicationsAsync(branchId, from, to, reportType, loanNo, memberNo, planId, ct));

        g.MapGet("/recovery-due", (int? branchId, DateOnly? from, DateOnly? to, string? employeeCode, int? groupId, string? emiMode,
            LoanReportService reports, CancellationToken ct) => reports.RecoveryDueAsync(branchId, from, to, employeeCode, groupId, emiMode, ct));

        g.MapGet("/recovery-ledger", (int? branchId, DateOnly? from, DateOnly? to, string? employeeCode, string? loanNo,
            LoanReportService reports, CancellationToken ct) => reports.RecoveryLedgerAsync(branchId, from, to, employeeCode, loanNo, ct));

        g.MapGet("/closures", (int? branchId, DateOnly? from, DateOnly? to, string? loanNo, LoanReportService reports, CancellationToken ct) =>
            reports.ClosuresAsync(branchId, from, to, loanNo, ct));

        // Company-wide (advisors span branches): managers and administrators only
        g.MapGet("/employee-wise", (string? employeeCode, string? employeeName, int? rankId, LoanReportService reports, CancellationToken ct) =>
            reports.EmployeeWiseAsync(employeeCode, employeeName, rankId, ct))
            .AddEndpointFilter(new RoleFilter("ADMIN", "MANAGER"));
    }
}
