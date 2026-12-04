using DhanJagrati.Application.Accounts;
using DhanJagrati.Domain.Accounts;
using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Loans;

/// <summary>
/// LOAN MASTER > Loan Approve. Each loan is processed in its own transaction so one failure
/// does not block the rest of the batch.
///   Approve     : PENDING  -> APPROVED, EMI schedule generated, disbursement voucher posted.
///   Dis-approve : APPROVED -> PENDING,  only before any recovery; schedule removed, voucher cancelled.
///   Reject      : PENDING  -> REJECTED.
/// </summary>
public sealed class LoanApprovalService(ILoanApprovalRepository approvals, PostingService posting, IUnitOfWork uow, IUserContext user, IClock clock)
{
    public Task<IReadOnlyList<ApprovalListItem>> ListAsync(DateOnly? from, DateOnly? to, string? status, string? loanNo, CancellationToken ct)
    {
        var d = user.BusinessDate;
        return approvals.ListAsync(user.BranchId, from ?? new DateOnly(d.Year, d.Month, 1).AddMonths(-2), to ?? d,
            status?.ToUpperInvariant() == "APPROVED" ? "APPROVED" : "PENDING", Text.Clean(loanNo, upper: true), ct);
    }

    public Task<IReadOnlyList<ApprovalResult>> ApproveAsync(ApprovalActionRequest request, CancellationToken ct) =>
        ForEachAsync(request, (id, date) => ApproveOneAsync(id, date, ct), ct);

    public Task<IReadOnlyList<ApprovalResult>> DisapproveAsync(ApprovalActionRequest request, CancellationToken ct) =>
        ForEachAsync(request, (id, date) => DisapproveOneAsync(id, date, request.Remarks, ct), ct);

    public Task<IReadOnlyList<ApprovalResult>> RejectAsync(ApprovalActionRequest request, CancellationToken ct) =>
        ForEachAsync(request, (id, date) => RejectOneAsync(id, date, request.Remarks, ct), ct);

    private async Task<IReadOnlyList<ApprovalResult>> ForEachAsync(ApprovalActionRequest request, Func<int, DateOnly, Task<ApprovalResult>> action, CancellationToken ct)
    {
        var date = request.Date ?? user.BusinessDate;
        var v = new FieldValidator();
        if (request.LoanIds is not { Count: > 0 }) v.Add("loanIds", "Select at least one loan.");
        if (date > clock.Today) v.Add("date", "Date cannot be in the future.");
        v.ThrowIfAny();

        var results = new List<ApprovalResult>();
        foreach (var id in request.LoanIds.Distinct())
        {
            await using var tx = await uow.BeginAsync(ct);
            try
            {
                var result = await action(id, date);
                if (result.Success) await tx.CommitAsync(ct); else await tx.RollbackAsync(ct);
                results.Add(result);
            }
            catch (DomainException ex)
            {
                await tx.RollbackAsync(ct);
                results.Add(new ApprovalResult(id, null, false, ex.Message));
            }
        }
        return results;
    }

    private async Task<ApprovalResult> ApproveOneAsync(int id, DateOnly date, CancellationToken ct)
    {
        var loan = await approvals.LockAsync(user.BranchId, id, ct);
        if (loan is null) return new ApprovalResult(id, null, false, "Loan not found in this branch.");
        if (loan.Status != "PENDING") return new ApprovalResult(id, loan.LoanNo, false, $"Loan is {loan.Status}, not pending.");
        if (date < loan.ApplicationDate) return new ApprovalResult(id, loan.LoanNo, false, "Approval date is before the application date.");
        if (loan.EmiStartDate <= date) return new ApprovalResult(id, loan.LoanNo, false, "First EMI date must be after the approval date; edit the application.");

        // Repayment schedule
        var schedule = EmiScheduleBuilder.Build(loan.LoanAmount, loan.EmiAmount, loan.NoOfInstallments,
            EmiCodes.ParseSplit(loan.InterestSplit), EmiCodes.ParseFrequency(loan.EmiMode), loan.EmiStartDate);
        await approvals.InsertScheduleAsync(id, schedule, ct);

        // Disbursement voucher: Dr loan portfolio; Cr cash/bank (net) and each deduction
        var branchId = user.BranchId;
        var map = await posting.LedgerMapAsync(ct);
        var payout = loan.DisbursementLedgerId ?? map["CASH"];
        var narration = $"LOAN DISBURSED {loan.LoanNo} - {loan.MemberName}";
        var (voucherId, voucherNo) = await posting.PostAsync(new VoucherHeader
        {
            Date = date,
            BranchId = branchId,
            VoucherType = "LOAN_DISBURSE",
            PaymentMode = loan.DisbursementMode,
            ChequeNo = loan.ChequeNo,
            ChequeDate = loan.ChequeNo is null ? null : date,
            PayeeName = loan.MemberName,
            Narration = narration,
            SourceModule = "LOAN",
            SourceId = id,
            UserId = user.UserId
        },
        [
            new PostingLine(map["LOAN_PORTFOLIO"], branchId, loan.LoanAmount, 0, narration),
            new PostingLine(payout, branchId, 0, loan.NetDisbursedAmount, narration),
            new PostingLine(map["PROCESSING_FEE"], branchId, 0, loan.ProcessingFee, $"PROCESSING FEE {loan.LoanNo}"),
            new PostingLine(map["GST_PAYABLE"], branchId, 0, loan.GstAmount, $"GST {loan.LoanNo}"),
            new PostingLine(map["SHARE_CAPITAL"], branchId, 0, loan.ShareAmount, $"SHARE {loan.LoanNo}"),
            new PostingLine(map["INSURANCE"], branchId, 0, loan.InsuranceAmount, $"INSURANCE {loan.LoanNo}")
        ], ct);

        await approvals.MarkApprovedAsync(id, date, user.UserId, voucherId, $"Voucher {voucherNo}", ct);
        return new ApprovalResult(id, loan.LoanNo, true, $"Approved; voucher {voucherNo}.");
    }

    private async Task<ApprovalResult> DisapproveOneAsync(int id, DateOnly date, string? remarks, CancellationToken ct)
    {
        var loan = await approvals.LockAsync(user.BranchId, id, ct);
        if (loan is null) return new ApprovalResult(id, null, false, "Loan not found in this branch.");
        if (loan.Status != "APPROVED") return new ApprovalResult(id, loan.LoanNo, false, $"Loan is {loan.Status}, not approved.");
        if (loan.Recoveries > 0) return new ApprovalResult(id, loan.LoanNo, false, "EMIs have been received; it cannot be dis-approved.");

        if (loan.DisbursementVoucherId is { } voucherId) await posting.CancelAsync(voucherId, user.UserId, ct);
        await approvals.RevertToPendingAsync(id, date, user.UserId, Text.Clean(remarks), ct);
        return new ApprovalResult(id, loan.LoanNo, true, "Dis-approved; disbursement voucher cancelled.");
    }

    private async Task<ApprovalResult> RejectOneAsync(int id, DateOnly date, string? remarks, CancellationToken ct)
    {
        var loan = await approvals.LockAsync(user.BranchId, id, ct);
        if (loan is null) return new ApprovalResult(id, null, false, "Loan not found in this branch.");
        if (loan.Status != "PENDING") return new ApprovalResult(id, loan.LoanNo, false, $"Loan is {loan.Status}; only pending loans can be rejected.");
        await approvals.MarkRejectedAsync(id, date, user.UserId, Text.Clean(remarks), ct);
        return new ApprovalResult(id, loan.LoanNo, true, "Rejected.");
    }
}
