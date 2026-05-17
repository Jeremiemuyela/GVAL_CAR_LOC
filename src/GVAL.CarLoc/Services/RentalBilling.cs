namespace GVAL.CarLoc.Services;

public static class RentalBilling
{
    public static int InclusiveCalendarDays(DateTime start, DateTime end)
    {
        var s = start.Date;
        var e = end.Date;
        if (e < s) return 0;
        return (e - s).Days + 1;
    }

    /// <summary>
    /// Jours de dépassement après la date de fin prévue (0 si retour à temps ou en avance).
    /// </summary>
    public static int LateExtraDays(DateTime plannedEnd, DateTime actualEnd)
    {
        var p = plannedEnd.Date;
        var a = actualEnd.Date;
        var extra = (a - p).Days;
        return extra > 0 ? extra : 0;
    }

    public static (int plannedDays, int extraDays, decimal @base, decimal penalty, decimal total) Compute(
        DateTime start,
        DateTime plannedEnd,
        DateTime actualEnd,
        decimal dailyRateUsd)
    {
        var plannedDays = Math.Max(1, InclusiveCalendarDays(start, plannedEnd));
        var extraDays = LateExtraDays(plannedEnd, actualEnd);
        var @base = plannedDays * dailyRateUsd;
        var penalty = extraDays * dailyRateUsd;
        var total = @base + penalty;
        return (plannedDays, extraDays, @base, penalty, total);
    }

    /// <summary>
    /// Date de fin utilisée pour calculer la pénalité sur une facture d'acompte.
    /// Avant la fin prévue : pas de pénalité (référence = fin prévue).
    /// Après la fin prévue : jours entre fin prévue et le minimum (date de facture, retour effectif enregistré le cas échéant).
    /// </summary>
    public static DateTime AdvanceInvoicePenaltyReferenceEnd(
        DateTime plannedEnd,
        DateTime invoiceIssuedAt,
        DateTime? actualReturnDate)
    {
        var planned = plannedEnd.Date;
        var issued = invoiceIssuedAt.Date;
        if (issued <= planned)
            return planned;

        var end = issued;
        if (actualReturnDate.HasValue)
        {
            var ret = actualReturnDate.Value.Date;
            if (ret < end)
                end = ret;
        }

        return end;
    }

    /// <summary>
    /// Répartit le net d'une facture finale entre la part « base contractuelle » et la part « pénalité »,
    /// en affectant les acomptes à la base en premier (même convention que <see cref="Compute" /> à la clôture).
    /// </summary>
    public static void SplitFinalNetIntoBaseAndPenalty(
        decimal baseAmountUsd,
        decimal penaltyAmountUsd,
        decimal netAmountUsd,
        out decimal netFromBaseUsd,
        out decimal netFromPenaltyUsd)
    {
        var contractTotal = baseAmountUsd + penaltyAmountUsd;
        var depositsApplied = contractTotal - netAmountUsd;
        if (depositsApplied < 0m)
            depositsApplied = 0m;

        var appliedToBase = Math.Min(depositsApplied, baseAmountUsd);
        netFromBaseUsd = baseAmountUsd - appliedToBase;
        var remainingDeposit = depositsApplied - appliedToBase;
        netFromPenaltyUsd = Math.Max(0m, penaltyAmountUsd - remainingDeposit);
    }

    /// <summary>Impute un règlement de dette à la part base restante, puis au reliquat pénalité.</summary>
    public static (decimal ToBaseUsd, decimal ToPenaltyUsd) SplitPaymentBaseFirst(
        decimal paymentUsd,
        decimal outstandingBaseUsd,
        decimal outstandingPenaltyUsd)
    {
        var toBase = Math.Min(paymentUsd, Math.Max(0m, outstandingBaseUsd));
        var remainder = paymentUsd - toBase;
        var toPenalty = Math.Min(remainder, Math.Max(0m, outstandingPenaltyUsd));
        return (toBase, toPenalty);
    }
}
