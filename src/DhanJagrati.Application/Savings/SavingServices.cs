using DhanJagrati.Application.Accounts;
using DhanJagrati.Application.Admin;
using DhanJagrati.Domain.Accounts;

namespace DhanJagrati.Application.Savings;

/// <summary>
/// Moves a saving balance and records the transaction. Shared with loan recovery and settlement,
/// always inside the caller's unit of work.
/// </summary>
public sealed class SavingTransactionPoster(ISavingRepository accounts, INumberSeries numbers)
{
    public async Task<SavingTxnResult> PostAsync(int accountId, int branchId, DateOnly date, char direction, decimal amount, string txnType,
        string paymentMode, string? chequeNo, string? narration, string? sourceModule, long? sourceId, long? voucherId, int userId, CancellationToken ct)
    {
        var balance = await accounts.TryMoveBalanceAsync(accountId, direction == 'C' ? amount : -amount, txnType, userId, ct);
        if (balance is null)
        {
            var state = await accounts.GetStateAsync(accountId, ct);
            throw state is null || state.Status != "ACTIVE"
                ? new DomainException($"Saving account is {state?.Status ?? "missing"}.", 409)
                : new DomainException($"Insufficient balance: available {state.CurrentBalance - state.MinBalance:0.00} (minimum balance {state.MinBalance:0.00}).", 409);
        }

        var txnNo = await numbers.NextAsync("SAVING_TXN", 0, ct);
        var txnId = await accounts.InsertTxnAsync(new SavingTxnRecord(txnNo, accountId, date, branchId, txnType, direction, amount, balance.Value,
            paymentMode, chequeNo, narration, sourceModule, sourceId, voucherId, userId), ct);
        return new SavingTxnResult(txnId, txnNo, balance.Value);
    }

    /// <summary>Credits back a debit made by recovery / settlement and marks the original as reversed.</summary>
    public async Task ReverseAsync(long txnId, int branchId, DateOnly date, decimal amount, string narration, string sourceModule, long sourceId,
        int userId, CancellationToken ct)
    {
        var accountId = await accounts.AccountOfTxnAsync(txnId, ct);
        await PostAsync(accountId, branchId, date, 'C', amount, "REVERSAL", "SYSTEM", null, narration, sourceModule, sourceId, null, userId, ct);
        await accounts.MarkTxnReversedAsync(txnId, ct);
    }
}

