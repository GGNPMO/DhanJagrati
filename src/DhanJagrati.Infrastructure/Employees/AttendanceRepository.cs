using Dapper;
using DhanJagrati.Application.Employees;

namespace DhanJagrati.Infrastructure.Employees;

/// <summary>SQL Server implementation of <see cref="IAttendanceRepository"/>.</summary>
public sealed class AttendanceRepository(DbSession db) : IAttendanceRepository
{
    public async Task<IReadOnlyList<AttendanceRow>> GetDayAsync(int branchId, DateOnly date, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<AttendanceRow>(new CommandDefinition("""
            SELECT e.EmployeeId, e.EmployeeCode, e.EmployeeName, a.Status,
                   CAST(a.InTime AS VARCHAR(8)) AS InTime, CAST(a.OutTime AS VARCHAR(8)) AS OutTime, a.Remarks
            FROM emp.Employee e
            LEFT JOIN emp.Attendance a ON a.EmployeeId = e.EmployeeId AND a.AttendanceDate = @date
            WHERE e.BranchId = @branchId AND (e.IsActive = 1 OR a.EmployeeId IS NOT NULL)
            ORDER BY e.EmployeeCode
            """, new { branchId, date }, tx, cancellationToken: ct))).AsList();
    }

    public async Task<IReadOnlySet<int>> EmployeesOfBranchAsync(int branchId, IReadOnlyList<int> employeeIds, CancellationToken ct)
    {
        if (employeeIds.Count == 0) return new HashSet<int>();
        var (c, tx) = await db.CurrentAsync(ct);
        return (await c.QueryAsync<int>(new CommandDefinition(
            "SELECT EmployeeId FROM emp.Employee WHERE BranchId = @branchId AND EmployeeId IN @ids",
            new { branchId, ids = employeeIds.ToArray() }, tx, cancellationToken: ct))).ToHashSet();
    }

    public async Task RemoveAsync(int employeeId, DateOnly date, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition(
            "DELETE FROM emp.Attendance WHERE EmployeeId = @employeeId AND AttendanceDate = @date",
            new { employeeId, date }, tx, cancellationToken: ct));
    }

    public async Task UpsertAsync(AttendanceMark mark, DateOnly date, int userId, CancellationToken ct)
    {
        var (c, tx) = await db.CurrentAsync(ct);
        await c.ExecuteAsync(new CommandDefinition("""
            MERGE emp.Attendance AS t
            USING (SELECT @EmployeeId AS EmployeeId, @date AS AttendanceDate) AS s
               ON t.EmployeeId = s.EmployeeId AND t.AttendanceDate = s.AttendanceDate
            WHEN MATCHED THEN UPDATE SET Status = @Status, InTime = @InTime, OutTime = @OutTime, Remarks = @Remarks, MarkedBy = @userId
            WHEN NOT MATCHED THEN INSERT (EmployeeId, AttendanceDate, Status, InTime, OutTime, Remarks, MarkedBy)
                 VALUES (@EmployeeId, @date, @Status, @InTime, @OutTime, @Remarks, @userId);
            """, new
        {
            mark.EmployeeId, date, mark.Status, userId, mark.Remarks,
            InTime = mark.InTime?.ToTimeSpan(), OutTime = mark.OutTime?.ToTimeSpan()
        }, tx, cancellationToken: ct));
    }
}
