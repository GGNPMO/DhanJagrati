using System.Globalization;
using DhanJagrati.Domain.Members;

namespace DhanJagrati.Application.Employees;

public interface IEmployeeRepository
{
    Task<IReadOnlyList<EmployeeListItem>> SearchAsync(int? branchId, string? term, bool activeOnly, CancellationToken ct);
    Task<EmployeeDetail?> GetAsync(int branchId, int id, CancellationToken ct);
    /// <summary>Any branch (introducers, loan relationship managers).</summary>
    Task<EmployeeSummary?> FindByCodeAsync(string code, CancellationToken ct);
    Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromCode, CancellationToken ct);
    Task<IReadOnlyList<ChainLink>> GetParentChainAsync(int id, CancellationToken ct);
    /// <summary>Resolves introducer and member; flags an introducer chain that loops back to <paramref name="selfId"/>.</summary>
    Task<EmployeeLinks> ResolveLinksAsync(string? introducerCode, string? memberNo, int? selfId, CancellationToken ct);
    Task<int> InsertAsync(string employeeCode, int branchId, int userId, EmployeeInput input, EmployeeLinks links, CancellationToken ct);
    Task<bool> UpdateAsync(int branchId, int userId, int id, EmployeeInput input, EmployeeLinks links, CancellationToken ct);
    Task<DeleteOutcome> DeleteAsync(int branchId, int id, CancellationToken ct);
}

public interface IAttendanceRepository
{
    Task<IReadOnlyList<AttendanceRow>> GetDayAsync(int branchId, DateOnly date, CancellationToken ct);
    Task<IReadOnlySet<int>> EmployeesOfBranchAsync(int branchId, IReadOnlyList<int> employeeIds, CancellationToken ct);
    Task RemoveAsync(int employeeId, DateOnly date, CancellationToken ct);
    Task UpsertAsync(AttendanceMark mark, DateOnly date, int userId, CancellationToken ct);
}

/// <summary>EMPLOYEE > Advisor / Loan Relationship Manager.</summary>
public sealed class EmployeeService(IEmployeeRepository employees, IUnitOfWork uow, INumberSeries numbers, IUserContext user, IClock clock)
{
    private static readonly string[] FeeModes = ["CASH", "CHEQUE", "NEFT", "UPI"];

    public Task<IReadOnlyList<EmployeeListItem>> SearchAsync(string? search, bool allBranches, bool activeOnly, CancellationToken ct) =>
        employees.SearchAsync(allBranches ? null : user.BranchId, Text.Clean(search), activeOnly, ct);

    public Task<EmployeeDetail?> GetAsync(int id, CancellationToken ct) => employees.GetAsync(user.BranchId, id, ct);

    public Task<EmployeeSummary?> FindByCodeAsync(string code, CancellationToken ct) => employees.FindByCodeAsync(code.Trim().ToUpperInvariant(), ct);

    public Task<int?> NavigateAsync(Navigate direction, string? from, CancellationToken ct) => employees.NavigateAsync(user.BranchId, direction, from, ct);

    public Task<IReadOnlyList<ChainLink>> ParentChainAsync(int id, CancellationToken ct) => employees.GetParentChainAsync(id, ct);

