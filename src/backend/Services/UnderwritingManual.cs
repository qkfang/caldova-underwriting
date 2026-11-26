using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

public record GridRequirement(string Requirement, string Trigger, string Provider);

public record ImpairmentRating(
    string Code,
    string Impairment,
    string Facts,
    string ManualBand,
    IReadOnlyDictionary<string, string> ByBenefit,
    string? Review);

public record CoverRating(
    string Benefit,
    int LoadingPct,
    decimal PerMille,
    IReadOnlyList<string> Exclusions,
    bool Postpone);

public record MedicalAssessment(
    IReadOnlyList<ImpairmentRating> Impairments,
    IReadOnlyList<CoverRating> Benefits,
    string RateBasis,
    IReadOnlyList<string> ReviewOptions,
    bool Postpone)
{
    public CoverRating For(string benefit) =>
        Benefits.FirstOrDefault(b => b.Benefit == benefit) ?? new CoverRating(benefit, 0, 0, [], false);
}

public record OccupationClass(string Code, string Description, string Allows);

public record FinancialLine(string Cover, decimal Requested, decimal Limit, string Basis, string Result, decimal Approved, bool IncomeProtection);

public record FinancialAssessment(
    OccupationClass Occupation,
    IReadOnlyList<FinancialLine> Lines,
    string IncomeProtectionNote,
    string BusinessNote,
    string PursuitsNote,
    IReadOnlyList<string> Adjustments)
{
    public FinancialLine? For(string cover) => Lines.FirstOrDefault(l => l.Cover == cover);
}

public record TreatyLine(string Benefit, decimal Existing, decimal Requested, decimal Total, decimal Retention, decimal Ceded, decimal AutomaticLimit, bool Inside);

public record TreatyCheck(IReadOnlyList<TreatyLine> Lines, bool FacultativeRequired, IReadOnlyList<string> Reasons);

public record RulesResult(string Result, bool Stp, IReadOnlyList<string> ReferralReasons, IReadOnlyList<GridRequirement> Requirements, IReadOnlyList<string> MandateChecks);

public record AuthorityCheck(string RequiredLevel, string Approver, string Reason, IReadOnlyList<string> Limits);

public record CoverDecision(
    string Cover,
    decimal Requested,
    decimal Approved,
    bool IncomeProtection,
    string Terms,
    int LoadingPct,
    decimal PerMille,
    IReadOnlyList<string> Exclusions,
    string RateBasis,
    bool Postponed)
{
    public bool NonStandard => LoadingPct > 0 || PerMille > 0 || Exclusions.Count > 0 || Approved < Requested || Postponed;
}

public record Recommendation(
    string Outcome,
    string Kind,
    IReadOnlyList<CoverDecision> Covers,
    IReadOnlyList<string> ReasonsForFile,
    IReadOnlyList<string> ReasonsPlain,
    IReadOnlyList<string> ReviewOptions,
    AuthorityCheck Authority,
    decimal StandardPremium,
    decimal ProposedPremium,
    bool RequiresClientAcceptance,
    bool Stp,
    bool Postponed);

/// <summary>
/// Caldova Life's underwriting manual, in code: the evidence requirements grid,
/// the automated underwriting (STP) mandate, the medical ratings, the financial
/// and occupation limits, the Southern Cross Re treaty and the authority matrix.
/// The same rules are written up for the agents in the <c>uw_knowledge</c> index
/// (ai-search/uw_knowledge). Fictional and illustrative — not a real manual.
/// </summary>
public static class UnderwritingManual
{
    // ── Treaty (Southern Cross Re) ───────────────────────────────────────────
    public static readonly IReadOnlyDictionary<string, decimal> Retention = new Dictionary<string, decimal>
    {
        ["Life"] = 1_500_000m, ["TPD"] = 1_500_000m, ["Trauma"] = 500_000m, ["IP"] = 10_000m,
    };

    public static readonly IReadOnlyDictionary<string, decimal> AutomaticAcceptanceLimit = new Dictionary<string, decimal>
    {
        ["Life"] = 4_000_000m, ["TPD"] = 3_000_000m, ["Trauma"] = 1_500_000m, ["IP"] = 20_000m,
    };

    public const string LumbarExclusion =
        "Lumbar spine: no benefit for any disorder of the lumbar spine (L1–S1), including disc and nerve-root conditions and their complications";

    public const string MotorSportExclusion =
        "Motor sport: no benefit for injury from taking part in motor sport racing or practice";

    private static readonly string[] Benefits = ["Life", "TPD", "Trauma", "IP"];

