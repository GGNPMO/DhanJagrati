using DhanJagrati.Application.Accounts;
using DhanJagrati.Application.Savings;
using DhanJagrati.Domain.Accounts;
using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Recovery;

/// <summary>
/// LOAN MASTER > Loan Settlement. Close = pre-closure: remaining principal + interest due till date
/// + late fee + pre-close charges; interest of future EMIs is waived. Re-open reverses it exactly.
/// </summary>
public sealed class SettlementService(
    ILoanPositionStore positions, ISettlementRepository settlements, ISavingRepository savings, SavingTransactionPoster savingPoster,
    PostingService posting, IUnitOfWork uow, IUserContext user, IClock clock)
{
    private static readonly string[] Modes = ["CASH", "CHEQUE", "NEFT", "RTGS", "IMPS", "UPI", "SAVING"];

    public async Task<SettlementView?> QuoteAsync(int? loanId, string? loanNo, DateOnly? onDate, CancellationToken ct)
    {
        var date = onDate ?? user.BusinessDate;
        var position = await positions.LoadAsync(user.BranchId, loanId, Text.Clean(loanNo, upper: true), forUpdate: false, ct);
        if (position is null) return null;
        var (loan, schedule) = position;
        var installments = schedule.Select(s => s.ToPosition()).ToList();
        var lateFee = await LateFeeAsync(loan, installments, date, ct);
        var last = await settlements.LastAsync(loan.LoanId, ct);

        return new SettlementView
        {
            Loan = loan,
            Quote = RecoveryMath.Quote(installments, date, lateFee, loan.PreCloseChargesPct),
            SuggestedLateFee = lateFee,
            OpenInstallments = installments.Count(p => p.IsOpen),
            CanClose = loan.Status == "APPROVED" && installments.Any(p => p.IsOpen),
            CanReopen = loan.Status == "CLOSED" && last?.ActionType == "CLOSE",
            Last = last
        };
    }

    public async Task<LastSettlement> CloseAsync(SettlementInput input, CancellationToken ct)
    {
        var branchId = user.BranchId;
        input.PaymentMode = Text.Clean(input.PaymentMode, upper: true) ?? "CASH";
        input.ChequeNo = Text.Clean(input.ChequeNo, upper: true);
        input.SavingAccountNo = Text.Clean(input.SavingAccountNo, upper: true);
        input.Remarks = Text.Clean(input.Remarks);
        var date = input.Date ?? user.BusinessDate;

        var v = new FieldValidator();
        v.OneOf(input.PaymentMode, Modes, "paymentMode");
        if (input.LateFee < 0) v.Add("lateFee", "Cannot be negative.");
        if (input.PreCloseCharges < 0) v.Add("preCloseCharges", "Cannot be negative.");
        if (date > clock.Today) v.Add("date", "Cannot be in the future.");
        if (input.PaymentMode == "CHEQUE" && input.ChequeNo is null) v.Add("chequeNo", "Cheque number is required.");
        v.MaxLength(input.Remarks, 300, "remarks");
        v.ThrowIfAny();

        await using var tx = await uow.BeginAsync(ct);
        var (loan, schedule) = await positions.LoadAsync(branchId, input.LoanId, null, forUpdate: true, ct)
                               ?? throw new DomainException("Loan not found in this branch.", 404);
        if (loan.Status != "APPROVED") throw new DomainException($"Loan is {loan.Status}; only approved loans can be settled.", 409);
        if (loan.DisbursedOn is { } disbursed && date < disbursed) throw new DomainException("Settlement date is before the disbursement date.", 400);

        var installments = schedule.Select(s => s.ToPosition()).ToList();
        var open = installments.Where(p => p.IsOpen).ToList();
        if (open.Count == 0) throw new DomainException("Nothing is outstanding on this loan.", 409);

        var lateFee = input.LateFee ?? await LateFeeAsync(loan, installments, date, ct);
        var quote = RecoveryMath.Quote(installments, date, lateFee, loan.PreCloseChargesPct);
        var charges = input.PreCloseCharges ?? quote.PreCloseCharges;
        var net = quote.AmountToBeReceived + lateFee + charges;

        var map = await posting.LedgerMapAsync(ct);
        int receiptLedger;
        int? savingAccountId = null;
        if (input.PaymentMode == "SAVING")
        {
            var accountNo = input.SavingAccountNo ?? loan.SavingAccountNo ?? throw Invalid("savingAccountNo", "Enter the saving account to debit.");
            var account = await savings.FindBorrowerAccountAsync(accountNo, branchId, loan.LoanId, ct)
                          ?? throw Invalid("savingAccountNo", "Saving account of this member not found in the branch.");
            savingAccountId = account.AccountId;
            receiptLedger = account.DepositLedgerId;
        }
        else
        {
            receiptLedger = input.LedgerId ?? map["CASH"];
        }

        var settlementId = await settlements.InsertCloseAsync(
            new SettlementCloseRecord(loan.LoanId, date, quote, lateFee, charges, net, input.PaymentMode, input.Remarks, user.UserId), ct);

        var narration = $"LOAN PRE-CLOSED {loan.LoanNo} - {loan.MemberName}";
        var (voucherId, _) = await posting.PostAsync(new VoucherHeader
        {
            Date = date,
            BranchId = branchId,
            VoucherType = "LOAN_CLOSE",
            PaymentMode = input.PaymentMode,
            ChequeNo = input.ChequeNo,
            ChequeDate = input.ChequeNo is null ? null : date,
            PayeeName = loan.MemberName,
            Narration = narration,
            SourceModule = "SETTLEMENT",
            SourceId = settlementId,
            UserId = user.UserId
        },
        [
            new PostingLine(receiptLedger, branchId, net, 0, narration),
            new PostingLine(map["LOAN_PORTFOLIO"], branchId, 0, quote.BalancePrincipal, narration),
            new PostingLine(map["LOAN_INTEREST"], branchId, 0, quote.InterestDueTillDate, narration),
            new PostingLine(map["LATE_FEE"], branchId, 0, lateFee, narration),
            new PostingLine(map["PRECLOSE_CHARGES"], branchId, 0, charges, narration)
        ], ct);

        long? savingTxnId = null;
        if (savingAccountId is { } accountId)
            savingTxnId = (await savingPoster.PostAsync(accountId, branchId, date, 'D', net, "LOAN_RECOVERY", "TRANSFER", null,
                narration, "SETTLEMENT", settlementId, voucherId, user.UserId, ct)).TxnId;

        // Schedule: principal and due interest paid; future interest waived. Lines allow an exact re-open.
        var lines = open.Select(p => new SettlementLineRecord(p.InstallmentNo, p.PrincipalDue, p.DueDate <= date ? p.InterestDue : 0m,
            schedule.First(s => s.InstallmentNo == p.InstallmentNo).Status)).ToList();
        await settlements.ApplyCloseLinesAsync(settlementId, loan.LoanId, date, lines, ct);
        await settlements.SetPostingRefsAsync(settlementId, voucherId, savingTxnId, ct);
        await positions.ChangeStatusAsync(loan.LoanId, "CLOSE", "APPROVED", "CLOSED", date, input.Remarks ?? "Pre-closed by settlement", user.UserId, ct);

        var result = await settlements.LastAsync(loan.LoanId, ct);
        await tx.CommitAsync(ct);
        return result!;
    }

    public async Task<LastSettlement> ReopenAsync(ReopenRequest request, CancellationToken ct)
    {
        var date = request.Date ?? user.BusinessDate;
        if (date > clock.Today) throw Invalid("date", "Cannot be in the future.");
        await using var tx = await uow.BeginAsync(ct);
        var loan = (await positions.LoadAsync(user.BranchId, request.LoanId, null, forUpdate: true, ct)
                    ?? throw new DomainException("Loan not found in this branch.", 404)).Loan;
        if (loan.Status != "CLOSED") throw new DomainException("Only closed loans can be re-opened.", 409);

        var last = await settlements.LockLastAsync(loan.LoanId, ct);
        if (last is null || last.ActionType != "CLOSE")
            throw new DomainException("This loan was closed by full repayment, not by settlement. Reverse its last receipt instead.", 409);

        if (last.VoucherId is { } voucherId) await posting.CancelAsync(voucherId, user.UserId, ct);
        await settlements.RevertScheduleAsync(loan.LoanId, last.SettlementId, ct);

        if (last.SavingTxnId is { } savingTxnId)
            await savingPoster.ReverseAsync(savingTxnId, user.BranchId, date, last.NetCloseAmount, $"SETTLEMENT REVERSED {loan.LoanNo}",
                "SETTLEMENT", last.SettlementId, user.UserId, ct);

        var remarks = Text.Clean(request.Remarks) ?? "Settlement reversed";
        await settlements.InsertReopenAsync(loan.LoanId, date, remarks, user.UserId, ct);
        await positions.ChangeStatusAsync(loan.LoanId, "REOPEN", "CLOSED", "APPROVED", date, remarks, user.UserId, ct);

        var result = await settlements.LastAsync(loan.LoanId, ct);
        await tx.CommitAsync(ct);
        return result!;
    }

    private async Task<decimal> LateFeeAsync(LoanHeader loan, IReadOnlyList<InstallmentPosition> installments, DateOnly date, CancellationToken ct)
    {
        var settings = await positions.LateFeeSettingsAsync(ct);
        return settings.Enabled ? RecoveryMath.LateFeeOwed(installments, date, settings.GraceDays, loan.LateFeePerInstallment).Values.Sum() : 0;
    }

    private static ValidationFailedException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
