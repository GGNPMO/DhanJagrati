using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Accounts;

namespace DhanJagrati.Api.Endpoints;

/// <summary>ACCOUNT menu: groups &amp; ledgers, journal vouchers, cash book, trial balance, P&amp;L, balance sheet.</summary>
public static class AccountEndpoints
{
    private static readonly string[] AccountRoles = ["ADMIN", "MANAGER", "ACCOUNTANT"];

    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        // Disbursement / receipt accounts: every signed-in user (loan, recovery and saving screens)
        app.MapGet("/api/accounts/cash-bank-ledgers", (VoucherService vouchers, CancellationToken ct) => vouchers.CashBankLedgersAsync(ct))
            .WithTags("Accounts").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        var acc = app.MapGroup("/api/accounts").WithTags("Accounts")
            .RequireAuthorization()
            .AddEndpointFilter<PasswordChangedFilter>()
            .AddEndpointFilter(new RoleFilter(AccountRoles));

        // ---- Groups & ledgers ----
        acc.MapGet("/natures", (LedgerService ledgers, CancellationToken ct) => ledgers.NaturesAsync(ct));
        acc.MapGet("/ledgers", (LedgerService ledgers, CancellationToken ct) => ledgers.ListAsync(ct));
        acc.MapPost("/ledgers", async (LedgerInput input, LedgerService ledgers, CancellationToken ct) =>
        {
            var id = await ledgers.CreateAsync(input, ct);
            return Results.Created($"/api/accounts/ledgers/{id}", new { id });
        });
        acc.MapPut("/ledgers/{id:int}", async (int id, LedgerInput input, LedgerService ledgers, CancellationToken ct) =>
            await ledgers.UpdateAsync(id, input, ct) ? Results.NoContent() : Results.NotFound());
        acc.MapDelete("/ledgers/{id:int}", async (int id, LedgerService ledgers, CancellationToken ct) =>
            await ledgers.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        // ---- Vouchers (Ledger Transaction Journal) ----
        acc.MapGet("/vouchers", (DateOnly? from, DateOnly? to, string? search, bool? manualOnly, VoucherService vouchers, CancellationToken ct) =>
            vouchers.SearchAsync(from, to, search, manualOnly, ct));
        acc.MapGet("/vouchers/{id:long}", async (long id, VoucherService vouchers, CancellationToken ct) =>
            await vouchers.GetAsync(id, ct) is { } v ? Results.Ok(v) : Results.NotFound());
        acc.MapGet("/vouchers/navigate", async (Navigate direction, string? from, VoucherService vouchers, CancellationToken ct) =>
            await vouchers.NavigateAsync(direction, from, ct) is { } id ? Results.Ok(new { id }) : Results.NotFound());
        acc.MapPost("/vouchers", async (VoucherInput input, VoucherService vouchers, CancellationToken ct) =>
        {
            var id = await vouchers.CreateAsync(input, ct);
            return Results.Created($"/api/accounts/vouchers/{id}", new { id });
        });
        acc.MapPost("/vouchers/{id:long}/cancel", async (long id, VoucherService vouchers, CancellationToken ct) =>
        {
            await vouchers.CancelAsync(id, ct);
            return Results.NoContent();
        }).AddEndpointFilter(new RoleFilter("ADMIN", "MANAGER"));

        // ---- Reports (branchId = 0 means all branches, administrators only) ----
        acc.MapGet("/reports/cash-book", (int? branchId, DateOnly? from, DateOnly? to, int? cashLedgerId, int? groupLedgerId, string? mode,
            AccountReportService reports, CancellationToken ct) => reports.CashBookAsync(branchId, from, to, cashLedgerId, groupLedgerId, mode, ct));
        acc.MapGet("/reports/trial-balance", (int? branchId, DateOnly? from, DateOnly? to, AccountReportService reports, CancellationToken ct) =>
            reports.TrialBalanceAsync(branchId, from, to, ct));
        acc.MapGet("/reports/profit-loss", (int? branchId, DateOnly? from, DateOnly? to, AccountReportService reports, CancellationToken ct) =>
            reports.ProfitLossAsync(branchId, from, to, ct));
        acc.MapGet("/reports/balance-sheet", (int? branchId, DateOnly? to, AccountReportService reports, CancellationToken ct) =>
            reports.BalanceSheetAsync(branchId, to, ct));
        acc.MapGet("/reports/ledger-statement", (int ledgerId, int? branchId, DateOnly? from, DateOnly? to, AccountReportService reports, CancellationToken ct) =>
            reports.LedgerStatementAsync(ledgerId, branchId, from, to, ct));
    }
}
