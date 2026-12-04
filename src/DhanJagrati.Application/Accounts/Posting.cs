using DhanJagrati.Domain.Accounts;

namespace DhanJagrati.Application.Accounts;

public sealed class VoucherHeader
{
    public required DateOnly Date { get; init; }
    public required int BranchId { get; init; }
    public required string VoucherType { get; init; }
    public required string PaymentMode { get; init; }
    public string? ChequeNo { get; init; }
    public DateOnly? ChequeDate { get; init; }
    public string? PayeeName { get; init; }
    public string? Narration { get; init; }
    public string? SourceModule { get; init; }
    public long? SourceId { get; init; }
    public required int UserId { get; init; }
}

public sealed record CashBankLedger(int LedgerId, string LedgerName, string CashBankType);

public sealed record OpenVoucher(int BranchId, DateOnly VoucherDate);

/// <summary>acc.LedgerMapping key -> ledger (CASH, LOAN_PORTFOLIO, PROCESSING_FEE ...).</summary>
public sealed class LedgerMap(IReadOnlyDictionary<string, int> map)
{
    public int this[string key] =>
        map.TryGetValue(key, out var id) ? id : throw new DomainException($"Ledger mapping '{key}' is not configured.", 500);
}

/// <summary>Persistence port for vouchers and the ledger mapping.</summary>
public interface IPostingRepository
{
    Task<IReadOnlyDictionary<string, int>> LedgerMappingsAsync(CancellationToken ct);
    Task<bool> IsDayClosedAsync(int branchId, DateOnly date, CancellationToken ct);
    Task<long> InsertVoucherAsync(string voucherNo, VoucherHeader header, decimal amount, IReadOnlyList<PostingLine> lines, CancellationToken ct);
    /// <summary>Branch and date of a voucher that is not cancelled yet.</summary>
    Task<OpenVoucher?> FindOpenVoucherAsync(long voucherId, CancellationToken ct);
    Task MarkCancelledAsync(long voucherId, int userId, CancellationToken ct);
    Task<IReadOnlyList<CashBankLedger>> CashBankLedgersAsync(CancellationToken ct);
    Task<bool> IsActiveCashBankLedgerAsync(int ledgerId, CancellationToken ct);
}

/// <summary>
/// Double-entry posting used by every module (loans, recovery, savings, journal). Runs inside the
/// caller's unit of work so the business rows and the voucher commit together.
/// </summary>
public sealed class PostingService(IPostingRepository vouchers, INumberSeries numbers)
{
    public async Task<LedgerMap> LedgerMapAsync(CancellationToken ct) => new(await vouchers.LedgerMappingsAsync(ct));

    /// <summary>Rejects postings on a date closed with "Date Closing by User".</summary>
    public async Task EnsureDayOpenAsync(int branchId, DateOnly date, CancellationToken ct)
    {
        if (await vouchers.IsDayClosedAsync(branchId, date, ct))
            throw new DomainException($"{date:dd-MMM-yyyy} is closed for this branch; no entries can be posted.", 409);
    }

    public async Task<(long VoucherId, string VoucherNo)> PostAsync(VoucherHeader header, IEnumerable<PostingLine> lines, CancellationToken ct)
    {
        var posted = Journal.Prepare(lines);
        await EnsureDayOpenAsync(header.BranchId, header.Date, ct);
        var voucherNo = await numbers.NextAsync("VOUCHER", 0, ct);
        var id = await vouchers.InsertVoucherAsync(voucherNo, header, posted.Sum(l => l.Debit), posted, ct);
        return (id, voucherNo);
    }

    /// <summary>Cancels a voucher (no-op if already cancelled); its date must still be open.</summary>
    public async Task CancelAsync(long voucherId, int userId, CancellationToken ct)
    {
        if (await vouchers.FindOpenVoucherAsync(voucherId, ct) is not { } voucher) return;
        await EnsureDayOpenAsync(voucher.BranchId, voucher.VoucherDate, ct);
        await vouchers.MarkCancelledAsync(voucherId, userId, ct);
    }

    public Task<IReadOnlyList<CashBankLedger>> CashBankLedgersAsync(CancellationToken ct) => vouchers.CashBankLedgersAsync(ct);

    public Task<bool> IsActiveCashBankLedgerAsync(int ledgerId, CancellationToken ct) => vouchers.IsActiveCashBankLedgerAsync(ledgerId, ct);
}
