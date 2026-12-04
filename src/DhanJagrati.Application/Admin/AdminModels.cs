namespace DhanJagrati.Application.Admin;

public sealed record AppSetting(string SettingKey, string SettingValue, string DataType, string? Description);

public sealed class DayClosingRow
{
    public DateOnly BusinessDate { get; init; }
    public string ClosedByName { get; init; } = "";
    public DateTime ClosedAt { get; init; }
    public string? Remarks { get; init; }
}

public sealed class LoanPlanEmiConfig
{
    public int PlanId { get; init; }
    public string PlanCode { get; init; } = "";
    public string EmiMode { get; init; } = "M";
    public short TenureMonths { get; init; }
    public short NoOfInstallments { get; init; }
    public decimal ProcessingFeePct { get; init; }
    public string EmiCalcMethod { get; init; } = "MANUAL";
    public decimal? EmiFactor { get; init; }
    public string RateBasis { get; init; } = "ANNUAL";
    public string EmiRounding { get; init; } = "NEAREST";
    public decimal EmiRoundTo { get; init; } = 1;
    public string InterestSplit { get; init; } = "FLAT";
    public bool AllowEmiOverride { get; init; }
    public decimal? RateMale { get; init; }
    public decimal? RateFemale { get; init; }
}

public sealed class DashboardSummary
{
    public int ActiveMembers { get; init; }
    public int NewMembersThisMonth { get; init; }
    public int ActiveAdvisors { get; init; }
    public int PendingLoans { get; init; }
    public decimal PendingAmount { get; init; }
    public int ActiveLoans { get; init; }
    public decimal OutstandingPrincipal { get; init; }
    public decimal DisbursedThisMonth { get; init; }
    public int DisbursedCountThisMonth { get; init; }
    public int DueToday { get; init; }
    public decimal DueTodayAmount { get; init; }
    public int Overdue { get; init; }
    public decimal OverdueAmount { get; init; }
    public List<RecentLoan> RecentLoans { get; set; } = [];
    public List<MonthPoint> Disbursements { get; set; } = [];
}

public sealed class RecentLoan
{
    public int Id { get; init; }
    public string LoanNo { get; init; } = "";
    public string MemberName { get; init; } = "";
    public decimal LoanAmount { get; init; }
    public string Status { get; init; } = "";
    public DateOnly ApplicationDate { get; init; }
}

public sealed class MonthPoint
{
    public string Month { get; init; } = "";
    public decimal Amount { get; init; }
    public int Count { get; init; }
}
