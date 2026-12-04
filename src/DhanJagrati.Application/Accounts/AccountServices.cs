using DhanJagrati.Application.Security;
using DhanJagrati.Domain.Accounts;
using DhanJagrati.Domain.Members;

namespace DhanJagrati.Application.Accounts;

/// <summary>ACCOUNT > Add Groups and Ledgers (chart of accounts) with per-branch opening balances.</summary>
public sealed class LedgerService(ILedgerRepository ledgers, IUnitOfWork uow, IUserContext user)
{
    private const string DuplicateName = "A ledger or group with this name already exists.";

    public Task<IReadOnlyList<AccountNatureRow>> NaturesAsync(CancellationToken ct) => ledgers.NaturesAsync(ct);

    public Task<IReadOnlyList<LedgerRow>> ListAsync(CancellationToken ct) => ledgers.ListAsync(user.BranchId, ct);

    public async Task<int> CreateAsync(LedgerInput input, CancellationToken ct)
    {
        var record = await ValidateAsync(input, null, ct);
        await using var tx = await uow.BeginAsync(ct);
        var id = await ledgers.InsertAsync(record, user.UserId, ct);
        await SaveOpeningAsync(id, input, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> UpdateAsync(int id, LedgerInput input, CancellationToken ct)
    {
        var current = await ledgers.GetAsync(id, ct);
        if (current is null) return false;
        if (!current.IsEditable) throw new DomainException("This is a fixed primary group and cannot be changed.", 409);
        if (input.IsGroup != current.IsGroup) throw new DomainException("A ledger cannot be turned into a group (or back).", 409);
        if (current.IsSystem && (input.ParentLedgerId != current.ParentLedgerId || (input.CashBankType ?? "N") != current.CashBankType))
            throw new DomainException("System ledgers keep their group and cash/bank type; only name, bank details and flags can change.", 409);

        var record = await ValidateAsync(input, id, ct);
        await using var tx = await uow.BeginAsync(ct);
        await ledgers.UpdateAsync(id, record, ct);
        await SaveOpeningAsync(id, input, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var usage = await ledgers.GetUsageAsync(id, ct);
        if (usage is null) return false;
        if (usage.IsSystem || !usage.IsEditable || usage.Mappings > 0) throw new DomainException("System ledgers cannot be deleted.", 409);
        if (usage.Children > 0) throw new DomainException("Move or delete the ledgers under this group first.", 409);
        if (usage.Postings > 0) throw new DomainException("This ledger has postings; mark it inactive instead.", 409);

        await using var tx = await uow.BeginAsync(ct);
        var outcome = await ledgers.DeleteAsync(id, ct);
        if (outcome == DeleteOutcome.InUse) throw new DomainException("This ledger is used by loans or saving products; mark it inactive instead.", 409);
        await tx.CommitAsync(ct);
        return outcome == DeleteOutcome.Deleted;
    }

    private Task SaveOpeningAsync(int ledgerId, LedgerInput input, CancellationToken ct) =>
        input.IsGroup
            ? Task.CompletedTask
            : ledgers.SaveOpeningAsync(ledgerId, user.BranchId, input.OpeningBalance, input.OpeningBalType, input.OpeningDate ?? user.BusinessDate, ct);

    /// <summary>Normalises the input; nature and report head come from the parent group when there is one.</summary>
    private async Task<LedgerRecord> ValidateAsync(LedgerInput input, int? selfId, CancellationToken ct)
    {
        input.LedgerName = Text.Clean(input.LedgerName, upper: true);
        input.CashBankType = input.IsGroup ? "N" : Text.Clean(input.CashBankType, upper: true) ?? "N";
        input.BankAccountNo = input.CashBankType == "B" ? Text.Clean(input.BankAccountNo, upper: true) : null;
        input.IfscCode = input.CashBankType == "B" ? Text.Clean(input.IfscCode, upper: true) : null;
        input.ReportHead = Text.Clean(input.ReportHead, upper: true);
        input.OpeningBalType = Text.Clean(input.OpeningBalType, upper: true);

        var v = new FieldValidator();
        v.Required(input.LedgerName, "ledgerName");
        v.MaxLength(input.LedgerName, 150, "ledgerName");
        v.OneOf(input.CashBankType, ["C", "B", "N"], "cashBankType");
        v.MaxLength(input.BankAccountNo, 30, "bankAccountNo");
        v.Pattern(input.IfscCode, MemberRules.IfscPattern, "ifscCode", "Invalid IFSC code.");
        if (!input.IsGroup && input.ParentLedgerId is null) v.Add("parentLedgerId", "Choose the group this ledger is under.");
        if (input.OpeningBalance is < 0) v.Add("openingBalance", "Enter a positive amount and choose Dr or Cr.");
        if (input.OpeningBalance is > 0) v.OneOf(input.OpeningBalType, ["D", "C"], "openingBalType");
        if (input.OpeningBalance is > 0 && input.OpeningBalType is null) v.Add("openingBalType", "Choose Dr or Cr.");
        v.ThrowIfAny();

        byte natureId;
        string reportHead;
        if (input.ParentLedgerId is { } parentId)
        {
            var parent = await ledgers.GetParentAsync(parentId, selfId, ct);
            if (parent is null || !parent.IsGroup) v.Add("parentLedgerId", "Choose an existing group.");
            else if (parent.CreatesCycle) v.Add("parentLedgerId", "A group cannot be placed under itself or its own sub-group.");
            v.ThrowIfAny();
            (natureId, reportHead) = (parent!.NatureId, parent.ReportHead);
        }
        else
        {
            // Primary group (no parent)
            if (input.NatureId is null) v.Add("natureId", "Choose the account type for a primary group.");
            v.ThrowIfAny();
            var head = await ledgers.NatureReportHeadAsync(input.NatureId!.Value, ct);
            if (head is null) v.Add("natureId", "Unknown account type.");
            v.ThrowIfAny();
            (natureId, reportHead) = (input.NatureId.Value, input.ReportHead is "BS" or "PL" ? input.ReportHead : head!);
        }

        return new LedgerRecord(input.LedgerName!, natureId, input.IsGroup, input.ParentLedgerId, reportHead, input.CashBankType, input.BankAccountNo,
            input.IfscCode, input.IsVisibleInBranch, input.IsDefaultGroup, input.ApplySanction, input.IsActive);
    }
}

/// <summary>ACCOUNT > Ledger Transaction Journal (manual vouchers).</summary>
public sealed class VoucherService(IVoucherRepository vouchers, PostingService posting, IUnitOfWork uow, IUserContext user, IClock clock)
{
    private static readonly string[] Modes = ["CASH", "CHEQUE", "NEFT", "RTGS", "IMPS", "UPI", "TRANSFER"];

    public Task<IReadOnlyList<VoucherListItem>> SearchAsync(DateOnly? from, DateOnly? to, string? search, bool? manualOnly, CancellationToken ct) =>
        vouchers.SearchAsync(user.BranchId, from ?? user.BusinessDate.AddDays(-30), to ?? user.BusinessDate, Text.Clean(search), manualOnly ?? false, ct);

    public Task<VoucherDetail?> GetAsync(long id, CancellationToken ct) => vouchers.GetAsync(user.BranchId, id, ct);

    public Task<long?> NavigateAsync(Navigate direction, string? from, CancellationToken ct) => vouchers.NavigateAsync(user.BranchId, direction, from, ct);

    public Task<IReadOnlyList<CashBankLedger>> CashBankLedgersAsync(CancellationToken ct) => posting.CashBankLedgersAsync(ct);

    public async Task<long> CreateAsync(VoucherInput input, CancellationToken ct)
    {
        var branchId = user.BranchId;
        input.PaymentMode = Text.Clean(input.PaymentMode, upper: true) ?? "CASH";
        input.ChequeNo = Text.Clean(input.ChequeNo, upper: true);
        input.PayeeName = Text.Clean(input.PayeeName, upper: true);
        input.Narration = Text.Clean(input.Narration, upper: true);
        input.SanctionNo = Text.Clean(input.SanctionNo, upper: true);
        if (input.TransferToBranchId == branchId) input.TransferToBranchId = null;
        var date = input.VoucherDate ?? user.BusinessDate;

        var v = new FieldValidator();
        if (input.DebitLedgerId <= 0) v.Add("debitLedgerId", "Choose the ledger to debit.");
        if (input.CreditLedgerId <= 0) v.Add("creditLedgerId", "Choose the ledger to credit.");
        if (input.DebitLedgerId > 0 && input.DebitLedgerId == input.CreditLedgerId) v.Add("creditLedgerId", "Debit and credit ledgers must differ.");
        if (input.Amount <= 0) v.Add("amount", "Enter an amount greater than zero.");
        if (decimal.Round(input.Amount, 2) != input.Amount) v.Add("amount", "Use at most two decimals.");
        v.OneOf(input.PaymentMode, Modes, "paymentMode");
        if (input.PaymentMode == "CHEQUE" && input.ChequeNo is null) v.Add("chequeNo", "Cheque number is required.");
        if (date > clock.Today) v.Add("voucherDate", "Cannot be in the future.");
        v.Required(input.Narration, "narration");
        v.MaxLength(input.Narration, 500, "narration");
        v.MaxLength(input.PayeeName, 150, "payeeName");
        v.MaxLength(input.ChequeNo, 30, "chequeNo");
        v.MaxLength(input.SanctionNo, 30, "sanctionNo");
        v.ThrowIfAny();

        var ledgers = (await vouchers.GetLedgersAsync(input.DebitLedgerId, input.CreditLedgerId, ct)).ToDictionary(l => l.LedgerId);
        foreach (var (field, id) in new[] { ("debitLedgerId", input.DebitLedgerId), ("creditLedgerId", input.CreditLedgerId) })
        {
            if (!ledgers.TryGetValue(id, out var l)) v.Add(field, "Ledger not found.");
            else if (l.IsGroup) v.Add(field, "Choose a ledger, not a group.");
            else if (!l.IsActive) v.Add(field, "Ledger is inactive.");
        }
        v.ThrowIfAny();
        var debit = ledgers[input.DebitLedgerId];
        var credit = ledgers[input.CreditLedgerId];
        if ((debit.ApplySanction || credit.ApplySanction) && input.SanctionNo is null) v.Add("sanctionNo", "A sanction number is required for this ledger.");
        if (input.TransferToBranchId is { } target && !await vouchers.IsActiveBranchAsync(target, ct)) v.Add("transferToBranchId", "Branch not found.");
        v.ThrowIfAny();

        var type = Journal.ManualVoucherType(debit.CashBankType != "N", credit.CashBankType != "N", input.TransferToBranchId is not null);

        await using var tx = await uow.BeginAsync(ct);
        List<PostingLine> lines;
        if (input.TransferToBranchId is { } toBranch)
        {
            // This branch: Dr INTER BRANCH, Cr credit ledger.  Target branch: Dr debit ledger, Cr INTER BRANCH.
            var interBranch = (await posting.LedgerMapAsync(ct))["INTER_BRANCH"];
            await posting.EnsureDayOpenAsync(toBranch, date, ct);
            lines =
            [
                new PostingLine(interBranch, branchId, input.Amount, 0, input.Narration),
                new PostingLine(input.CreditLedgerId, branchId, 0, input.Amount, input.Narration),
                new PostingLine(input.DebitLedgerId, toBranch, input.Amount, 0, input.Narration),
                new PostingLine(interBranch, toBranch, 0, input.Amount, input.Narration)
            ];
        }
        else
        {
            lines =
            [
                new PostingLine(input.DebitLedgerId, branchId, input.Amount, 0, input.Narration),
                new PostingLine(input.CreditLedgerId, branchId, 0, input.Amount, input.Narration)
            ];
        }

        var (voucherId, _) = await posting.PostAsync(new VoucherHeader
        {
            Date = date,
            BranchId = branchId,
            VoucherType = type,
            PaymentMode = input.PaymentMode,
            ChequeNo = input.ChequeNo,
            ChequeDate = input.ChequeNo is null ? null : input.ChequeDate ?? date,
            PayeeName = input.PayeeName,
            Narration = input.Narration,
            UserId = user.UserId
        }, lines, ct);

        await vouchers.SetTransferInfoAsync(voucherId, input.TransferToBranchId, input.SanctionNo, ct);
        await tx.CommitAsync(ct);
        return voucherId;
    }

    /// <summary>Only manual vouchers are cancelled here; loan/recovery vouchers are reversed from their own screens.</summary>
    public async Task CancelAsync(long id, CancellationToken ct)
    {
        await using var tx = await uow.BeginAsync(ct);
        var info = await vouchers.LockForCancelAsync(user.BranchId, id, ct) ?? throw new DomainException("Voucher not found in this branch.", 404);
        if (info.IsCancelled) throw new DomainException("Voucher is already cancelled.", 409);
        if (info.SourceModule is not null)
            throw new DomainException($"This voucher was posted by {info.SourceModule}; reverse it from that screen.", 409);
        if (info.TransferToBranchId is { } other) await posting.EnsureDayOpenAsync(other, info.VoucherDate, ct);
        await posting.CancelAsync(id, user.UserId, ct);
        await tx.CommitAsync(ct);
    }
}

/// <summary>ACCOUNT reports: cash book, trial balance, P&amp;L, balance sheet, ledger statement.</summary>
public sealed class AccountReportService(IAccountReports reports, BranchAccessPolicy branches, IUserContext user)
{
    public async Task<CashBook> CashBookAsync(int? branchId, DateOnly? from, DateOnly? to, int? cashLedgerId, int? groupLedgerId, string? mode, CancellationToken ct)
    {
        var branch = await branches.SingleBranchAsync(branchId, ct);
        var m = mode?.ToUpperInvariant() is "DETAIL" or "LEDGER" ? mode.ToUpperInvariant() : "SUMMARY";
        return await reports.CashBookAsync(branch, from ?? user.BusinessDate, to ?? user.BusinessDate, cashLedgerId, groupLedgerId, m, ct);
    }

    public async Task<IReadOnlyList<TrialBalanceRow>> TrialBalanceAsync(int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        await reports.TrialBalanceAsync(await branches.AccountReportBranchAsync(branchId, ct),
            from ?? Journal.FinancialYearStart(user.BusinessDate), to ?? user.BusinessDate, ct);

    public async Task<ProfitLoss> ProfitLossAsync(int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        await reports.ProfitLossAsync(await branches.AccountReportBranchAsync(branchId, ct),
            from ?? Journal.FinancialYearStart(user.BusinessDate), to ?? user.BusinessDate, ct);

    public async Task<IReadOnlyList<StatementRow>> BalanceSheetAsync(int? branchId, DateOnly? to, CancellationToken ct) =>
        await reports.BalanceSheetAsync(await branches.AccountReportBranchAsync(branchId, ct), to ?? user.BusinessDate, ct);

    public async Task<LedgerStatement> LedgerStatementAsync(int ledgerId, int? branchId, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        await reports.LedgerStatementAsync(await branches.AccountReportBranchAsync(branchId, ct), ledgerId,
            from ?? user.BusinessDate.AddDays(-30), to ?? user.BusinessDate, ct);
}
