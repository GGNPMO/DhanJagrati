using DhanJagrati.Application.Members;
using DhanJagrati.Domain.Members;

namespace DhanJagrati.Application.Loans;

/// <summary>LOAN MASTER > Loan Application. EMI terms are always recomputed from the plan on save.</summary>
public sealed class LoanService(
    ILoanRepository loans, LoanTermsCalculator terms, IFileStore files, IUnitOfWork uow, INumberSeries numbers, IUserContext user, IClock clock)
{
    private static readonly string[] DisbursementModes = ["CASH", "CHEQUE", "NEFT", "RTGS", "IMPS"];

    public Task<IReadOnlyList<LoanListItem>> SearchAsync(string? search, string? status, CancellationToken ct) =>
        loans.SearchAsync(user.BranchId, Text.Clean(search), Text.Clean(status, upper: true), ct);

    public Task<LoanDetail?> GetAsync(int id, CancellationToken ct) => loans.GetAsync(user.BranchId, id, ct);

    public Task<int?> NavigateAsync(Navigate direction, string? from, CancellationToken ct) => loans.NavigateAsync(user.BranchId, direction, from, ct);

    public Task<IReadOnlyList<ScheduleRow>> ScheduleAsync(int id, CancellationToken ct) => loans.ScheduleAsync(user.BranchId, id, ct);

    public Task<LoanTerms> CalculateAsync(LoanTermsRequest request, CancellationToken ct)
    {
        if (request.Amount <= 0)
            throw new ValidationFailedException(new Dictionary<string, string[]> { ["loanAmount"] = ["Enter the loan amount."] });
        return terms.ComputeAsync(request, user.BusinessDate, ct);
    }

    public async Task<int> CreateAsync(LoanInput input, CancellationToken ct)
    {
        Normalize(input);
        input.ApplicationDate ??= user.BusinessDate;
        var refs = await ValidateAsync(input, ct);
        var record = await BuildRecordAsync(input, refs, ct);

        await using var tx = await uow.BeginAsync(ct);
        var loanNo = await numbers.NextAsync("LOAN", user.BranchId, ct);
        var id = await loans.InsertAsync(loanNo, user.BranchId, user.UserId, record, ct);
        await loans.ReplaceChildrenAsync(id, input.Guarantors, input.Collaterals, ct);
        await loans.AddStatusHistoryAsync(id, "CREATE", null, "PENDING", input.ApplicationDate.Value, null, user.UserId, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    /// <summary>Only pending applications can be edited.</summary>
    public async Task<bool> UpdateAsync(int id, LoanInput input, CancellationToken ct)
    {
        Normalize(input);
        var current = await loans.GetStatusAsync(user.BranchId, id, forUpdate: false, ct);
        if (current is null) return false;
        if (current != "PENDING") throw new DomainException($"Only pending applications can be changed (this loan is {current}).", 409);
        if (input.ApplicationDate is null) throw new ValidationFailedException(new Dictionary<string, string[]> { ["applicationDate"] = ["Required."] });

        var refs = await ValidateAsync(input, ct);
        var record = await BuildRecordAsync(input, refs, ct);

        var previousImages = await loans.GuarantorImagePathsAsync(id, ct);
        await using var tx = await uow.BeginAsync(ct);
        if (!await loans.UpdatePendingAsync(user.BranchId, user.UserId, id, record, ct))
            throw new DomainException("The application was approved or changed by someone else. Reload it.", 409);
        await loans.ReplaceChildrenAsync(id, input.Guarantors, input.Collaterals, ct);
        await tx.CommitAsync(ct);
        DeleteFiles(previousImages.Except(input.Guarantors.SelectMany(g => new[] { g.PhotoPath, g.SignaturePath }).OfType<string>()));
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        await using var tx = await uow.BeginAsync(ct);
        var status = await loans.GetStatusAsync(user.BranchId, id, forUpdate: true, ct);
        if (status is null) return false;
        if (status is not ("PENDING" or "REJECTED"))
            throw new DomainException("Approved loans cannot be deleted. Dis-approve it first if no EMI has been received.", 409);
        var images = await loans.GuarantorImagePathsAsync(id, ct);
        await loans.DeleteAsync(id, ct);
        await tx.CommitAsync(ct);
        DeleteFiles(images);
        return true;
    }

    /// <summary>Stores a guarantor photo / signature; the returned path is saved with the guarantor.</summary>
    public async Task<UploadedImage> UploadGuarantorImageAsync(MemberImage kind, Stream content, long length, CancellationToken ct) =>
        new(await files.SaveImageAsync(content, length, GuarantorImages.Folder, GuarantorImages.Prefix(kind), ct));

    /// <summary>A saved guarantor image of a loan in the user's branch.</summary>
    public async Task<StoredFile?> OpenGuarantorImageAsync(int loanId, string path, CancellationToken ct) =>
        GuarantorImages.IsValid(path, MemberImage.Photo) || GuarantorImages.IsValid(path, MemberImage.Signature)
            ? await loans.IsGuarantorImageAsync(user.BranchId, loanId, path, ct) ? files.Open(path) : null
            : null;

    private void DeleteFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths) files.Delete(path);
    }

    private async Task<LoanRecord> BuildRecordAsync(LoanInput i, LoanReferences refs, CancellationToken ct)
    {
        var t = await terms.ComputeAsync(new LoanTermsRequest
        {
            PlanId = i.PlanId,
            Amount = i.LoanAmount,
            Gender = refs.Gender,
            Rate = i.InterestRate,
            Emi = i.EmiAmount,
            EmiStartDate = i.EmiStartDate
        }, i.ApplicationDate!.Value, ct);

        var fee = i.ProcessingFee ?? t.ProcessingFee;
        var net = i.LoanAmount - fee - i.GstAmount - i.ShareAmount - i.InsuranceAmount;
        return new LoanRecord
        {
            ApplicationDate = i.ApplicationDate,
            MemberId = refs.MemberId,
            PlanId = i.PlanId,
            EmiMode = t.EmiMode,
            LoanAmount = i.LoanAmount,
            InterestRate = t.Rate,
            TenureYears = (short)(t.TenureMonths / 12),
            TenureMonths = (short)(t.TenureMonths % 12),
            NoOfInstallments = (short)t.Installments,
            EmiAmount = t.Emi,
            NoOfUnits = i.NoOfUnits,
            EmiStartDate = t.FirstDueDate,
            DisbursementMode = i.DisbursementMode,
            ChequeNo = i.ChequeNo,
            ChequeAmount = i.DisbursementMode == "CASH" ? null : net,
            DisbursementLedgerId = i.DisbursementLedgerId,
            Remark = i.Remark,
            EmployeeId = refs.EmployeeId,
            GroupId = i.GroupId,
            ProcessingFeePct = i.ProcessingFeePct ?? t.ProcessingFeePct,
            ProcessingFee = fee,
            GstAmount = i.GstAmount,
            ShareAmount = i.ShareAmount,
            InsuranceAmount = i.InsuranceAmount,
            SavingAccountNo = i.SavingAccountNo,
            IsSavingTransfer = false,
            EmiCalcMethod = t.Method,
            EmiFactor = t.Factor,
            IsEmiOverridden = t.IsEmiOverridden
        };
    }

    private static void Normalize(LoanInput i)
    {
        i.MemberNo = Text.Clean(i.MemberNo, upper: true);
        i.EmployeeCode = Text.Clean(i.EmployeeCode, upper: true);
        i.DisbursementMode = Text.Clean(i.DisbursementMode, upper: true) ?? "CASH";
        i.ChequeNo = Text.Clean(i.ChequeNo, upper: true);
        i.Remark = Text.Clean(i.Remark);
        i.SavingAccountNo = Text.Clean(i.SavingAccountNo, upper: true);
        if (i.NoOfUnits <= 0) i.NoOfUnits = 1;
        foreach (var g in i.Guarantors)
        {
            g.MemberNo = Text.Clean(g.MemberNo, upper: true);
            g.GuarantorName = Text.Clean(g.GuarantorName, upper: true);
            g.GuardianName = Text.Clean(g.GuardianName, upper: true);
            g.AddressLine = Text.Clean(g.AddressLine, upper: true);
            g.MobileNo = Text.Clean(g.MobileNo);
            g.IdProofNo = Text.Clean(g.IdProofNo, upper: true);
            g.PhotoPath = Text.Clean(g.PhotoPath);
            g.SignaturePath = Text.Clean(g.SignaturePath);
        }
        foreach (var x in i.Collaterals) x.DepositAccountNo = Text.Clean(x.DepositAccountNo, upper: true);
    }

    private async Task<LoanReferences> ValidateAsync(LoanInput i, CancellationToken ct)
    {
        var v = new FieldValidator();
        v.Required(i.MemberNo, "memberNo");
        v.Required(i.EmployeeCode, "employeeCode");
        if (i.PlanId <= 0) v.Add("planId", "Required.");
        if (i.LoanAmount <= 0) v.Add("loanAmount", "Enter the loan amount.");
        if (i.InterestRate is < 0 or > 100) v.Add("interestRate", "Rate must be between 0 and 100.");
        v.OneOf(i.DisbursementMode, DisbursementModes, "disbursementMode");
        if (i.DisbursementMode is "CHEQUE" && i.ChequeNo is null) v.Add("chequeNo", "Cheque number is required.");
        v.MaxLength(i.ChequeNo, 30, "chequeNo");
        v.MaxLength(i.Remark, 500, "remark");
        v.MaxLength(i.SavingAccountNo, 30, "savingAccountNo");
        if (i.ApplicationDate > clock.Today) v.Add("applicationDate", "Cannot be in the future.");
        if (i.EmiStartDate is { } start && i.ApplicationDate is { } app && start <= app) v.Add("emiStartDate", "First EMI must be after the application date.");
        if (i.ProcessingFeePct is < 0 or > 100) v.Add("processingFeePct", "Must be between 0 and 100.");
        var fee = i.ProcessingFee ?? 0;
        if (fee < 0 || i.GstAmount < 0 || i.ShareAmount < 0 || i.InsuranceAmount < 0) v.Add("processingFee", "Deductions cannot be negative.");
        else if (fee + i.GstAmount + i.ShareAmount + i.InsuranceAmount >= i.LoanAmount && i.LoanAmount > 0)
            v.Add("processingFee", "Deductions must be less than the loan amount.");

        for (var k = 0; k < i.Guarantors.Count; k++)
        {
            v.Required(i.Guarantors[k].GuarantorName, $"guarantors[{k}].guarantorName");
            v.Pattern(i.Guarantors[k].MobileNo, MemberRules.MobilePattern, $"guarantors[{k}].mobileNo", "Enter a 10-digit mobile number.");
            if (!GuarantorImages.IsValid(i.Guarantors[k].PhotoPath, MemberImage.Photo)) v.Add($"guarantors[{k}].photoPath", "Upload the photo again.");
            if (!GuarantorImages.IsValid(i.Guarantors[k].SignaturePath, MemberImage.Signature)) v.Add($"guarantors[{k}].signaturePath", "Upload the signature again.");
        }
        for (var k = 0; k < i.Collaterals.Count; k++)
        {
            v.Required(i.Collaterals[k].DepositAccountNo, $"collaterals[{k}].depositAccountNo");
            if (i.Collaterals[k].DepositAmount <= 0) v.Add($"collaterals[{k}].depositAmount", "Enter the deposit amount.");
        }
        v.ThrowIfAny();

        var guarantorNos = i.Guarantors.Select(g => g.MemberNo).OfType<string>().Distinct().ToList();
        var refs = await loans.ResolveReferencesAsync(user.BranchId, i, guarantorNos, ct);

        if (refs.MemberId is null) v.Add("memberNo", "Member not found in this branch.");
        else if (!refs.MemberActive) v.Add("memberNo", "Member is inactive.");
        if (refs.EmployeeId is null) v.Add("employeeCode", "Employee code not found.");
        else if (!refs.EmployeeActive) v.Add("employeeCode", "Employee is inactive.");
        if (!refs.PlanActive) v.Add("planId", "Select an active loan plan.");
        if (refs.GroupOk == 0) v.Add("groupId", "Group does not belong to this branch.");
        if (refs.LedgerOk == 0) v.Add("disbursementLedgerId", "Select a cash or bank ledger.");
        var found = refs.GuarantorMemberNos.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        for (var k = 0; k < i.Guarantors.Count; k++)
        {
            if (i.Guarantors[k].MemberNo is { } no && !found.Contains(no)) v.Add($"guarantors[{k}].memberNo", "Member not found.");
            if (i.Guarantors[k].MemberNo == i.MemberNo && i.MemberNo is not null) v.Add($"guarantors[{k}].memberNo", "The borrower cannot be a guarantor.");
        }
        v.ThrowIfAny();
        return refs;
    }
}