    // ── Totals on the life ────────────────────────────────────────────────────

    /// <summary>Existing cover on the life that this case doesn't change (retail and group).</summary>
    public static decimal ExistingOther(UwCase c, string benefit) =>
        c.ExistingPolicies.Where(p => !p.AlteredByThisCase)
            .SelectMany(p => p.Covers)
            .Where(cv => BenefitOf(cv.Cover) == benefit)
            .Sum(cv => cv.Amount);

    /// <summary>Existing cover the case changes (for an increase).</summary>
    public static decimal ExistingAltered(UwCase c, string benefit) =>
        c.ExistingPolicies.Where(p => p.AlteredByThisCase)
            .SelectMany(p => p.Covers)
            .Where(cv => BenefitOf(cv.Cover) == benefit)
            .Sum(cv => cv.Amount);

    public static decimal Requested(UwCase c, string benefit) =>
        c.Covers.Where(cv => cv.Benefit == benefit).Sum(cv => cv.Amount);

    public static decimal TotalOnLife(UwCase c, string benefit) => Requested(c, benefit) + ExistingOther(c, benefit);

    private static string BenefitOf(string cover) => new CoverRequest(cover, 0, "", "").Benefit;

    // ── Evidence requirements grid ───────────────────────────────────────────

    public static IReadOnlyList<GridRequirement> EvidenceGrid(UwCase c)
    {
        var list = new List<GridRequirement>();
        var age = c.Life.Age;
        var lumpSum = Math.Max(TotalOnLife(c, "Life"), TotalOnLife(c, "TPD"));
        var band = $"age {AgeBand(age)}, life and TPD {SumBand(age, lumpSum)} (total on the life {Fmt.Money(lumpSum)})";

        var (blood, exam, ecg) = age switch
        {
            <= 40 => (lumpSum > 2_000_000m, lumpSum > 3_000_000m, false),
            <= 50 => (lumpSum > 1_000_000m, lumpSum > 2_000_000m, lumpSum > 3_000_000m),
            <= 60 => (true, lumpSum > 1_000_000m, lumpSum > 3_000_000m),
            _ => (true, true, true),
        };
        if (exam) list.Add(new("Medical examination", $"Grid: {band}", "Nurse-on-Call Paramedical"));
        if (blood) list.Add(new("Blood profile (HbA1c, lipids, liver and kidney function)", $"Grid: {band}", "Medilink Pathology"));
        if (ecg) list.Add(new("Resting ECG", $"Grid: {band}", "Nurse-on-Call Paramedical"));

        var trauma = TotalOnLife(c, "Trauma");
        if ((age >= 41 && trauma >= 300_000m) || (age <= 40 && trauma >= 500_000m))
            list.Add(new("GP report (PMAR): full history for the last 5 years",
                $"Grid: trauma {Fmt.Money(trauma)} at age {age} (trauma $300,000 or more at 41+, $500,000 or more at 40 or under)", "Treating GP"));

        var ip = c.Covers.FirstOrDefault(cv => cv.IsIncomeProtection);
        if (ip is not null && c.Life.SelfEmployed)
            list.Add(new("Financial evidence: last two years' tax returns and notices of assessment",
                "Self-employed, income protection", "Client (via adviser)"));
        else if (ip is not null && ip.Amount > 10_000m)
            list.Add(new("Financial evidence: recent payslips and last tax return", "Income protection over $10,000 a month", "Client (via adviser)"));

        if (c.Covers.Any(cv => cv.Purpose == "Buy-sell"))
            list.Add(new("Business valuation (less than 12 months old) and buy-sell agreement", "Buy-sell cover", "Adviser"));
        if (c.Covers.Any(cv => cv.Purpose == "Key person"))
            list.Add(new("Company financial statements and key person questionnaire", "Key person cover", "Adviser"));

        foreach (var i in c.Impairments)
        {
            switch (i.Code)
            {
                case "hypertension":
                    if (!list.Any(r => r.Requirement.StartsWith("GP report")))
                        list.Add(new("GP report (PMAR): blood pressure history, last three readings, treatment and complications",
                            "Disclosed high blood pressure", "Treating GP"));
                    break;
                case "back-lumbar":
                    list.Add(new("Back and neck questionnaire", "Disclosed back injury", "Client (via adviser)"));
                    break;
                case "motor-sport":
                    list.Add(new("Motor sport questionnaire", "Disclosed motor sport", "Client (via adviser)"));
                    break;
            }
        }
        return list;
    }

