using DhanJagrati.Application.Accounts;
using DhanJagrati.Application.Savings;
using DhanJagrati.Domain.Accounts;
using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Recovery;

/// <summary>LOAN MASTER > Loan Recovery (single), Loan Bulk Recovery and receipt reversal.</summary>
public sealed class RecoveryService(
    ILoanPositionStore positions, IRecoveryRepository recoveries, ISavingRepository savings, SavingTransactionPoster savingPoster,
    PostingService posting, IUnitOfWork uow, INumberSeries numbers, IUserContext user, IClock clock)
{
    private static readonly string[] Modes = ["CASH", "CHEQUE", "NEFT", "RTGS", "IMPS", "UPI", "SAVING"];

    public async Task<RecoveryPrefill?> PrefillAsync(int? loanId, string? loanNo, DateOnly? onDate, CancellationToken ct)
    {
        var date = onDate ?? user.BusinessDate;
        var position = await positions.LoadAsync(user.BranchId, loanId, Text.Clean(loanNo, upper: true), forUpdate: false, ct);
        if (position is null) return null;
        var (loan, schedule) = position;
        var installments = schedule.Select(s => s.ToPosition()).ToList();
        var open = installments.Where(p => p.IsOpen).ToList();
        var owed = await LateFeeOwedAsync(loan, installments, date, ct);

        return new RecoveryPrefill
        {
            Loan = loan,
            NextInstallmentNo = open.FirstOrDefault()?.InstallmentNo,
            NextDueDate = open.FirstOrDefault()?.DueDate,
            FollowingDueDate = open.Skip(1).FirstOrDefault()?.DueDate,
            NextInstallmentBalance = open.FirstOrDefault()?.BalanceDue ?? 0,
            OverdueCount = open.Count(p => p.DueDate <= date),
            OverdueAmount = open.Where(p => p.DueDate <= date).Sum(p => p.BalanceDue),
            LateFeeSuggested = owed.Values.Sum(),
            TotalOutstanding = open.Sum(p => p.BalanceDue),
            PaidInstallments = installments.Count(p => !p.IsOpen),
            Schedule = schedule
        };
    }

    public Task<IReadOnlyList<ReceiptHistoryItem>> HistoryAsync(int loanId, CancellationToken ct) => recoveries.HistoryAsync(user.BranchId, loanId, ct);

    public async Task<RecoveryReceipt> PostAsync(RecoveryInput input, CancellationToken ct)
    {
        await using var tx = await uow.BeginAsync(ct);
        var receipt = await PostCoreAsync(input, input.TransDate ?? user.BusinessDate, null, ct);
        await tx.CommitAsync(ct);
        return receipt;
    }

    private async Task<RecoveryReceipt> PostCoreAsync(RecoveryInput input, DateOnly date, int? batchId, CancellationToken ct)
    {
        var branchId = user.BranchId;
        input.PaymentMode = Text.Clean(input.PaymentMode, upper: true) ?? "CASH";
        input.ChequeNo = Text.Clean(input.ChequeNo, upper: true);
        input.BankName = Text.Clean(input.BankName, upper: true);
        input.RefTransNo = Text.Clean(input.RefTransNo, upper: true);
        input.Remarks = Text.Clean(input.Remarks);
        input.EmployeeCode = Text.Clean(input.EmployeeCode, upper: true);
        input.SavingAccountNo = Text.Clean(input.SavingAccountNo, upper: true);

        var v = new FieldValidator();
        v.OneOf(input.PaymentMode, Modes, "paymentMode");
        if (input.Amount < 0 || input.LateFee < 0 || input.ChequeBounceCharges < 0) v.Add("amount", "Amounts cannot be negative.");
        if (input.Amount + input.LateFee + input.ChequeBounceCharges <= 0) v.Add("amount", "Enter the amount received.");
        if (date > clock.Today) v.Add("transDate", "Cannot be in the future.");
        if (input.PaymentMode == "CHEQUE" && input.ChequeNo is null) v.Add("chequeNo", "Cheque number is required.");
        v.MaxLength(input.ChequeNo, 30, "chequeNo");
        v.MaxLength(input.BankName, 120, "bankName");
        v.MaxLength(input.RefTransNo, 40, "refTransNo");
        v.MaxLength(input.Remarks, 300, "remarks");
        v.ThrowIfAny();

        var (loan, schedule) = await positions.LoadAsync(branchId, input.LoanId, null, forUpdate: true, ct)
                               ?? throw new DomainException("Loan not found in this branch.", 404);
        if (loan.Status != "APPROVED") throw new DomainException($"Loan {loan.LoanNo} is {loan.Status}; EMIs can only be received on approved loans.", 409);
        if (loan.DisbursedOn is { } disbursed && date < disbursed) throw new DomainException("Recovery date is before the disbursement date.", 400);

        var installments = schedule.Select(s => s.ToPosition()).ToList();
        var owed = await LateFeeOwedAsync(loan, installments, date, ct);

        IReadOnlyList<Allocation> allocations;
        try
        {
            allocations = RecoveryMath.Allocate(installments, input.Amount, input.LateFee, owed);
        }
        catch (EmiCalculationException ex)
        {
            throw Invalid("amount", ex.Message);
        }
        if (allocations.Count == 0)
        {
            var first = installments.FirstOrDefault(p => p.IsOpen) ?? throw new DomainException("The loan has no outstanding EMI.", 409);
            allocations = [new Allocation(first.InstallmentNo, 0, 0, 0)];
        }

        var principal = allocations.Sum(a => a.Principal);
        var interest = allocations.Sum(a => a.Interest);
        var lateFee = allocations.Sum(a => a.LateFee);
        var total = principal + interest + lateFee + input.ChequeBounceCharges;

        // Where the money comes from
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
            if (!await posting.IsActiveCashBankLedgerAsync(receiptLedger, ct)) throw Invalid("ledgerId", "Select a cash or bank ledger.");
        }

        var employeeId = loan.EmployeeId;
        if (input.EmployeeCode is not null)
            employeeId = await positions.FindEmployeeIdAsync(input.EmployeeCode, ct) ?? throw Invalid("employeeCode", "Employee code not found.");

        var receiptNo = await numbers.NextAsync("RECEIPT", 0, ct);
        var narration = $"EMI RECEIVED {loan.LoanNo} - {loan.MemberName} (RCPT {receiptNo})";
        var (voucherId, voucherNo) = await posting.PostAsync(new VoucherHeader
        {
            Date = date,
            BranchId = branchId,
            VoucherType = "LOAN_RECOVERY",
            PaymentMode = input.PaymentMode,
            ChequeNo = input.ChequeNo,
            ChequeDate = input.ChequeNo is null ? null : input.ChequeDate ?? date,
            PayeeName = loan.MemberName,
            Narration = narration,
            SourceModule = "RECOVERY",
            SourceId = loan.LoanId,
            UserId = user.UserId
        },
        [
            new PostingLine(receiptLedger, branchId, total, 0, narration),
            new PostingLine(map["LOAN_PORTFOLIO"], branchId, 0, principal, narration),
            new PostingLine(map["LOAN_INTEREST"], branchId, 0, interest, narration),
            new PostingLine(map["LATE_FEE"], branchId, 0, lateFee, narration),
            new PostingLine(map["BOUNCE_CHARGES"], branchId, 0, input.ChequeBounceCharges, narration)
        ], ct);

        long? savingTxnId = null;
        decimal? savingBalance = null;
        if (savingAccountId is { } accountId)
        {
            var txn = await savingPoster.PostAsync(accountId, branchId, date, 'D', total, "LOAN_RECOVERY", "TRANSFER",
                null, narration, "RECOVERY", loan.LoanId, voucherId, user.UserId, ct);
            savingTxnId = txn.TxnId;
            savingBalance = txn.BalanceAfter;
        }

        var lines = new List<ReceiptLine>();
        var chequeDate = input.ChequeNo is null ? (DateOnly?)null : input.ChequeDate ?? date;
        for (var k = 0; k < allocations.Count; k++)
        {
            var a = allocations[k];
            var bounce = k == 0 ? input.ChequeBounceCharges : 0;
            var transNo = await numbers.NextAsync("RECOVERY", 0, ct);
            var installment = schedule.First(s => s.InstallmentNo == a.InstallmentNo);
            await recoveries.InsertLineAsync(new RecoveryLineRecord(transNo, date, branchId, loan.LoanId, a.InstallmentNo, installment.EmiAmount,
                a.Principal, a.Interest, owed.TryGetValue(a.InstallmentNo, out var o) ? o : 0m, a.LateFee, bounce, a.Total + bounce,
                input.PaymentMode, input.RefTransNo, input.ChequeNo, chequeDate, input.BankName, receiptNo, input.Remarks, employeeId, batchId,
                voucherId, savingTxnId, user.UserId), ct);
            lines.Add(new ReceiptLine(a.InstallmentNo, transNo, a.Principal, a.Interest, a.LateFee));
        }

        await positions.ApplyToScheduleAsync(loan.LoanId, allocations.Select(a => new SchedulePayment(a.InstallmentNo, a.Principal, a.Interest, a.LateFee)), date, ct);

        // Fully repaid -> close the loan
        var closed = await positions.CountOpenInstallmentsAsync(loan.LoanId, ct) == 0;
        if (closed)
            await positions.ChangeStatusAsync(loan.LoanId, "CLOSE", "APPROVED", "CLOSED", date, $"Fully repaid (receipt {receiptNo})", user.UserId, ct);

        return new RecoveryReceipt(receiptNo, voucherNo, date, loan.LoanId, loan.LoanNo, loan.MemberName, input.PaymentMode, lines,
            input.ChequeBounceCharges, total, closed, savingBalance);
    }

    /// <summary>Reverses every line of a receipt: schedule restored, voucher cancelled, saving account re-credited.</summary>
    public async Task<string> ReverseAsync(string receiptNo, DateOnly? onDate, CancellationToken ct)
    {
        var date = onDate ?? user.BusinessDate;
        await using var tx = await uow.BeginAsync(ct);
        var rows = await recoveries.LockReceiptAsync(user.BranchId, receiptNo, ct);
        if (rows.Count == 0) throw new DomainException("Receipt not found (or already reversed) in this branch.", 404);

        var loanId = rows[0].LoanId;
        if (await recoveries.IsClosedBySettlementAsync(loanId, ct))
            throw new DomainException("The loan is closed by settlement; re-open it before reversing receipts.", 409);

        if (rows[0].VoucherId is { } voucherId) await posting.CancelAsync(voucherId, user.UserId, ct);

        await positions.ApplyToScheduleAsync(loanId, rows.Select(r => new SchedulePayment(r.InstallmentNo, -r.PrincipalAmount, -r.InterestAmount, -r.LateFeePaid)), null, ct);
        await recoveries.MarkReceiptReversedAsync(receiptNo, ct);

        if (rows.Select(r => r.SavingTxnId).FirstOrDefault(id => id is not null) is { } savingTxnId)
            await savingPoster.ReverseAsync(savingTxnId, user.BranchId, date, rows.Sum(r => r.NetAmount), $"REVERSAL OF RECEIPT {receiptNo}",
                "RECOVERY", loanId, user.UserId, ct);

        if (rows[0].LoanStatus == "CLOSED")
            await positions.ChangeStatusAsync(loanId, "REOPEN", "CLOSED", "APPROVED", date, $"Receipt {receiptNo} reversed", user.UserId, ct);

        await tx.CommitAsync(ct);
        return rows[0].LoanNo;
    }

    // ---- Bulk recovery ----

    public Task<IReadOnlyList<BulkDueItem>> BulkDueAsync(string? employeeCode, int? groupId, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        recoveries.BulkDueAsync(user.BranchId, Text.Clean(employeeCode, upper: true), groupId, from ?? user.BusinessDate.AddDays(-30), to ?? user.BusinessDate, ct);

    /// <summary>One batch row, then each loan in its own transaction (a failure does not stop the others).</summary>
    public async Task<IReadOnlyList<BulkResult>> BulkPostAsync(BulkRecoveryInput input, CancellationToken ct)
    {
        input.PaymentMode = Text.Clean(input.PaymentMode, upper: true) ?? "CASH";
        input.EmployeeCode = Text.Clean(input.EmployeeCode, upper: true);
        var date = input.PaidDate ?? user.BusinessDate;
        var v = new FieldValidator();
        v.OneOf(input.PaymentMode, ["CASH", "SAVING"], "paymentMode");
        if (input.Items.Count == 0) v.Add("items", "Select at least one loan.");
        if (input.Items.Any(i => i.Amount <= 0)) v.Add("items", "Every selected loan needs an amount.");
        if (date > clock.Today) v.Add("paidDate", "Cannot be in the future.");
        v.ThrowIfAny();

        var employeeId = input.EmployeeCode is null ? null : await positions.FindEmployeeIdAsync(input.EmployeeCode, ct);
        var batchId = await recoveries.CreateBulkBatchAsync(new BulkBatchRecord(user.BranchId, employeeId, input.GroupId, input.DueFrom, input.DueTo,
            date, input.PaymentMode, input.GroupId is not null ? "GROUP" : employeeId is not null ? "ADVISOR" : "LOAN", user.UserId), ct);

        var results = new List<BulkResult>();
        decimal total = 0;
        foreach (var item in input.Items.GroupBy(i => i.LoanId).Select(g => new BulkItem { LoanId = g.Key, Amount = g.Sum(x => x.Amount) }))
        {
            await using var tx = await uow.BeginAsync(ct);
            try
            {
                var receipt = await PostCoreAsync(new RecoveryInput
                {
                    LoanId = item.LoanId,
                    Amount = item.Amount,
                    PaymentMode = input.PaymentMode,
                    LedgerId = input.LedgerId,
                    Remarks = $"BULK RECOVERY #{batchId}"
                }, date, batchId, ct);
                await tx.CommitAsync(ct);
                total += receipt.Total;
                results.Add(new BulkResult(item.LoanId, receipt.LoanNo, true, $"Receipt {receipt.ReceiptNo}", receipt.ReceiptNo));
            }
            catch (Exception ex) when (ex is DomainException or ValidationFailedException)
            {
                await tx.RollbackAsync(ct);
                var message = ex is ValidationFailedException vf ? string.Join(" ", vf.Errors.SelectMany(e => e.Value)) : ex.Message;
                results.Add(new BulkResult(item.LoanId, null, false, message, null));
            }
        }

        await recoveries.SetBulkBatchTotalAsync(batchId, total, ct);
        return results;
    }

    private async Task<IReadOnlyDictionary<int, decimal>> LateFeeOwedAsync(LoanHeader loan, IReadOnlyList<InstallmentPosition> installments, DateOnly date, CancellationToken ct)
    {
        var settings = await positions.LateFeeSettingsAsync(ct);
        return settings.Enabled
            ? RecoveryMath.LateFeeOwed(installments, date, settings.GraceDays, loan.LateFeePerInstallment)
            : new Dictionary<int, decimal>();
    }

    private static ValidationFailedException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
