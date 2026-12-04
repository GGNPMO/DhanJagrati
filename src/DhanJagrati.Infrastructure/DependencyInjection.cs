using DhanJagrati.Application.Members;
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
    /// <summary>SQL Server persistence, file storage and clock (adapters for the Application ports).</summary>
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

        // Ports
        services.AddScoped<IMemberRepository, MemberRepository>();

        // Modules not yet split into Application use cases (still called directly by the API)
        services.AddScoped<SecurityRepository>();
        services.AddScoped<MasterRepository>();
        services.AddScoped<AdminRepository>();
        services.AddScoped<EmployeeRepository>();
        services.AddScoped<AttendanceRepository>();
        services.AddScoped<UserRepository>();
        services.AddScoped<DashboardRepository>();
        services.AddScoped<LoanTermsService>();
        services.AddScoped<LoanRepository>();
        services.AddScoped<LoanApprovalService>();
        services.AddScoped<LoanCardRepository>();
        services.AddScoped<RecoveryService>();
        services.AddScoped<SettlementService>();
        services.AddScoped<SavingRepository>();
        services.AddScoped<LedgerRepository>();
        services.AddScoped<VoucherRepository>();
        services.AddScoped<ReportRepository>();
        services.AddScoped<LoanReportRepository>();
        return services;
    }
}