    private static string AgeBand(int age) => age switch { <= 40 => "18–40", <= 50 => "41–50", <= 60 => "51–60", _ => "61+" };

    private static string SumBand(int age, decimal sum) => age switch
    {
        <= 40 => sum switch { <= 2_000_000m => "up to $2m", <= 3_000_000m => "$2m–$3m", _ => "over $3m" },
        <= 50 => sum switch { <= 1_000_000m => "up to $1m", <= 2_000_000m => "$1m–$2m", <= 3_000_000m => "$2m–$3m", _ => "over $3m" },
        _ => sum switch { <= 1_000_000m => "up to $1m", <= 3_000_000m => "$1m–$3m", _ => "over $3m" },
    };

    // ── Occupation ────────────────────────────────────────────────────────────

    public static OccupationClass ClassifyOccupation(LifeInsured l)
    {
        var o = l.Occupation.ToLowerInvariant();
        if (o.Contains("software") || o.Contains("accountant") || o.Contains("lawyer"))
            return new("AAA", "Professional, office-based",
                "Own-occupation TPD up to the financial limit; income protection to age 65 with any waiting period");
        if (o.Contains("teacher") || o.Contains("marketing") || o.Contains("manager") && !o.Contains("director"))
            return new("AA", "Professional or managerial, non-manual",
                "Own-occupation or any-occupation TPD; income protection to age 65 with any waiting period");
        if (o.Contains("director"))
            return new("A", "Managerial with up to 20% site supervision and no manual work",
                "Own-occupation TPD; income protection to age 65");
        if (o.Contains("electrician") || o.Contains("plumber") || o.Contains("carpenter"))
            return new("B", "Skilled trade",
                "Own-occupation TPD up to $1,000,000; income protection to age 65; waiting period 30 days or more");
        return new("A", "To be confirmed by the underwriter", "Standard options pending confirmation");
    }

    // ── Medical ratings ──────────────────────────────────────────────────────