/// <summary>SAVING module: accounts, deposits / withdrawals, statement. Each money movement posts a voucher.</summary>
public sealed class SavingService(
    ISavingRepository accounts, SavingTransactionPoster poster, PostingService posting, IAdminRepository admin,
    IUnitOfWork uow, INumberSeries numbers, IUserContext user, IClock clock)
{
    private static readonly string[] CashModes = ["CASH", "CHEQUE", "NEFT", "RTGS", "IMPS", "UPI"];

    /// <summary>Saving screens answer only while MODULE.SAVING.ENABLED = true.</summary>
    public async Task<bool> IsEnabledAsync(CancellationToken ct) =>
        (await admin.GetSettingsAsync(ct)).FirstOrDefault(s => s.SettingKey == "MODULE.SAVING.ENABLED")?.SettingValue == "true";

    public Task<IReadOnlyList<SavingProductRow>> ProductsAsync(CancellationToken ct) => accounts.ProductsAsync(ct);

    public Task<IReadOnlyList<SavingListItem>> SearchAsync(string? search, string? memberNo, CancellationToken ct) =>
        accounts.SearchAsync(user.BranchId, Text.Clean(search), Text.Clean(memberNo, upper: true), ct);

    public Task<SavingAccountDetail?> GetAsync(int id, CancellationToken ct) => accounts.GetAsync(user.BranchId, id, ct);

    public Task<SavingAccountDetail?> FindByNumberAsync(string accountNo, CancellationToken ct) =>
        accounts.FindByNumberAsync(user.BranchId, Text.Clean(accountNo, upper: true) ?? "", ct);

    public async Task<int> OpenAsync(SavingAccountInput input, CancellationToken ct)
    {
        input.OpenDate ??= user.BusinessDate;
        input.MemberNo = Text.Clean(input.MemberNo, upper: true);
        input.JointMemberNo = Text.Clean(input.JointMemberNo, upper: true);
        input.EmployeeCode = Text.Clean(input.EmployeeCode, upper: true);
        input.NomineeName = Text.Clean(input.NomineeName, upper: true);
        input.PaymentMode = Text.Clean(input.PaymentMode, upper: true) ?? "CASH";
        input.ChequeNo = Text.Clean(input.ChequeNo, upper: true);

        var v = new FieldValidator();
        v.Required(input.MemberNo, "memberNo");
        if (input.ProductId <= 0) v.Add("productId", "Required.");
        if (input.OpeningDeposit < 0) v.Add("openingDeposit", "Cannot be negative.");
        if (input.OpenDate > user.BusinessDate) v.Add("openDate", "Cannot be in the future.");
        v.OneOf(input.PaymentMode, CashModes, "paymentMode");
        v.MaxLength(input.NomineeName, 100, "nomineeName");
        v.ThrowIfAny();

        var refs = await accounts.ResolveOpenRefsAsync(user.BranchId, input, ct);
        if (refs.MemberId is null) v.Add("memberNo", "Active member not found in this branch.");
        if (input.JointMemberNo is not null && refs.JointMemberId is null) v.Add("jointMemberNo", "Member not found.");
        if (input.EmployeeCode is not null && refs.EmployeeId is null) v.Add("employeeCode", "Active employee not found.");
        if (refs.ProductActive != true) v.Add("productId", "Select an active product.");
        else if (input.OpeningDeposit < refs.MinOpeningDeposit) v.Add("openingDeposit", $"Minimum opening deposit is {refs.MinOpeningDeposit:0.00}.");
        v.ThrowIfAny();

        var openDate = input.OpenDate.Value;
        await using var tx = await uow.BeginAsync(ct);
        var accountNo = await numbers.NextAsync("SAVING_ACCOUNT", user.BranchId, ct);
        var accountId = await accounts.InsertAccountAsync(accountNo, user.BranchId, refs, input, openDate, user.UserId, ct);
        if (input.OpeningDeposit > 0)
            await CashTransactionAsync(accountId, accountNo, refs.DepositLedgerId!.Value, "OPENING", 'C', input.OpeningDeposit, openDate,
                input.PaymentMode, input.LedgerId, input.ChequeNo, "ACCOUNT OPENING DEPOSIT", ct);
        await tx.CommitAsync(ct);
        return accountId;
    }

    public async Task<SavingTxnResult> TransactAsync(int accountId, SavingTxnInput input, CancellationToken ct)
    {
        input.TxnType = Text.Clean(input.TxnType, upper: true);
        input.PaymentMode = Text.Clean(input.PaymentMode, upper: true) ?? "CASH";
        input.ChequeNo = Text.Clean(input.ChequeNo, upper: true);
        input.Narration = Text.Clean(input.Narration, upper: true);
        var date = input.TxnDate ?? user.BusinessDate;

        var v = new FieldValidator();
        v.OneOf(input.TxnType, ["DEPOSIT", "WITHDRAWAL"], "txnType");
        v.Required(input.TxnType, "txnType");
        if (input.Amount <= 0) v.Add("amount", "Enter an amount greater than zero.");
        v.OneOf(input.PaymentMode, CashModes, "paymentMode");
        if (date > clock.Today) v.Add("txnDate", "Cannot be in the future.");
        v.MaxLength(input.Narration, 300, "narration");
        v.ThrowIfAny();

        await using var tx = await uow.BeginAsync(ct);
        var account = await accounts.GetAsync(user.BranchId, accountId, ct) ?? throw new DomainException("Account not found in this branch.", 404);
        if (input.TxnType == "WITHDRAWAL" && !account.AllowWithdrawal) throw new DomainException("This product does not allow withdrawals.", 409);
        if (date < account.OpenDate) throw new DomainException("Date is before the account opening date.", 400);
        var depositLedger = await accounts.DepositLedgerOfProductAsync(account.ProductId, ct);

        var result = await CashTransactionAsync(accountId, account.AccountNo, depositLedger, input.TxnType!, input.TxnType == "DEPOSIT" ? 'C' : 'D',
            input.Amount, date, input.PaymentMode, input.LedgerId, input.ChequeNo, input.Narration, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task CloseAsync(int accountId, DateOnly? date, CancellationToken ct)
    {
        if (!await accounts.CloseAsync(user.BranchId, accountId, date ?? user.BusinessDate, user.UserId, ct))
            throw new DomainException("Only an open account with zero balance can be closed. Withdraw the balance first.", 409);
    }

    public async Task<SavingStatement> StatementAsync(int accountId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (!await accounts.ExistsInBranchAsync(user.BranchId, accountId, ct)) throw new DomainException("Account not found in this branch.", 404);
        return await accounts.StatementAsync(accountId, from ?? user.BusinessDate.AddMonths(-3), to ?? user.BusinessDate, ct);
    }

    /// <summary>Deposit / withdrawal against cash or bank: voucher + saving transaction.</summary>
    private async Task<SavingTxnResult> CashTransactionAsync(int accountId, string accountNo, int depositLedgerId, string txnType, char direction,
        decimal amount, DateOnly date, string paymentMode, int? ledgerId, string? chequeNo, string? narration, CancellationToken ct)
    {
        var map = await posting.LedgerMapAsync(ct);
        var cashLedger = ledgerId ?? map["CASH"];
        var text = narration ?? $"{txnType} {accountNo}";
        var branchId = user.BranchId;
        var (voucherId, _) = await posting.PostAsync(new VoucherHeader
        {
            Date = date,
            BranchId = branchId,
            VoucherType = direction == 'C' ? "SAVING_DEPOSIT" : "SAVING_WITHDRAWAL",
            PaymentMode = paymentMode,
            ChequeNo = chequeNo,
            ChequeDate = chequeNo is null ? null : date,
            Narration = text,
            SourceModule = "SAVING",
            SourceId = accountId,
            UserId = user.UserId
        },
        direction == 'C'
            ? [new PostingLine(cashLedger, branchId, amount, 0, text), new PostingLine(depositLedgerId, branchId, 0, amount, text)]
            : [new PostingLine(depositLedgerId, branchId, amount, 0, text), new PostingLine(cashLedger, branchId, 0, amount, text)], ct);

        return await poster.PostAsync(accountId, branchId, date, direction, amount, txnType, paymentMode, chequeNo, text, "SAVING", accountId,
            voucherId, user.UserId, ct);
    }
}
