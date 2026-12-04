using System.Globalization;

namespace DhanJagrati.Application.Admin;

public interface IAdminRepository
{
    Task<IReadOnlyList<AppSetting>> GetSettingsAsync(CancellationToken ct);
    Task<bool> UpdateSettingAsync(string key, string value, int userId, CancellationToken ct);
    Task<IReadOnlyList<DayClosingRow>> GetDayClosingsAsync(int branchId, CancellationToken ct);
    /// <summary>False when the date is already closed.</summary>
    Task<bool> CloseDayAsync(int branchId, DateOnly date, int userId, string? remarks, CancellationToken ct);
    Task<bool> ReopenDayAsync(int branchId, DateOnly date, CancellationToken ct);
    /// <summary>Plan EMI configuration plus the interest rate effective on <paramref name="onDate"/>.</summary>
    Task<LoanPlanEmiConfig?> GetPlanEmiConfigAsync(int planId, DateOnly onDate, CancellationToken ct);
    Task<bool> CanConnectAsync(CancellationToken ct);
}

public interface IDashboardQueries
{
    Task<DashboardSummary> GetAsync(int branchId, DateOnly businessDate, CancellationToken ct);
}

/// <summary>HELP > Settings, MASTER > Date Closing by User, health check and dashboard.</summary>
public sealed class AdminService(IAdminRepository admin, IDashboardQueries dashboard, IUserContext user, IClock clock)
{
    public Task<IReadOnlyList<AppSetting>> SettingsAsync(CancellationToken ct) => admin.GetSettingsAsync(ct);

    /// <summary>False when the key does not exist.</summary>
    public async Task<bool> UpdateSettingAsync(string key, string? value, CancellationToken ct)
    {
        var setting = (await admin.GetSettingsAsync(ct)).FirstOrDefault(s => s.SettingKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (setting is null) return false;
        var text = value?.Trim() ?? "";
        if (!IsValid(setting.DataType, text))
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["value"] = [$"Expected a {setting.DataType} value."] });
        await admin.UpdateSettingAsync(setting.SettingKey, text, user.UserId, ct);
        return true;
    }

    public Task<IReadOnlyList<DayClosingRow>> DayClosingsAsync(CancellationToken ct) => admin.GetDayClosingsAsync(user.BranchId, ct);

    public async Task CloseDayAsync(DateOnly? businessDate, string? remarks, CancellationToken ct)
    {
        var date = businessDate ?? user.BusinessDate;
        if (date > clock.Today)
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["businessDate"] = ["Cannot close a future date."] });
        var text = Text.Clean(remarks);
        if (!await admin.CloseDayAsync(user.BranchId, date, user.UserId, text is null ? null : text[..Math.Min(text.Length, 250)], ct))
            throw new DomainException("This date is already closed for the branch.", 409);
    }

    public Task<bool> ReopenDayAsync(DateOnly date, CancellationToken ct) => admin.ReopenDayAsync(user.BranchId, date, ct);

    public Task<bool> CanConnectAsync(CancellationToken ct) => admin.CanConnectAsync(ct);

    public Task<DashboardSummary> DashboardAsync(CancellationToken ct) => dashboard.GetAsync(user.BranchId, user.BusinessDate, ct);

    private static bool IsValid(string dataType, string value) => dataType switch
    {
        "BOOL" => value is "true" or "false",
        "INT" => int.TryParse(value, out _),
        "DECIMAL" => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
        "DATE" => DateOnly.TryParseExact(value, "yyyy-MM-dd", out _),
        _ => value.Length is > 0 and <= 400
    };
}