    public static MedicalAssessment RateImpairments(UwCase c)
    {
        var ratings = new List<ImpairmentRating>();
        var loading = Benefits.ToDictionary(b => b, _ => 0);
        var perMille = Benefits.ToDictionary(b => b, _ => 0m);
        var exclusions = Benefits.ToDictionary(b => b, _ => new List<string>());
        var postpone = Benefits.ToDictionary(b => b, _ => false);
        var reviews = new List<string>();
        var basis = c.Life.Smoker ? "Smoker rates" : "Non-smoker rates";

        void Load(string b, int pct) => loading[b] += pct;

        foreach (var i in c.Impairments)
        {
            var by = new Dictionary<string, string>();
            string band;
            string? review = null;
            switch (i.Code)
            {
                case "bmi":
                {
                    var bmi = i.Value("bmi");
                    if (bmi < 32.5) { band = "BMI 18.5–32.4: standard"; foreach (var b in Benefits) by[b] = "Standard"; }
                    else if (bmi < 35) { band = "BMI 32.5–34.9: +25%"; foreach (var b in Benefits) { Load(b, 25); by[b] = "+25%"; } }
                    else if (bmi < 40) { band = "BMI 35–39.9: +50%"; foreach (var b in Benefits) { Load(b, 50); by[b] = "+50%"; } }
                    else { band = "BMI 40 or more: +100% and refer to the Chief Medical Officer"; foreach (var b in Benefits) { Load(b, 100); by[b] = "+100%"; } }
                    if (bmi >= 32.5) review = "Build loading reviewable after 2 years if BMI is under 32.5 (GP-measured)";
                    break;
                }
                case "hypertension":
                {
                    var sys = i.Value("systolic");
                    var dia = i.Value("diastolic");
                    if (sys < 140 && dia < 90) { band = "Treated, average under 140/90, no complications: +25%"; foreach (var b in Benefits) { Load(b, 25); by[b] = "+25%"; } }
                    else if (sys < 160 && dia < 100) { band = "Treated, average 140–159 / 90–99: +50%"; foreach (var b in Benefits) { Load(b, 50); by[b] = "+50%"; } }
                    else { band = "Average 160/100 or more: postpone until controlled"; foreach (var b in Benefits) { postpone[b] = true; by[b] = "Postpone"; } }
                    review = "Blood pressure loading reviewable after 2 years with three readings averaging under 135/85 on no more than one medication";
                    break;
                }
                case "family-history-cv":
                {
                    if (i.Value("ownRiskFactor") > 0)
                    {
                        band = "One first-degree relative with heart disease before 60, plus own cardiovascular risk factor: trauma +25%";
                        Load("Trauma", 25);
                        by["Trauma"] = "+25%";
                        by["Life"] = by["TPD"] = by["IP"] = "Standard";
                    }
                    else
                    {
                        band = "One first-degree relative before 60, no own risk factors: standard";
                        foreach (var b in Benefits) by[b] = "Standard";
                    }
                    break;
                }
                case "cholesterol-treated":
                {
                    if (i.Value("totalCholesterol", 5) < 6.5) { band = "Treated, total cholesterol under 6.5 mmol/L: standard"; foreach (var b in Benefits) by[b] = "Standard"; }
                    else { band = "Total cholesterol 6.5 mmol/L or more: +25%"; foreach (var b in new[] { "Life", "TPD", "Trauma" }) { Load(b, 25); by[b] = "+25%"; } }
                    break;
                }
                case "back-lumbar":
                {
                    var months = i.Value("monthsSymptomFree");
                    if (months < 12) { band = "Symptoms within 12 months: postpone TPD and income protection"; postpone["TPD"] = postpone["IP"] = true; by["TPD"] = by["IP"] = "Postpone"; by["Life"] = by["Trauma"] = "Standard"; }
                    else if (months < 36)
                    {
                        band = "Single episode, recovered, 12–35 months symptom-free: lumbar spine exclusion on TPD and income protection";
                        exclusions["TPD"].Add(LumbarExclusion);
                        exclusions["IP"].Add(LumbarExclusion);
                        by["TPD"] = by["IP"] = "Lumbar spine exclusion";
                        by["Life"] = by["Trauma"] = "Standard";
                        var reviewFrom = c.Lodged.AddMonths(36 - (int)months);
                        review = $"Lumbar spine exclusion reviewable from {reviewFrom:MMM yyyy} (3 years symptom-free) with a new back questionnaire";
                    }
                    else { band = "3 years or more symptom-free: standard"; foreach (var b in Benefits) by[b] = "Standard"; }
                    break;
                }
                case "motor-sport":
                {
                    band = "Amateur motor sport competition: life +$2.00 per mille; motor sport exclusion on TPD, trauma and income protection";
                    perMille["Life"] += 2.00m;
                    by["Life"] = "+$2.00 per mille";
                    foreach (var b in new[] { "TPD", "Trauma", "IP" }) { exclusions[b].Add(MotorSportExclusion); by[b] = "Motor sport exclusion"; }
                    review = "Motor sport terms reviewable after 12 months without racing";
                    break;
                }
                case "smoker":
                {
                    band = "Tobacco or nicotine (including vaping) in the last 12 months: smoker rates — a rate basis, not a loading";
                    foreach (var b in Benefits) by[b] = "Smoker rates";
                    review = "Non-smoker rates after 12 months nicotine-free (declaration and cotinine test)";
                    break;
                }
                case "under-investigation":
                {
                    band = "Symptoms or findings under investigation, no diagnosis yet: postpone all covers until results (and any treatment) are known";
                    foreach (var b in Benefits) { postpone[b] = true; by[b] = "Postpone"; }
                    review = "Reassess as soon as the investigation results are received; Caldova Life reassesses within 5 business days of receiving them";
                    break;
                }
                default:
                    band = "Not in the manual summary — refer to the Chief Medical Officer";
                    foreach (var b in Benefits) by[b] = "Refer";
                    break;
            }
            ratings.Add(new ImpairmentRating(i.Code, i.Label, i.Facts, band, by, review));
            if (review is not null) reviews.Add(review);
        }

        var covers = Benefits.Select(b => new CoverRating(b, loading[b], perMille[b], exclusions[b], postpone[b])).ToList();
        return new MedicalAssessment(ratings, covers, basis, reviews, covers.Any(cr => cr.Postpone));
    }

    // ── Financial underwriting ───────────────────────────────────────────────

    public static int IncomeMultiple(int age) => age switch { < 40 => 25, < 50 => 20, < 60 => 15, _ => 10 };

    public static decimal IncomeProtectionLimit(LifeInsured l)
    {
        var monthly = 0.70m * l.AnnualIncome / 12m;
        var rounded = Math.Floor(monthly / 50m) * 50m;
        return Math.Min(rounded, 30_000m);
    }

