using DhanJagrati.Application.Accounts;
using DhanJagrati.Application.Admin;
using DhanJagrati.Application.Employees;
using DhanJagrati.Application.Loans;
using DhanJagrati.Application.Masters;
using DhanJagrati.Application.Members;
using DhanJagrati.Application.Recovery;
using DhanJagrati.Application.Savings;
using DhanJagrati.Application.Security;
using Microsoft.Extensions.DependencyInjection;

namespace DhanJagrati.Application;

public static class DependencyInjection
{
    /// <summary>Use-case services. Ports (repositories, clock, files, user, hashing) come from Infrastructure and the host.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Shared building blocks used inside other use cases
        services.AddScoped<PostingService>();
        services.AddScoped<SavingTransactionPoster>();
        services.AddScoped<LoanTermsCalculator>();
        services.AddScoped<BranchAccessPolicy>();

        // Use cases per module
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<AdminService>();
        services.AddScoped<MasterService>();
        services.AddScoped<MemberService>();
        services.AddScoped<EmployeeService>();
        services.AddScoped<AttendanceService>();
        services.AddScoped<LoanService>();
        services.AddScoped<LoanApprovalService>();
        services.AddScoped<LoanCardService>();
        services.AddScoped<LoanReportService>();
        services.AddScoped<RecoveryService>();
        services.AddScoped<SettlementService>();
        services.AddScoped<SavingService>();
        services.AddScoped<LedgerService>();
        services.AddScoped<VoucherService>();
        services.AddScoped<AccountReportService>();
        return services;
    }
}
