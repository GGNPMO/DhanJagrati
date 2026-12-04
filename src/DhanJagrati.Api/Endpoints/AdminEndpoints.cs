using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Admin;
using DhanJagrati.Application.Loans;

namespace DhanJagrati.Api.Endpoints;

public sealed record UpdateSettingRequest(string? Value);
public sealed record DayClosingRequest(DateOnly? BusinessDate, string? Remarks);

public static class AdminEndpoints
{
    private static readonly string[] AdminRoles = ["ADMIN"];
    private static readonly string[] ManagerRoles = ["ADMIN", "MANAGER"];

    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        // ---- Settings (module switches, EMI defaults) ----
        api.MapGet("/settings", (AdminService admin, CancellationToken ct) => admin.SettingsAsync(ct)).WithTags("Settings");
        api.MapPut("/settings/{key}", async (string key, UpdateSettingRequest body, AdminService admin, CancellationToken ct) =>
            await admin.UpdateSettingAsync(key, body.Value, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(AdminRoles)).WithTags("Settings");

        // ---- MASTER > Date Closing by User ----
        var closing = api.MapGroup("/day-closing").WithTags("Day closing");
        closing.MapGet("", (AdminService admin, CancellationToken ct) => admin.DayClosingsAsync(ct));
        closing.MapPost("", async (DayClosingRequest body, AdminService admin, CancellationToken ct) =>
        {
            await admin.CloseDayAsync(body.BusinessDate, body.Remarks, ct);
            return Results.NoContent();
        }).AddEndpointFilter(new RoleFilter(ManagerRoles));
        closing.MapDelete("/{date}", async (DateOnly date, AdminService admin, CancellationToken ct) =>
            await admin.ReopenDayAsync(date, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(AdminRoles));

        // ---- Loan plan EMI preview (uses the plan's configurable EMI method) ----
        api.MapPost("/loan-plans/{planId:int}/emi-preview", async (int planId, EmiPreviewRequest body, HttpContext http,
            LoanTermsCalculator terms, CancellationToken ct) =>
            await terms.PreviewPlanAsync(planId, body, http.Session().BusinessDate, ct) is { } preview ? Results.Ok(preview) : Results.NotFound())
            .WithTags("Loan plans");

        api.MapGet("/dashboard", (AdminService admin, CancellationToken ct) => admin.DashboardAsync(ct)).WithTags("Dashboard");
    }
}
