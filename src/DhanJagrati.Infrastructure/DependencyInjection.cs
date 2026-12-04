using DhanJagrati.Application.Accounts;
using DhanJagrati.Application.Admin;
using DhanJagrati.Application.Employees;
using DhanJagrati.Application.Loans;
using DhanJagrati.Application.Masters;
using DhanJagrati.Application.Members;
using DhanJagrati.Application.Recovery;
using DhanJagrati.Application.Savings;
using DhanJagrati.Application.Security;
using DhanJagrati.Infrastructure.Accounts;
using DhanJagrati.Infrastructure.Admin;
using DhanJagrati.Infrastructure.Employees;
using DhanJagrati.Infrastructure.Files;
using DhanJagrati.Infrastructure.Loans;
using DhanJagrati.Infrastructure.Masters;
using DhanJagrati.Infrastructure.Members;
using DhanJagrati.Infrastructure.Recovery;
using DhanJagrati.Infrastructure.Savings;
using DhanJagrati.Infrastructure.Security;
using DhanJagrati.Infrastructure.Time;
using Microsoft.Extensions.DependencyInjection;

namespace DhanJagrati.Infrastructure;

public sealed class InfrastructureOptions
{
    public required string ConnectionString { get; init; }
    /// <summary>Folder for uploaded member photos / signatures.</summary>
    public required string UploadPath { get; init; }
    public string TimeZoneId { get; init; } = "Asia/Kolkata";
}

public static class DependencyInjection
{
    /// <summary>SQL Server persistence, file storage and clock: the adapters for the Application ports.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, InfrastructureOptions options)
    {
        DapperSetup.Configure();
        services.AddSingleton<IDbConnectionFactory>(new SqlConnectionFactory(options.ConnectionString));
        services.AddScoped<DbSession>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<DbSession>());
        services.AddScoped<INumberSeries>(sp => sp.GetRequiredService<DbSession>());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock>(sp => new BusinessClock(sp.GetRequiredService<TimeProvider>(), options.TimeZoneId));
        services.AddSingleton<IFileStore>(new FileStore(options.UploadPath));

        services.AddScoped<ISecurityRepository, SecurityRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<IDashboardQueries, DashboardRepository>();
        services.AddScoped<IMasterRepository, MasterRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<ILoanRepository, LoanRepository>();
        services.AddScoped<ILoanApprovalRepository, LoanApprovalRepository>();
        services.AddScoped<ILoanCardQueries, LoanCardRepository>();
        services.AddScoped<ILoanReportQueries, LoanReportRepository>();
        services.AddScoped<ILoanPositionStore, LoanPositionStore>();
        services.AddScoped<IRecoveryRepository, RecoveryRepository>();
        services.AddScoped<ISettlementRepository, SettlementRepository>();
        services.AddScoped<ISavingRepository, SavingRepository>();
        services.AddScoped<IPostingRepository, PostingRepository>();
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        services.AddScoped<IVoucherRepository, VoucherRepository>();
        services.AddScoped<ReportRepository>();
        services.AddScoped<IAccountReports>(sp => sp.GetRequiredService<ReportRepository>());
        services.AddScoped<IBranchAccess>(sp => sp.GetRequiredService<ReportRepository>());
        return services;
    }
}