    public static FinancialAssessment CheckFinancials(UwCase c)
    {
        var occ = ClassifyOccupation(c.Life);
        var lines = new List<FinancialLine>();
        var adjustments = new List<string>();
        var multiple = IncomeMultiple(c.Life.Age);
        string ipNote = "No income protection on this application.";
        string businessNote = "Not applicable — no business cover.";

        foreach (var cover in c.Covers)
        {
            if (cover.Purpose == "Buy-sell" && c.Business is not null)
            {
                var limit = c.Business.Valuation * c.Business.OwnershipPct / 100m;
                lines.Add(new(cover.Cover, cover.Amount, limit,
                    $"{c.Business.OwnershipPct:0}% of the {Fmt.Money(c.Business.Valuation)} valuation ({c.Business.Valuer}, {Fmt.Short(c.Business.ValuationDate)} 2026)",
                    cover.Amount <= limit ? "Within limit" : "Above limit", Math.Min(cover.Amount, limit), false));
            }
            else if (cover.Purpose == "Key person" && c.Business is not null)
            {
                var limit = 5m * c.Business.RemunerationPackage;
                lines.Add(new(cover.Cover, cover.Amount, limit,
                    $"5 × total remuneration package of {Fmt.Money(c.Business.RemunerationPackage)}",
                    cover.Amount <= limit ? "Within limit" : "Above limit", Math.Min(cover.Amount, limit), false));
            }
            else if (cover.IsIncomeProtection)
            {
                var limit = IncomeProtectionLimit(c.Life);
                var approved = Math.Min(cover.Amount, limit);
                lines.Add(new(cover.Cover, cover.Amount, limit,
                    $"70% of {Fmt.Money(c.Life.AnnualIncome)} ({c.Life.IncomeBasis}) ÷ 12, rounded down to $50",
                    cover.Amount <= limit ? "Within limit" : $"Reduce to {Fmt.Money(limit)} a month", approved, true));
                ipNote = cover.Amount <= limit
                    ? $"{Fmt.Money(cover.Amount)} a month is within the issue limit of {Fmt.Money(limit)} a month."
                    : $"{Fmt.Money(cover.Amount)} a month is above the issue limit of {Fmt.Money(limit)} a month (70% of {Fmt.Money(c.Life.AnnualIncome)} ÷ 12). Proposed benefit: {Fmt.Money(limit)} a month.";
                ipNote += " At claim, APRA's measures cap benefits at 90% of earnings for the first 6 months and 70% after, based on earnings before the disability, so insuring more than the issue limit would only cost premium.";
                if (approved < cover.Amount)
                    adjustments.Add($"Income protection reduced from {Fmt.Money(cover.Amount)} to {Fmt.Money(approved)} a month (issue limit: 70% of income)");
            }
            else if (cover.Benefit == "Trauma")
            {
                var limit = Math.Min(2_000_000m, 10m * c.Life.AnnualIncome);
                var total = TotalOnLife(c, "Trauma");
                lines.Add(new(cover.Cover, cover.Amount, limit, $"Lesser of $2,000,000 and 10 × income (total on the life {Fmt.Money(total)})",
                    total <= limit ? "Within limit" : "Above limit", Math.Min(cover.Amount, limit), false));
            }
            else
            {
                var limit = multiple * c.Life.AnnualIncome;
                var total = TotalOnLife(c, cover.Benefit);
                lines.Add(new(cover.Cover, cover.Amount, limit,
                    $"{multiple} × income of {Fmt.Money(c.Life.AnnualIncome)} at age {c.Life.Age} (total on the life {Fmt.Money(total)})",
                    total <= limit ? "Within limit" : "Above limit", cover.Amount, false));
            }
        }

        if (c.Business is not null)
            businessNote = $"{c.Business.Company}: valued at {Fmt.Money(c.Business.Valuation)} on {Fmt.Date(c.Business.ValuationDate)} by {c.Business.Valuer} (less than 12 months old). " +
                $"Buy-sell is limited to the {c.Business.OwnershipPct:0}% share ({Fmt.Money(c.Business.Valuation * c.Business.OwnershipPct / 100m)}); " +
                $"key person to 5 × the {Fmt.Money(c.Business.RemunerationPackage)} package ({Fmt.Money(5m * c.Business.RemunerationPackage)}). Key person role: {c.Business.KeyPersonRole}.";

        if (occ.Code == "B" && c.Covers.Any(cv => cv.Cover.Contains("own occupation", StringComparison.OrdinalIgnoreCase) && cv.Amount > 1_000_000m))
            adjustments.Add("Class B: own-occupation TPD is limited to $1,000,000");

        var pursuits = c.Impairments.Any(i => i.Code == "motor-sport")
            ? $"{c.Life.Pursuits}: rated by the medical manual (life +$2.00 per mille; motor sport exclusion on TPD, trauma and income protection). Travel: {c.Life.Travel}."
            : $"Pursuits: {c.Life.Pursuits}. Travel: {c.Life.Travel} — no terms needed.";

        return new FinancialAssessment(occ, lines, ipNote, businessNote, pursuits, adjustments);
    }

