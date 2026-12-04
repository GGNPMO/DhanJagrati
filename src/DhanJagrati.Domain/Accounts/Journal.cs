using DhanJagrati.Domain.Common;

namespace DhanJagrati.Domain.Accounts;

/// <summary>One debit or credit line of a voucher.</summary>
public sealed record PostingLine(int LedgerId, int BranchId, decimal Debit, decimal Credit, string? Narration = null);

/// <summary>Double-entry rules shared by every module that posts a voucher.</summary>
public static class Journal
{
    /// <summary>
    /// Rounds to paise, drops empty lines and checks the entry: at least two lines, each a positive
    /// debit or credit, and debits equal credits within every branch.
    /// </summary>
    public static IReadOnlyList<PostingLine> Prepare(IEnumerable<PostingLine> lines)
    {
        var posted = lines
            .Select(l => l with { Debit = Math.Round(l.Debit, 2), Credit = Math.Round(l.Credit, 2) })
            .Where(l => l.Debit != 0 || l.Credit != 0)
            .ToList();

        if (posted.Count < 2) throw new DomainException("A voucher needs at least one debit and one credit line.", 500);
        foreach (var l in posted)
            if (l.Debit < 0 || l.Credit < 0 || (l.Debit > 0 && l.Credit > 0))
                throw new DomainException("Each voucher line must be a positive debit or credit.", 500);
        foreach (var branch in posted.GroupBy(l => l.BranchId))
            if (branch.Sum(l => l.Debit) != branch.Sum(l => l.Credit))
                throw new DomainException("Voucher does not balance (debits must equal credits for each branch).", 500);
        return posted;
    }

    /// <summary>Voucher type of a manual two-ledger entry, from which side touches cash / bank.</summary>
    public static string ManualVoucherType(bool debitIsCashBank, bool creditIsCashBank, bool branchTransfer) =>
        branchTransfer ? "BRANCH_TRANSFER"
        : debitIsCashBank && creditIsCashBank ? "CONTRA"
        : creditIsCashBank ? "PAYMENT"
        : debitIsCashBank ? "RECEIPT"
        : "JOURNAL";

    /// <summary>Indian financial year starts on 1 April.</summary>
    public static DateOnly FinancialYearStart(DateOnly d) => new(d.Month >= 4 ? d.Year : d.Year - 1, 4, 1);
}
