using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Recovery;
using DhanJagrati.Application.Savings;

namespace DhanJagrati.Api.Endpoints;

public sealed record CloseAccountRequest(DateOnly? Date);

/// <summary>LOAN MASTER: recovery (single / bulk), settlement; SAVING module.</summary>
public static class RecoveryEndpoints
{
    private static readonly string[] CollectRoles = ["ADMIN", "MANAGER", "OPERATOR", "FIELD_OFFICER"];
    private static readonly string[] ManagerRoles = ["ADMIN", "MANAGER"];

    public static void MapRecoveryEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        // ---- Single recovery ----
        var rec = api.MapGroup("/recoveries").WithTags("Recovery");

        rec.MapGet("/prefill", async (int? loanId, string? loanNo, DateOnly? date, RecoveryService service, CancellationToken ct) =>
            await service.PrefillAsync(loanId, loanNo, date, ct) is { } p ? Results.Ok(p) : Results.NotFound());

        rec.MapGet("", (int loanId, RecoveryService service, CancellationToken ct) => service.HistoryAsync(loanId, ct));

        rec.MapPost("", (RecoveryInput input, RecoveryService service, CancellationToken ct) => service.PostAsync(input, ct))
            .AddEndpointFilter(new RoleFilter(CollectRoles));

        rec.MapPost("/receipts/{receiptNo}/reverse", async (string receiptNo, ReverseRequest body, RecoveryService service, CancellationToken ct) =>
            Results.Ok(new { loanNo = await service.ReverseAsync(receiptNo, body.Date, ct) }))
            .AddEndpointFilter(new RoleFilter(ManagerRoles));

        // ---- Bulk recovery ----
        rec.MapGet("/bulk-due", (string? employeeCode, int? groupId, DateOnly? from, DateOnly? to, RecoveryService service, CancellationToken ct) =>
            service.BulkDueAsync(employeeCode, groupId, from, to, ct));

        rec.MapPost("/bulk", (BulkRecoveryInput input, RecoveryService service, CancellationToken ct) => service.BulkPostAsync(input, ct))
            .AddEndpointFilter(new RoleFilter(CollectRoles));

        // ---- Settlement ----
        var set = api.MapGroup("/settlements").WithTags("Settlement");

        set.MapGet("/quote", async (int? loanId, string? loanNo, DateOnly? date, SettlementService service, CancellationToken ct) =>
            await service.QuoteAsync(loanId, loanNo, date, ct) is { } q ? Results.Ok(q) : Results.NotFound());

        set.MapPost("/close", (SettlementInput input, SettlementService service, CancellationToken ct) => service.CloseAsync(input, ct))
            .AddEndpointFilter(new RoleFilter(ManagerRoles));

        set.MapPost("/reopen", (ReopenRequest body, SettlementService service, CancellationToken ct) => service.ReopenAsync(body, ct))
            .AddEndpointFilter(new RoleFilter(ManagerRoles));

        // ---- Saving module (only when MODULE.SAVING.ENABLED = true) ----
        var sav = api.MapGroup("/savings").WithTags("Saving").AddEndpointFilter<SavingEnabledFilter>();

        sav.MapGet("/products", (SavingService savings, CancellationToken ct) => savings.ProductsAsync(ct));

        sav.MapGet("/accounts", (string? search, string? memberNo, SavingService savings, CancellationToken ct) => savings.SearchAsync(search, memberNo, ct));

        sav.MapGet("/accounts/lookup", async (string accountNo, SavingService savings, CancellationToken ct) =>
            await savings.FindByNumberAsync(accountNo, ct) is { } a ? Results.Ok(a) : Results.NotFound());

        sav.MapGet("/accounts/{id:int}", async (int id, SavingService savings, CancellationToken ct) =>
            await savings.GetAsync(id, ct) is { } a ? Results.Ok(a) : Results.NotFound());

        sav.MapPost("/accounts", async (SavingAccountInput input, SavingService savings, CancellationToken ct) =>
        {
            var id = await savings.OpenAsync(input, ct);
            return Results.Created($"/api/savings/accounts/{id}", new { id });
        }).AddEndpointFilter(new RoleFilter(CollectRoles));

        sav.MapPost("/accounts/{id:int}/transactions", (int id, SavingTxnInput input, SavingService savings, CancellationToken ct) =>
            savings.TransactAsync(id, input, ct)).AddEndpointFilter(new RoleFilter(CollectRoles));

        sav.MapPost("/accounts/{id:int}/close", async (int id, CloseAccountRequest body, SavingService savings, CancellationToken ct) =>
        {
            await savings.CloseAsync(id, body.Date, ct);
            return Results.NoContent();
        }).AddEndpointFilter(new RoleFilter(ManagerRoles));

        sav.MapGet("/accounts/{id:int}/statement", (int id, DateOnly? from, DateOnly? to, SavingService savings, CancellationToken ct) =>
            savings.StatementAsync(id, from, to, ct));
    }
}

/// <summary>Saving endpoints answer only while the module is switched on in Settings.</summary>
public sealed class SavingEnabledFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var savings = context.HttpContext.RequestServices.GetRequiredService<SavingService>();
        return await savings.IsEnabledAsync(context.HttpContext.RequestAborted)
            ? await next(context)
            : Results.Problem(title: "The Saving module is switched off (Help > Settings).", statusCode: StatusCodes.Status403Forbidden);
    }
}