    // ── Reinsurance treaty ────────────────────────────────────────────────────

    public static TreatyCheck CheckTreaty(UwCase c, MedicalAssessment? medical = null)
    {
        medical ??= RateImpairments(c);
        var lines = new List<TreatyLine>();
        var reasons = new List<string>();
        foreach (var b in Benefits)
        {
            var requested = Requested(c, b);
            var existing = ExistingOther(c, b);
            if (requested == 0 && existing == 0) continue;
            var total = requested + existing;
            var retention = Retention[b];
            var aal = AutomaticAcceptanceLimit[b];
            var inside = total <= aal;
            lines.Add(new(b, existing, requested, total, retention, Math.Max(0, total - retention), aal, inside));
            if (!inside)
                reasons.Add($"{Label(b)} total {Fmt.Amount(b == "IP" ? "Income protection" : b, total)} is above the automatic acceptance limit of {Fmt.Amount(b == "IP" ? "Income protection" : b, aal)}");
        }
        foreach (var cr in medical.Benefits)
        {
            if (cr.LoadingPct > 200) reasons.Add($"{Label(cr.Benefit)} rating +{cr.LoadingPct}% is above +200%");
            if (cr.PerMille > 5m) reasons.Add($"{Label(cr.Benefit)} per mille ${cr.PerMille:0.00} is above $5.00");
        }
        return new TreatyCheck(lines, reasons.Count > 0, reasons);
    }

    public static string Label(string benefit) => benefit switch { "IP" => "Income protection", _ => benefit };

    // ── Automated underwriting (STP mandate) ─────────────────────────────────

    public static RulesResult RunRulesEngine(UwCase c)
    {
        var reasons = new List<string>();
        var checks = new List<string>();
        var requirements = EvidenceGrid(c);
        var occ = ClassifyOccupation(c.Life);
        var lumpSum = Math.Max(TotalOnLife(c, "Life"), TotalOnLife(c, "TPD"));

        void Check(bool ok, string pass, string fail)
        {
            checks.Add((ok ? "✅ " : "⚠️ ") + (ok ? pass : fail));
            if (!ok) reasons.Add(fail);
        }

        Check(!c.IsIncrease, "New business", "Alteration (increase) — referred for underwriting");
        Check(!c.IsPaper, "Digital application (adviser portal)", "Paper application — extracted fields need a person's check");
        Check(c.Life.Age is >= 18 and <= 55, $"Age {c.Life.Age} within 18–55", $"Age {c.Life.Age} outside 18–55");
        Check(lumpSum <= 1_500_000m, $"Life and TPD total {Fmt.Money(lumpSum)} within $1,500,000", $"Life and TPD total {Fmt.Money(lumpSum)} above the STP limit of $1,500,000");
        var trauma = TotalOnLife(c, "Trauma");
        Check(trauma <= 500_000m, $"Trauma {Fmt.Money(trauma)} within $500,000", $"Trauma {Fmt.Money(trauma)} above the STP limit of $500,000");
        var ip = c.Covers.FirstOrDefault(cv => cv.IsIncomeProtection);
        if (ip is not null)
        {
            Check(ip.Amount <= 10_000m, $"Income protection {Fmt.Money(ip.Amount)} a month within $10,000", $"Income protection {Fmt.Money(ip.Amount)} a month above the STP limit of $10,000");
            Check(!c.Life.SelfEmployed, "Salaried income", "Self-employed income protection — financial underwriting needed");
        }
        Check(!c.Covers.Any(cv => cv.Purpose != "Personal"), "Personal cover only", "Business cover (buy-sell or key person) — financial underwriting needed");
        Check(c.Life.Bmi is >= 18.5 and < 32.5, $"BMI {c.Life.Bmi} within 18.5–32.4", $"BMI {c.Life.Bmi} outside 18.5–32.4");
        Check(occ.Code is "AAA" or "AA" or "A" or "B", $"Occupation class {occ.Code}", $"Occupation class {occ.Code} not in the STP mandate");
        var medical = c.Impairments.Where(i => i.Code is not "smoker" and not "bmi").ToList();
        Check(medical.Count == 0, "No health or pursuit disclosures", "Disclosures to assess: " + string.Join(", ", medical.Select(i => i.Label)));
        Check(requirements.Count == 0, "No evidence required by the grid", "Evidence required: " + string.Join("; ", requirements.Select(r => r.Requirement)));

        var stp = reasons.Count == 0;
        return new RulesResult(stp ? "STP accept — standard rates" : "Refer to underwriting", stp, reasons, requirements, checks);
    }

