using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Employees;

namespace DhanJagrati.Api.Endpoints;

/// <summary>EMPLOYEE > Advisor / Loan Relationship Manager, and MASTER > Daily Attendance.</summary>
public static class EmployeeEndpoints
{
    private static readonly string[] EditRoles = ["ADMIN", "MANAGER"];
    private static readonly string[] AttendanceRoles = ["ADMIN", "MANAGER", "OPERATOR"];

    public static void MapEmployeeEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/employees").WithTags("Employees").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        g.MapGet("", (string? search, bool? allBranches, bool? activeOnly, EmployeeService employees, CancellationToken ct) =>
            employees.SearchAsync(search, allBranches == true, activeOnly ?? false, ct));

        g.MapGet("/{id:int}", async (int id, EmployeeService employees, CancellationToken ct) =>
            await employees.GetAsync(id, ct) is { } e ? Results.Ok(e) : Results.NotFound());

        g.MapGet("/lookup", async (string code, EmployeeService employees, CancellationToken ct) =>
            await employees.FindByCodeAsync(code, ct) is { } e ? Results.Ok(e) : Results.NotFound());

        g.MapGet("/navigate", async (Navigate direction, string? from, EmployeeService employees, CancellationToken ct) =>
            await employees.NavigateAsync(direction, from, ct) is { } id ? Results.Ok(new { id }) : Results.NotFound());

        g.MapGet("/{id:int}/parent-chain", (int id, EmployeeService employees, CancellationToken ct) => employees.ParentChainAsync(id, ct));

        g.MapPost("", async (EmployeeInput input, EmployeeService employees, CancellationToken ct) =>
        {
            var id = await employees.CreateAsync(input, ct);
            return Results.Created($"/api/employees/{id}", new { id });
        }).AddEndpointFilter(new RoleFilter(EditRoles));

        g.MapPut("/{id:int}", async (int id, EmployeeInput input, EmployeeService employees, CancellationToken ct) =>
            await employees.UpdateAsync(id, input, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(EditRoles));

        g.MapDelete("/{id:int}", async (int id, EmployeeService employees, CancellationToken ct) =>
            await employees.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(EditRoles));

        // ---- Daily attendance ----
        var attendance = app.MapGroup("/api/attendance").WithTags("Attendance").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        attendance.MapGet("", (DateOnly? date, AttendanceService service, CancellationToken ct) => service.GetDayAsync(date, ct));

        attendance.MapPut("", async (AttendanceSaveRequest body, AttendanceService service, CancellationToken ct) =>
        {
            await service.SaveDayAsync(body, ct);
            return Results.NoContent();
        }).AddEndpointFilter(new RoleFilter(AttendanceRoles));
    }
}
