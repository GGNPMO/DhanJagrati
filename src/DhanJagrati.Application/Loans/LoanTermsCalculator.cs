using DhanJagrati.Application.Admin;
using DhanJagrati.Domain.Loans;

namespace DhanJagrati.Application.Loans;

/// <summary>
/// Applies a loan plan's configurable EMI rules (see patch 001) to an amount. Used by the
/// application screen's calculator and again on save, so the stored EMI always follows the rules.
/// </summary>
public sealed class LoanTermsCalculator(IAdminRepository admin)
{
    public async Task<LoanTerms> ComputeAsync(LoanTermsRequest r, DateOnly onDate, CancellationToken ct)
    {
        var plan = await admin.GetPlanEmiConfigAsync(r.PlanId, onDate, ct)
                   ?? throw Invalid("planId", "Loan plan not found.");
        var settings = await admin.GetSettingsAsync(ct);
        var overrideSetting = settings.FirstOrDefault(s => s.SettingKey == "LOAN.EMI.ALLOW_OVERRIDE")?.SettingValue != "false";

        var rate = r.Rate ?? (r.Gender == "F" ? plan.RateFemale : plan.RateMale)
            ?? throw Invalid("interestRate", $"No interest rate is set for {plan.PlanCode} on {onDate:dd-MMM-yyyy}; enter one.");

        var method = EmiCodes.ParseMethod(plan.EmiCalcMethod);
        var config = Config(plan);
        var frequency = EmiCodes.ParseFrequency(plan.EmiMode);

        decimal calculated;
        try
        {
            calculated = EmiCalculator.Calculate(config,
                new EmiRequest(r.Amount, rate, plan.TenureMonths, plan.NoOfInstallments, frequency, method == EmiCalcMethod.Manual ? r.Emi : null)).Emi;
        }
        catch (EmiCalculationException ex)
        {
            throw Invalid(method == EmiCalcMethod.Manual ? "emiAmount" : "loanAmount", ex.Message);
        }

        var emi = calculated;
        var overridden = false;
        if (method != EmiCalcMethod.Manual && r.Emi is { } typed && typed != calculated)
        {
            if (!plan.AllowEmiOverride || !overrideSetting)
                throw Invalid("emiAmount", $"EMI is fixed by plan {plan.PlanCode} ({calculated:0.00}).");
            emi = typed;
            overridden = true;
        }
        if (emi * plan.NoOfInstallments < r.Amount)
            throw Invalid("emiAmount", "Total of all EMIs is less than the loan amount.");

        var firstDue = r.EmiStartDate ?? EmiScheduleBuilder.DueDate(onDate, frequency, 2);
        var schedule = EmiScheduleBuilder.Build(r.Amount, emi, plan.NoOfInstallments, config.Split, frequency, firstDue);

        return new LoanTerms
        {
            PlanId = plan.PlanId,
            PlanCode = plan.PlanCode,
            EmiMode = plan.EmiMode,
            Method = plan.EmiCalcMethod,
            Factor = plan.EmiFactor,
            Rate = rate,
            CalculatedEmi = calculated,
            Emi = emi,
            IsEmiOverridden = overridden,
            Installments = plan.NoOfInstallments,
            TenureMonths = plan.TenureMonths,
            TotalRepayable = emi * plan.NoOfInstallments,
            TotalInterest = emi * plan.NoOfInstallments - r.Amount,
            ProcessingFeePct = plan.ProcessingFeePct,
            ProcessingFee = ProcessingFee(r.Amount, plan.ProcessingFeePct),
            AllowEmiOverride = plan.AllowEmiOverride && overrideSetting,
            InterestSplit = plan.InterestSplit,
            FirstDueDate = firstDue,
            Schedule = schedule
        };
    }

    /// <summary>MASTER > Loan Plan: EMI preview with the plan's method; null when the plan does not exist.</summary>
    public async Task<EmiPreviewResponse?> PreviewPlanAsync(int planId, EmiPreviewRequest body, DateOnly onDate, CancellationToken ct)
    {
        var plan = await admin.GetPlanEmiConfigAsync(planId, onDate, ct);
        if (plan is null) return null;

        var rate = body.Rate ?? (char.ToUpperInvariant(body.Gender) == 'F' ? plan.RateFemale : plan.RateMale)
            ?? throw new EmiCalculationException($"No interest rate is effective for plan {plan.PlanCode} on {onDate:dd-MMM-yyyy}.");

        var config = Config(plan);
        var frequency = EmiCodes.ParseFrequency(plan.EmiMode);
        var result = EmiCalculator.Calculate(config,
            new EmiRequest(body.Amount, rate, plan.TenureMonths, plan.NoOfInstallments, frequency, body.ManualEmi));

        var firstDue = body.FirstDueDate ?? EmiScheduleBuilder.DueDate(onDate, frequency, 2);
        var schedule = EmiScheduleBuilder.Build(body.Amount, result.Emi, result.Installments, config.Split, frequency, firstDue);
        return new EmiPreviewResponse(plan.EmiCalcMethod, rate, result.Emi, result.Installments, result.TotalRepayable, result.TotalInterest,
            ProcessingFee(body.Amount, plan.ProcessingFeePct), plan.AllowEmiOverride, schedule);
    }

    private static EmiPlanConfig Config(LoanPlanEmiConfig plan) => new(
        EmiCodes.ParseMethod(plan.EmiCalcMethod), plan.EmiFactor, EmiCodes.ParseRateBasis(plan.RateBasis),
        EmiCodes.ParseRounding(plan.EmiRounding), plan.EmiRoundTo, EmiCodes.ParseSplit(plan.InterestSplit));

    private static decimal ProcessingFee(decimal amount, decimal pct) => Math.Round(amount * pct / 100m, 2, MidpointRounding.AwayFromZero);

    private static ValidationFailedException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
