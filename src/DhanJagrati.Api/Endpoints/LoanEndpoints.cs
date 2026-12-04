using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Loans;

namespace DhanJagrati.Api.Endpoints;

/// <summary>LOAN MASTER: Loan Application, Loan Approve, Loan Card / Signature Card.</summary>
public static class LoanEndpoints
{
    private static readonly string[] EditRoles = ["ADMIN", "MANAGER", "OPERATOR"];
    private static readonly string[] ApproveRoles = ["ADMIN", "MANAGER"];

    public static void MapLoanEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        // ---- Loan application ----
        var loans = api.MapGroup("/loans").WithTags("Loans");

        loans.MapGet("", (string? search, string? status, LoanService service, CancellationToken ct) => service.SearchAsync(search, status, ct));

        loans.MapGet("/{id:int}", async (int id, LoanService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } loan ? Results.Ok(loan) : Results.NotFound());

        loans.MapGet("/{id:int}/schedule", (int id, LoanService service, CancellationToken ct) => service.ScheduleAsync(id, ct));

        loans.MapGet("/navigate", async (Navigate direction, string? from, LoanService service, CancellationToken ct) =>
            await service.NavigateAsync(direction, from, ct) is { } id ? Results.Ok(new { id }) : Results.NotFound());

        loans.MapPost("/calculate", (LoanTermsRequest request, LoanService service, CancellationToken ct) => service.CalculateAsync(request, ct));

        loans.MapPost("", async (LoanInput input, LoanService service, CancellationToken ct) =>
        {
            var id = await service.CreateAsync(input, ct);
            return Results.Created($"/api/loans/{id}", new { id });
        }).AddEndpointFilter(new RoleFilter(EditRoles));

        loans.MapPut("/{id:int}", async (int id, LoanInput input, LoanService service, CancellationToken ct) =>
            await service.UpdateAsync(id, input, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(EditRoles));

        loans.MapDelete("/{id:int}", async (int id, LoanService service, CancellationToken ct) =>
            await service.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(ApproveRoles));

        // ---- Loan approve ----
        var approval = api.MapGroup("/loan-approvals").WithTags("Loan approve");

        approval.MapGet("", (DateOnly? from, DateOnly? to, string? status, string? loanNo, LoanApprovalService service, CancellationToken ct) =>
            service.ListAsync(from, to, status, loanNo, ct));

        approval.MapPost("/approve", (ApprovalActionRequest body, LoanApprovalService service, CancellationToken ct) => service.ApproveAsync(body, ct))
            .AddEndpointFilter(new RoleFilter(ApproveRoles));

        approval.MapPost("/disapprove", (ApprovalActionRequest body, LoanApprovalService service, CancellationToken ct) => service.DisapproveAsync(body, ct))
            .AddEndpointFilter(new RoleFilter(ApproveRoles));

        approval.MapPost("/reject", (ApprovalActionRequest body, LoanApprovalService service, CancellationToken ct) => service.RejectAsync(body, ct))
            .AddEndpointFilter(new RoleFilter(ApproveRoles));

        // ---- Loan card / signature card ----
        var cards = api.MapGroup("/loan-cards").WithTags("Loan cards");

        cards.MapGet("", (DateOnly? from, DateOnly? to, string? fileNo, string? loanNo, LoanCardService service, CancellationToken ct) =>
            service.SearchAsync(from, to, fileNo, loanNo, ct));

        cards.MapGet("/{loanId:int}", async (int loanId, LoanCardService service, CancellationToken ct) =>
            await service.GetAsync(loanId, ct) is { } card ? Results.Ok(card) : Results.NotFound());

        cards.MapPost("/{loanId:int}/printed", async (int loanId, CardPrintRequest body, LoanCardService service, CancellationToken ct) =>
        {
            await service.LogPrintAsync(loanId, body, ct);
            return Results.NoContent();
        });
    }
}