    public async Task<int> CreateAsync(EmployeeInput input, CancellationToken ct)
    {
        input.JoiningDate ??= user.BusinessDate;
        var links = await ValidateAsync(input, null, ct);
        await using var tx = await uow.BeginAsync(ct);
        var code = await numbers.NextAsync("EMPLOYEE", 0, ct);
        var id = await employees.InsertAsync(code, user.BranchId, user.UserId, input, links, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> UpdateAsync(int id, EmployeeInput input, CancellationToken ct)
    {
        var links = await ValidateAsync(input, id, ct);
        return await employees.UpdateAsync(user.BranchId, user.UserId, id, input, links, ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct) => await employees.DeleteAsync(user.BranchId, id, ct) switch
    {
        DeleteOutcome.InUse => throw new DomainException("This advisor has loans, a team, a login or attendance records and cannot be deleted. Mark it inactive instead.", 409),
        var outcome => outcome == DeleteOutcome.Deleted
    };

    private static void Normalize(EmployeeInput e)
    {
        e.IntroducerCode = Text.Clean(e.IntroducerCode, upper: true);
        e.MemberNo = Text.Clean(e.MemberNo, upper: true);
        e.EmployeeName = Text.Clean(e.EmployeeName, upper: true);
        e.GuardianName = Text.Clean(e.GuardianName, upper: true);
        e.Gender = Text.Clean(e.Gender, upper: true);
        e.AddressLine = Text.Clean(e.AddressLine, upper: true);
        e.PinCode = Text.Clean(e.PinCode);
        e.MobileNo = Text.Clean(e.MobileNo);
        e.PhoneNo = Text.Clean(e.PhoneNo);
        e.Email = Text.Clean(e.Email)?.ToLowerInvariant();
        e.PassportNo = Text.Clean(e.PassportNo, upper: true);
        e.NomineeName = Text.Clean(e.NomineeName, upper: true);
        e.JoiningFeeMode = Text.Clean(e.JoiningFeeMode, upper: true);
        e.JoiningFeeRefNo = Text.Clean(e.JoiningFeeRefNo, upper: true);
    }

    private async Task<EmployeeLinks> ValidateAsync(EmployeeInput e, int? selfId, CancellationToken ct)
    {
        Normalize(e);
        var today = clock.Today;
        var v = new FieldValidator();
        v.Required(e.EmployeeName, "employeeName");
        v.MaxLength(e.EmployeeName, 100, "employeeName");
        v.MaxLength(e.GuardianName, 100, "guardianName");
        v.Required(e.JoiningDate, "joiningDate");
        v.OneOf(e.Gender, MemberRules.Genders, "gender");
        v.OneOf(e.JoiningFeeMode, FeeModes, "joiningFeeMode");
        v.MaxLength(e.AddressLine, 300, "addressLine");
        v.MaxLength(e.PhoneNo, 20, "phoneNo");
        v.MaxLength(e.PassportNo, 20, "passportNo");
        v.MaxLength(e.NomineeName, 100, "nomineeName");
        v.MaxLength(e.JoiningFeeRefNo, 40, "joiningFeeRefNo");
        v.MaxLength(e.Email, 120, "email");
        v.Pattern(e.MobileNo, MemberRules.MobilePattern, "mobileNo", "Enter a 10-digit mobile number.");
        v.Pattern(e.PinCode, MemberRules.PinCodePattern, "pinCode", "PIN code must be 6 digits.");
        v.Pattern(e.Email, MemberRules.EmailPattern, "email", "Invalid email address.");
        if (e.JoiningDate > today) v.Add("joiningDate", "Cannot be in the future.");
        if (e.DateOfBirth > today) v.Add("dateOfBirth", "Cannot be in the future.");
        if (e.NomineeDob > today) v.Add("nomineeDob", "Cannot be in the future.");
        if (e.JoiningFee < 0) v.Add("joiningFee", "Cannot be negative.");
        if (e.JoiningFee > 0 && e.JoiningFeeMode is null) v.Add("joiningFeeMode", "Select how the joining fee was paid.");
        v.ThrowIfAny();

        var links = await employees.ResolveLinksAsync(e.IntroducerCode, e.MemberNo, selfId, ct);
        if (e.IntroducerCode is not null && links.IntroducerId is null) v.Add("introducerCode", "Introducer code not found.");
        if (links.CreatesCycle == 1) v.Add("introducerCode", "This introducer is in the advisor's own team (circular chain).");
        if (e.MemberNo is not null && links.MemberId is null) v.Add("memberNo", "Member not found.");
        v.ThrowIfAny();
        return links;
    }
}

/// <summary>MASTER > Daily Attendance for the advisors of the session branch.</summary>
public sealed class AttendanceService(IAttendanceRepository attendance, IUnitOfWork uow, IUserContext user, IClock clock)
{
    public static readonly string[] Statuses = ["P", "A", "L", "H", "W"];

    public Task<IReadOnlyList<AttendanceRow>> GetDayAsync(DateOnly? date, CancellationToken ct) =>
        attendance.GetDayAsync(user.BranchId, date ?? user.BusinessDate, ct);

    /// <summary>Upserts the given entries; an entry without status removes that day's record.</summary>
    public async Task SaveDayAsync(AttendanceSaveRequest request, CancellationToken ct)
    {
        var v = new FieldValidator();
        if (request.Date > clock.Today) v.Add("date", "Cannot mark attendance for a future date.");
        v.ThrowIfAny();

        var entries = request.Entries ?? [];
        var marks = new List<(int EmployeeId, AttendanceMark? Mark)>();
        foreach (var e in entries)
        {
            e.Status = Text.Clean(e.Status, upper: true);
            e.Remarks = Text.Clean(e.Remarks);
            v.OneOf(e.Status, Statuses, $"entries[{e.EmployeeId}].status");
            v.MaxLength(e.Remarks, 200, $"entries[{e.EmployeeId}].remarks");
            var inTime = ParseTime(e.InTime, $"entries[{e.EmployeeId}].inTime", v);
            var outTime = ParseTime(e.OutTime, $"entries[{e.EmployeeId}].outTime", v);
            if (inTime is { } i && outTime is { } o && o < i) v.Add($"entries[{e.EmployeeId}].outTime", "Out time is before in time.");
            marks.Add((e.EmployeeId, e.Status is null ? null : new AttendanceMark(e.EmployeeId, e.Status, inTime, outTime, e.Remarks)));
        }
        v.ThrowIfAny();

        var ids = entries.Select(e => e.EmployeeId).Distinct().ToList();
        var allowed = await attendance.EmployeesOfBranchAsync(user.BranchId, ids, ct);
        if (ids.Any(id => !allowed.Contains(id)))
            throw new DomainException("Attendance can only be marked for advisors of the current branch.", 403);

        await using var tx = await uow.BeginAsync(ct);
        foreach (var (employeeId, mark) in marks)
        {
            if (mark is null) await attendance.RemoveAsync(employeeId, request.Date, ct);
            else await attendance.UpsertAsync(mark, request.Date, user.UserId, ct);
        }
        await tx.CommitAsync(ct);
    }

    private static TimeOnly? ParseTime(string? value, string field, FieldValidator v)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (TimeOnly.TryParseExact(value.Trim(), ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return time;
        v.Add(field, "Use HH:mm (24-hour).");
        return null;
    }
}