    // ── Authority matrix ──────────────────────────────────────────────────────

    public static readonly IReadOnlyList<string> AuthorityLimits =
    [
        "Underwriter: standard terms and loadings up to +50%, standard exclusions; life and TPD up to $2m, trauma up to $750,000, income protection up to $12,000 a month",
        "Senior Underwriter: loadings up to +200%, per mille up to $5.00, benefit reductions and postponements; life and TPD up to $5m, trauma up to $1.5m, income protection up to $20,000 a month",
        "Chief Underwriter: anything above, every decline, and co-signs every facultative case",
    ];

    public static AuthorityCheck CheckAuthority(UwCase c, IReadOnlyList<CoverDecision> covers, bool stp, bool facultative)
    {
        if (stp)
            return new("STP mandate", "Automated (STP mandate)",
                "Clean application inside the automated underwriting mandate — accepted at standard rates without a person; checked in the 1-in-20 STP quality sample",
                AuthorityLimits);

        var lumpSum = Math.Max(TotalOnLife(c, "Life"), TotalOnLife(c, "TPD"));
        var trauma = TotalOnLife(c, "Trauma");
        var ip = c.Covers.Where(cv => cv.IsIncomeProtection).Sum(cv => cv.Amount);
        var maxLoading = covers.Select(cv => cv.LoadingPct).DefaultIfEmpty(0).Max();
        var perMille = covers.Select(cv => cv.PerMille).DefaultIfEmpty(0).Max();
        var reduced = covers.Any(cv => cv.Approved < cv.Requested && !cv.Postponed);
        var postponed = covers.Any(cv => cv.Postponed);

        if (facultative || lumpSum > 5_000_000m || trauma > 1_500_000m || ip > 20_000m || maxLoading > 200 || perMille > 5m)
            return new("Chief Underwriter", ScenarioCases.ChiefUnderwriter,
                facultative
                    ? "Facultative case: the Chief Underwriter co-signs every case outside the reinsurance treaty"
                    : "Totals or terms above the Senior Underwriter's authority",
                AuthorityLimits);

        if (maxLoading > 50 || perMille > 0 || reduced || postponed || lumpSum > 2_000_000m || trauma > 750_000m || ip > 12_000m)
        {
            var why = new List<string>();
            if (maxLoading > 50) why.Add($"loading of +{maxLoading}%");
            if (perMille > 0) why.Add($"per mille of ${perMille:0.00}");
            if (reduced) why.Add("a reduced benefit");
            if (postponed) why.Add("a postponement");
            if (lumpSum > 2_000_000m) why.Add($"life and TPD total of {Fmt.Money(lumpSum)}");
            return new("Senior Underwriter", ScenarioCases.SeniorUnderwriter,
                "Above an underwriter's authority because of " + string.Join(", ", why), AuthorityLimits);
        }

        return new("Underwriter", ScenarioCases.SeniorUnderwriter,
            "Within an underwriter's authority; Sophie, as decision owner on the workbench, approves", AuthorityLimits);
    }

    // ── Recommendation ────────────────────────────────────────────────────────

    public static Recommendation Recommend(UwCase c)
    {
        var rules = RunRulesEngine(c);
        var medical = RateImpairments(c);
        var financial = CheckFinancials(c);
        var treaty = CheckTreaty(c, medical);

        var covers = new List<CoverDecision>();
        foreach (var cover in c.Covers)
        {
            var rating = medical.For(cover.Benefit);
            var line = financial.For(cover.Cover);
            var approved = line?.Approved ?? cover.Amount;
            var parts = new List<string>();
            if (rating.Postpone) parts.Add("Postponed");
            else
            {
                if (approved < cover.Amount) parts.Add($"Benefit reduced to {Fmt.Amount(cover.Cover, approved)}");
                if (rating.LoadingPct > 0) parts.Add($"+{rating.LoadingPct}% loading");
                if (rating.PerMille > 0) parts.Add($"+${rating.PerMille:0.00} per mille");
                foreach (var e in rating.Exclusions) parts.Add(e.Split(':')[0] + " exclusion");
                if (parts.Count == 0) parts.Add("Standard");
            }
            covers.Add(new CoverDecision(cover.Cover, cover.Amount, rating.Postpone ? 0 : approved, cover.IsIncomeProtection,
                string.Join("; ", parts), rating.LoadingPct, rating.PerMille, rating.Exclusions, medical.RateBasis, rating.Postpone));
        }

        var postponed = covers.All(cv => cv.Postponed);
        var nonStandard = covers.Any(cv => cv.NonStandard && !cv.Postponed);
        var onlyLoadings = covers.All(cv => cv.PerMille == 0 && cv.Exclusions.Count == 0 && cv.Approved == cv.Requested);

        string outcome, kind;
        if (rules.Stp) { outcome = "Accepted — standard (STP)"; kind = "ok"; }
        else if (postponed) { outcome = "Postponed — awaiting results"; kind = "info"; }
        else if (nonStandard) { outcome = onlyLoadings ? "Counter-offer — loadings" : "Counter-offer — modified terms"; kind = "warn"; }
        else if (c.IsIncrease) { outcome = treaty.FacultativeRequired ? "Increase accepted — standard (facultative)" : "Increase accepted — standard"; kind = "ok"; }
        else { outcome = "Accepted — standard"; kind = "ok"; }

        var authority = CheckAuthority(c, covers, rules.Stp, treaty.FacultativeRequired);

        var file = new List<string>();
        var plain = new List<string>();
        if (rules.Stp)
        {
            file.Add("Automated underwriting: every STP mandate check passed (Caldova Life — Automated underwriting (STP) mandate).");
            plain.Add("Your answers and the cover you applied for meet our standard terms, so your cover is accepted at standard rates.");
        }
        foreach (var r in medical.Impairments)
        {
            file.Add($"{r.Impairment}: {r.ManualBand} (Caldova Life — Medical underwriting manual (summary)).");
            var plainReason = PlainReason(r.Code);
            if (plainReason is not null) plain.Add(plainReason);
        }
        foreach (var a in financial.Adjustments)
        {
            file.Add($"{a} (Caldova Life — Financial underwriting guide).");
            plain.Add("Income protection can replace up to 70% of your income, so the monthly benefit has been set at that limit — insuring more would cost more without paying more at claim.");
        }
        if (treaty.FacultativeRequired && c.Reinsurance is not null)
        {
            file.Add($"Outside the Southern Cross Re treaty ({string.Join("; ", treaty.Reasons)}): facultative referral {c.Reinsurance.Reference} — {c.Reinsurance.Decision} on {Fmt.Date(c.Reinsurance.Responded)} ({c.Reinsurance.Conditions}).");
            plain.Add("Because of the total amount of cover on your life, our reinsurer also reviewed the application and agreed to standard terms.");
        }
        if (!rules.Stp && file.Count == 0)
            file.Add("All evidence reviewed; no ratings required under the manual.");
        if (!rules.Stp && !postponed && !nonStandard)
            plain.Add("We've reviewed the medical and financial information and your cover is accepted at standard rates.");

        return new Recommendation(outcome, kind, covers, file, plain.Distinct().ToList(), medical.ReviewOptions, authority,
            c.StandardAnnualPremium, c.ProposedAnnualPremium, nonStandard && !postponed, rules.Stp, postponed);
    }

    private static string? PlainReason(string code) => code switch
    {
        "hypertension" => "You take medication for high blood pressure. Your readings are well managed, but this still adds to the risk of heart disease and stroke, so we've applied a loading to the premium.",
        "bmi" => "Your height and weight give a body mass index of 33, which statistically adds to health risks, so a further loading applies.",
        "family-history-cv" => "With your father's heart attack before 60 and your own blood pressure, trauma cover carries a further loading because it pays on heart attack and stroke.",
        "back-lumbar" => "Because of your back injury in 2024, TPD and income protection won't cover lower back (lumbar spine) conditions. We can review this once you've been symptom-free for 3 years.",
        "motor-sport" => "Because you race motocross, TPD and income protection won't cover injuries from motor sport racing or practice, and life cover has a small extra premium. We can review this if you stop racing.",
        "smoker" => "Vaping nicotine counts as smoking, so smoker premium rates apply. You can ask for non-smoker rates after 12 months nicotine-free.",
        "under-investigation" => "Your GP report shows tests that are still under way. We can't assess the application until the results are known, so we've postponed it rather than declining it — we'll reassess within 5 business days of receiving the results.",
        "cholesterol-treated" => null,
        _ => null,
    };
}
