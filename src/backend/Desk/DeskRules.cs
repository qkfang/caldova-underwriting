using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>One row of a financial guideline: the income multiple for an age band.</summary>
public record FinBand(string Band, int MinAge, int MaxAge, int Multiple, string Source, string? Note = null);

/// <summary>A version of a financial guideline (rows in the Rule Version table).</summary>
public record FinTable(string RuleSetId, string Version, string Status, string Since, IReadOnlyList<FinBand> Bands);

/// <summary>A rule stored as data: its id, the clause or manual section it comes from, and its wording.</summary>
public record RuleDef(string Id, string Clause, string Text, string Book, string Version);

public record RuleSetInfo(string Id, string Name, string Scope, string Version, IReadOnlyList<RuleDef> Rules);

/// <summary>One evaluated rule: pass, warn, fail or info, with what the engine saw.</summary>
public record RuleCheck(string Id, string Clause, string Question, string Result, string Detail, string? Sub = null);

/// <summary>The contractual lane of a decision item: the policy's conditions, and whether they're met.</summary>
public record ContractResult(
    string RuleSet, string Version, DateOnly Effective, string Lane, string LaneNote, IReadOnlyList<RuleCheck> Checks, bool Eligible,
    string Outcome, string OutcomeSub, string OutcomeKind, decimal UnderOption = 0, decimal FullyUnderwritten = 0, DateOnly? WindowEnds = null);

public record CoverSource(string Key, string Label, string Book, decimal Amount, string Source, bool Counted)
{
    public string Kind => Key.Split(':')[0];
}

public record Exposure(decimal Total, IReadOnlyList<CoverSource> Sources, int SourceCount, int Entities, decimal NorthvaleTotal);

public record GuidelineResult(
    IReadOnlyList<RuleCheck> Checks, Exposure Exposure, int Multiple, decimal Limit, decimal Over, bool TreatyInside, decimal AboveTreaty,
    string Outcome, string OutcomeSub, string OutcomeKind);

/// <summary>The underwriter's what-if inputs on the decision logic screen.</summary>
public record WhatIf(bool CountPending = true, bool GroupAt50 = false, decimal Increase = 0m)
{
    /// <summary>The case's own inputs: the increase it asks for, pending applications counted, group cover in full.</summary>
    public static WhatIf For(DeskScenario sc) => new(true, false, sc.Gio?.Requested ?? 0m);
}

public record InputTrace(string Input, string Value, string Source);

public record EngineResult(ContractResult Contract, GuidelineResult Guidelines, IReadOnlyList<InputTrace> Inputs, IReadOnlyList<string> Hints, WhatIf WhatIf);

/// <summary>A judgement rule set evaluated on the case's facts, in both books' manuals.</summary>
public record JudgementEval(string RuleSet, string Version, IReadOnlyList<InputTrace> Inputs, string BookRule, string BookOutcome, string OtherRule, string OtherOutcome);

public record TestOutcome(RuleTestCase Test, string Actual, bool Pass);

public record TestRun(DateTimeOffset At, string Version, IReadOnlyList<TestOutcome> Results)
{
    public int Passed => Results.Count(r => r.Pass);
    public int Total => Results.Count;
    public bool AllPass => Passed == Total;
}

public record SimChange(string Case, string Life, string Now, string Draft, decimal OverNow);

public record SimulationRun(DateTimeOffset At, string Version, int DecisionsRerun, int DecisionsChanged, int OpenCases, IReadOnlyList<SimChange> Changes);

/// <summary>
/// The desk's rules engine. Rules are versioned data: the Northvale policy's
/// guaranteed insurability option, reinstatement and alteration terms
/// (contractual), the exposure, financial and treaty guidelines, both books'
/// manual rules (back, build, smoker status, blood pressure, diving and
/// flying, mental health, diabetes, occupation) and the financial guideline
/// versions the rules studio edits. Same inputs, same answer, every time — the
/// agents explain these results, they never produce a figure. Caldova Life's
/// rows come from <see cref="UnderwritingManual"/> and the Caldova Life guides,
/// so the numbers live in one place.
/// </summary>
public static class DeskRules
{
    public const string GioSet = "NV-GIO-2012";
    public const string GioVersion = "v4.1";
    public static readonly DateOnly GioEffective = new(2024, 7, 1);
    public const decimal GioCap = 500_000m;
    public const int GioWindowDays = 90;
    public const int GioMaxAge = 55;

    public const string ReinSet = "NV-REIN";
    public const string ReinVersion = "v2.0";
    public static readonly DateOnly ReinEffective = new(2023, 7, 1);
    public const int ReinstateMonths = 12;

    public const string AltSet = "NV-ALT";
    public const string AltVersion = "v1.2";
    public static readonly DateOnly AltEffective = new(2022, 3, 1);

    public static readonly IReadOnlyList<string> QualifyingEvents =
    [
        "Marriage or a new de facto relationship", "Birth or adoption of a child", "Home purchase with a new or increased mortgage",
        "A child starting secondary school", "Divorce or separation", "Death of a spouse",
    ];

    public static readonly FinTable FinNorthvaleLive = new("FIN-NV", "v3.0", "Live", "Mar 2023",
    [
        new("18–29", 0, 29, 20, "Northvale UW philosophy 2023 §4.1"),
        new("30–39", 30, 39, 15, "§4.1"),
        new("40–49", 40, 49, 12, "§4.1"),
        new("50–59", 50, 59, 8, "§4.1"),
        new("60+", 60, 200, 5, "§4.1"),
    ]);

    /// <summary>Caldova Life's financial guideline: the income multiples in the underwriting manual.</summary>
    public static readonly FinTable FinCaldova = new("FIN-CL", "v2.2", "Live", "Jul 2025",
    [
        new("18–29", 0, 29, UnderwritingManual.IncomeMultiple(18), "Caldova financial underwriting guide §3"),
        new("30–39", 30, 39, UnderwritingManual.IncomeMultiple(30), "§3"),
        new("40–49", 40, 49, UnderwritingManual.IncomeMultiple(40), "§3"),
        new("50–59", 50, 59, UnderwritingManual.IncomeMultiple(50), "§3"),
        new("60+", 60, 200, UnderwritingManual.IncomeMultiple(60), "§3"),
    ]);

    /// <summary>
    /// The alignment the rules owner intends: ages 18–49 take Caldova Life's
    /// multiples; 50 and over stay, because older-age limits need Reinsurer A's
    /// agreement under the Northvale treaty.
    /// </summary>
    public static readonly FinTable IntendedDraft = Align(FinNorthvaleLive, FinCaldova, 49);

    public static FinTable Align(FinTable live, FinTable target, int upToAge) =>
        new(live.RuleSetId, "v3.1", "Draft", "", live.Bands.Select(b =>
            b.MaxAge <= upToAge
                ? b with { Multiple = Multiple(target, b.MinAge), Source = b.MinAge == 0 ? "UW philosophy 2026 §4.1" : "§4.1" }
                : b with { Source = "§4.1", Note = "Unchanged: older ages need Reinsurer A's agreement (TRT-NV-2012 cl. 4.2)" }).ToList());

    public static int Multiple(FinTable t, int age) =>
        (t.Bands.FirstOrDefault(b => age >= b.MinAge && age <= b.MaxAge) ?? t.Bands[^1]).Multiple;

    public static int AgeAt(DateOnly dob, DateOnly on)
    {
        var age = on.Year - dob.Year;
        if (on < dob.AddYears(age)) age--;
        return age;
    }

    public static decimal Bmi(decimal kg, int cm)
    {
        var m = cm / 100m;
        return Math.Round(kg / (m * m), 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>Whole months from one date to another (a month counts once the day of the month is reached).</summary>
    public static int MonthsBetween(DateOnly from, DateOnly to)
    {
        var months = (to.Year - from.Year) * 12 + to.Month - from.Month;
        if (to.Day < from.Day) months--;
        return Math.Max(0, months);
    }

    // ── The rules, as data ──────────────────────────────────────────────────

    public static readonly IReadOnlyList<RuleDef> GioRules =
    [
        new("GIO-01", "cl. 9.2", "Qualifying event? The life insured has a qualifying life event: marriage or a new de facto relationship, the birth or adoption of a child, a home purchase with a new or increased mortgage, a child starting secondary school, divorce or separation, or the death of a spouse.", Books.Northvale, GioVersion),
        new("GIO-02", "cl. 9.3", "Within 90 days? The request is made within 90 days of the event (counting the day of the event).", Books.Northvale, GioVersion),
        new("GIO-03", "cl. 9.4", "Within per-event cap? The increase is no more than $500,000 for each event; anything above the cap is fully underwritten.", Books.Northvale, GioVersion),
        new("GIO-04", "cl. 9.5", "Under age 55? The life insured is under 55 on the date of the request.", Books.Northvale, GioVersion),
        new("GIO-05", "cl. 9.6", "No claim in progress? No claim is in progress on the life insured, in either book. The option can be used once the claim ends, inside the 90-day window.", Books.Northvale, GioVersion),
        new("GIO-06", "cl. 9.7", "Same terms: an increase under the option takes the terms of the existing cover (loadings and exclusions continue unless reviewed).", Books.Northvale, GioVersion),
    ];

    public static readonly IReadOnlyList<RuleDef> ReinstatementRules =
    [
        new("REIN-01", "cl. 14.2", "Within 12 months of the lapse? A lapsed policy can be reinstated within 12 months of the lapse date. Reinstating after that is an exception to the policy terms, which only the Chief Underwriter can approve.", Books.Northvale, ReinVersion),
        new("REIN-02", "cl. 14.3", "Unpaid premiums paid? All unpaid premiums are paid before the policy is reinstated.", Books.Northvale, ReinVersion),
        new("REIN-03", "cl. 14.4", "Personal statement? The life insured completes a personal statement about their health since the lapse, under the duty to take reasonable care. Northvale may reinstate on standard terms or modified terms, or decline (a decline needs the Chief Underwriter).", Books.Northvale, ReinVersion),
        new("REIN-04", "cl. 14.5", "No claim event since the lapse? Nothing that would be a claim has happened since the lapse.", Books.Northvale, ReinVersion),
    ];

    public static readonly IReadOnlyList<RuleDef> AlterationRules =
    [
        new("ALT-01", "cl. 11.1", "Requested by the policy owner? A request to reduce or cancel cover is signed by the policy owner.", Books.Northvale, AltVersion),
        new("ALT-02", "cl. 11.2", "No third-party interest? No assignee, mortgagee or lender has an interest noted on the policy; if one has, it consents in writing first.", Books.Northvale, AltVersion),
        new("ALT-03", "cl. 11.3", "Effective date: the change applies from the next premium due date, or a later date the owner asks for. Cover isn't cancelled with a backdate, and cover that's reduced or cancelled can only be restored with full underwriting.", Books.Northvale, AltVersion),
        new("ALT-04", "group guideline", "Replacement check: is the cover being reduced or cancelled being replaced by cover still being underwritten anywhere in the Caldova Group? If so, confirm with the adviser and keep the existing cover until the new cover is decided, so the customer isn't left without cover. Don't tell one adviser about another adviser's application.", Books.Group, AltVersion),
    ];

    public static readonly IReadOnlyList<RuleDef> GuidelineRules =
    [
        new("EXP-01", "EXP v1.0", "Total life cover on this life: count all life cover on the person across both books — policies in force, the increase requested, group cover in full and applications not yet decided.", Books.Group, "v1.0"),
        new("FIN-NV-03", "FIN-NV v3.0", "Within the income multiple? Total life cover on the life is within the Northvale financial guideline's multiple of income for the age band (18–29: 20 ×, 30–39: 15 ×, 40–49: 12 ×, 50–59: 8 ×, 60+: 5 ×). Guidelines inform the underwriter; they don't override the contract.", Books.Northvale, "v3.0"),
        new("TRT-NV-2012", "TRT-NV-2012 v6", "Within the treaty's automatic limit? Northvale life cover on the life is within Reinsurer A's automatic acceptance limit of $2,500,000; Northvale retains $500,000. Cover above the limit needs facultative reinsurance, and the Chief Underwriter co-signs every facultative case.", Books.Northvale, "v6"),
        new("TRT-CL-2023", "TRT-CL-2023 v2", $"Within the treaty's automatic limit? Caldova Life cover on the life is within Southern Cross Re's automatic acceptance limit of {DeskFmt.Money(UnderwritingManual.AutomaticAcceptanceLimit["Life"])}; Caldova Life retains {DeskFmt.Money(UnderwritingManual.Retention["Life"])}.", Books.Caldova, "v2"),
        new("FIN-CL", "FIN-CL v2.2", $"Caldova Life's financial guideline: total life cover within {UnderwritingManual.IncomeMultiple(18)} × income under 40, {UnderwritingManual.IncomeMultiple(40)} × at 40–49, {UnderwritingManual.IncomeMultiple(50)} × at 50–59 and {UnderwritingManual.IncomeMultiple(60)} × from 60.", Books.Caldova, "v2.2"),
    ];

    public static readonly IReadOnlyList<RuleDef> MskRules =
    [
        new("NV-2012 · MSK-07", "Northvale manual 2012", "Back pain, mechanical. No recurrence for 5+ years and no current treatment: consider removing exclusion.", Books.Northvale, "v1.8"),
        new("NV-2012 · MSK-08", "Northvale manual 2012", "Back pain with imaging showing disc degeneration or nerve involvement, or surgery: keep or narrow the exclusion (e.g. surgery only).", Books.Northvale, "v1.8"),
        new("CL-2023 · MSK-04", "Caldova manual 2023", "Back pain, single episode, recovered: 3 years or more symptom-free — standard terms (no exclusion); 12–35 months — lumbar spine exclusion on TPD and income protection; under 12 months — postpone TPD and income protection.", Books.Caldova, "v1.8"),
    ];

    public static readonly IReadOnlyList<RuleDef> BuildRules =
    [
        new("BUILD-NV-02", "Northvale manual 2012", "Build: BMI 18.5–29.9 standard; 30–32.9 +25%; 33–36.9 +50%; 37–39.9 +75%; 40 or more refer. A build loading may be reviewed on GP-measured height and weight, rating on the current build.", Books.Northvale, "v2.0"),
        new("CL-2023 · BUILD-01", "Caldova manual 2023", "Build: BMI 18.5–32.4 standard; 32.5–34.9 +25%; 35–39.9 +50%; 40 or more +100% and refer.", Books.Caldova, "v2.0"),
    ];

    public static readonly IReadOnlyList<RuleDef> SmokerRules =
    [
        new("NV-2012 · SMK-03", "Northvale manual 2012", "Non-smoker rates: no tobacco, e-cigarettes or nicotine replacement for 12 months or more, confirmed by a signed declaration and a negative cotinine test. The change applies from the next policy anniversary.", Books.Northvale, "v1.4"),
        new("CL-2023 · SMK-01", "Caldova manual 2023", "Smoker status: any tobacco or nicotine (including vaping) in the last 12 months means smoker rates — a rate basis, not a loading. Moving to non-smoker rates: after 12 months nicotine-free, with a signed declaration and a cotinine test.", Books.Caldova, "v1.4"),
    ];

    public static readonly IReadOnlyList<RuleDef> BloodPressureRules =
    [
        new("NV-2012 · CVS-03", "Northvale manual 2012", "High blood pressure, treated: average under 140/90 on no more than two medications, no organ damage — life and TPD +25%; average 140–159/90–99 — +50%; 160/100 or more — postpone. Reviewable after 2 years with readings under 135/85.", Books.Northvale, "v2.1"),
        new("CL-2023 · CVS-02", "Caldova manual 2023", "High blood pressure, treated: average under 140/90, no complications — +25%; 140–159/90–99 — +50%; 160/100 or more — postpone until controlled. Reviewable after 2 years with three readings averaging under 135/85 on no more than one medication.", Books.Caldova, "v2.1"),
    ];

    public static readonly IReadOnlyList<RuleDef> PursuitRules =
    [
        new("NV-2012 · PUR-04", "Northvale manual 2012", "Scuba diving: recreational and certified, to 40 m or less — standard terms (remove a diving exclusion on review). Deeper than 40 m, or technical, cave or wreck-penetration diving — keep the exclusion, or narrow it to those dives.", Books.Northvale, "v1.7"),
        new("CL-2023 · PUR-02", "Caldova manual 2023", "Diving: recreational to 40 m — standard (no question asked). Below 40 m — questionnaire, then refer: an exclusion or a per mille loading may be needed.", Books.Caldova, "v1.7"),
        new("NV-2012 · PUR-07", "Northvale manual 2012", "Private flying: a licensed private pilot with 100 hours or more as pilot in command, flying certified aircraft without aerobatics, air displays or racing — standard terms (remove an aviation exclusion on review). Student pilots, under 100 hours, or aerobatic, display or experimental flying — keep the exclusion.", Books.Northvale, "v1.7"),
        new("CL-2023 · PUR-05", "Caldova manual 2023", "Private aviation: licensed, 100 hours or more, no aerobatic or experimental flying — standard. Otherwise an aviation exclusion or a per mille loading.", Books.Caldova, "v1.7"),
    ];

    public static readonly IReadOnlyList<RuleDef> MentalHealthRules =
    [
        new("NV-2012 · MH-04", "Northvale manual 2012", "Anxiety or depression, mild to moderate: one episode, no treatment (medication or psychological therapy) for 3 years or more, no hospital admission, no time off work for it since and working full duties — remove a mental health exclusion on review. Treatment within 3 years, more than one episode in 5 years, or a hospital admission — keep the exclusion, or narrow it to the condition treated.", Books.Northvale, "v1.3"),
        new("CL-2023 · MH-02", "Caldova manual 2023", "Anxiety or depression, mild to moderate: 2 years or more without treatment or time off work for it — standard terms. Treatment within 2 years — an exclusion on TPD and income protection, reviewable once 2 years treatment-free. Terms rest on the evidence and the manual's actuarial basis, never on the diagnosis alone.", Books.Caldova, "v1.3"),
    ];

    public static readonly IReadOnlyList<RuleDef> DiabetesRules =
    [
        new("NV-2012 · END-02", "Northvale manual 2012", "Type 2 diabetes without complications, on diet or tablets (no insulin): average HbA1c under 7.0% for 2 years — +50% on life, TPD and trauma; 7.0–7.9% — +100%; 8.0–8.9% — +150%; 9.0% or more, insulin or any complication — refer (postpone or decline). In remission — HbA1c under 6.0% for 2 years without medication — standard terms. Reviewable on request with 2 years of results.", Books.Northvale, "v1.5"),
        new("CL-2023 · END-01", "Caldova manual 2023", "Type 2 diabetes without complications: HbA1c under 7.0% for 2 years — +50%; 7.0–7.9% — +100%; 8.0% or more, insulin or complications — refer. Remission for 2 years without medication — standard.", Books.Caldova, "v1.5"),
    ];

    public static readonly IReadOnlyList<RuleDef> OccupationRules =
    [
        new("NV-2012 · OCC-03", "Northvale manual 2012", "Occupation change: reclassify on request once the new role has been held for 6 months or more and the duties are confirmed by the employer. Class A — professional or office-based (80% or more at a desk, no manual work beyond site inspections); class B — supervisory or light manual (up to 25% manual work); class C — skilled trades; class D — heavy manual. The new class applies from the next anniversary, and TPD own occupation is then assessed on the new occupation.", Books.Northvale, "v2.2"),
        new("CL-2023 · OCC-01", "Caldova manual 2023", "Occupation classes come from the occupation list. An office-based role needs 80% or more of the time at a desk; trades moving to estimating, design or supervision are class A or B on the duties. A change applies from the next anniversary.", Books.Caldova, "v2.2"),
    ];

    public static IEnumerable<RuleDef> AllRules =>
        GioRules.Concat(ReinstatementRules).Concat(AlterationRules).Concat(GuidelineRules).Concat(MskRules).Concat(BuildRules).Concat(SmokerRules)
            .Concat(BloodPressureRules).Concat(PursuitRules).Concat(MentalHealthRules).Concat(DiabetesRules).Concat(OccupationRules);

    /// <summary>Finds a rule by id, accepting "MSK-07", "NV-2012 MSK-07", "NV-2012 · MSK-07", "GIO-01" and so on.</summary>
    public static RuleDef? Lookup(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var key = Norm(id);
        return AllRules.FirstOrDefault(r => Norm(r.Id) == key)
            ?? AllRules.FirstOrDefault(r => Norm(r.Id).EndsWith(key, StringComparison.Ordinal) || key.EndsWith(Norm(r.Id), StringComparison.Ordinal));
    }

    private static string Norm(string s) => new string(s.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static readonly string[] RuleSetIds = ["NV-GIO-2012", "NV-REIN", "NV-ALT", "MSK", "BUILD", "SMK", "CVS", "PUR", "MH", "END", "OCC", "EXP", "TRT-NV-2012", "TRT-CL-2023"];

    /// <summary>Rule ids an agent may cite (plus ranges like "GIO-01–05" and rule set ids like "MSK" or "TRT-NV-2012").</summary>
    public static bool IsKnownRule(string cite)
    {
        var c = cite.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(c, @"^(GIO-0[1-6]|REIN-0[1-4]|ALT-0[1-4])\s*[–-]\s*(GIO-|REIN-|ALT-)?0?[1-6]$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return true;
        if (c.StartsWith("FIN-NV", StringComparison.OrdinalIgnoreCase) || c.StartsWith("FIN-CL", StringComparison.OrdinalIgnoreCase)) return true;
        if (RuleSetIds.Any(id => id.Equals(c, StringComparison.OrdinalIgnoreCase))) return true;
        return Lookup(c) is not null;
    }

    public static IReadOnlyList<RuleSetInfo> RuleSets(RulesStudio studio) =>
    [
        new("FIN-NV", "financial guideline", Books.Northvale, studio.Draft is null ? FinNorthvaleLive.Version : $"{FinNorthvaleLive.Version} / draft {studio.Draft.Version}", GuidelineRules.Where(r => r.Id == "FIN-NV-03").ToList()),
        new("FIN-CL", "financial guideline", Books.Caldova, FinCaldova.Version, GuidelineRules.Where(r => r.Id == "FIN-CL").ToList()),
        new(GioSet, "insurability option", Books.Northvale, GioVersion, GioRules),
        new(ReinSet, "reinstatement", Books.Northvale, ReinVersion, ReinstatementRules),
        new(AltSet, "reducing or cancelling cover", Books.Northvale, AltVersion, AlterationRules),
        new("TRT-NV-2012", "treaty limits", "Reinsurer A", "v6", GuidelineRules.Where(r => r.Id == "TRT-NV-2012").ToList()),
        new("TRT-CL-2023", "treaty limits", "Southern Cross Re", "v2", GuidelineRules.Where(r => r.Id == "TRT-CL-2023").ToList()),
        new("MSK", "musculoskeletal referral", "Both books", "v1.8", MskRules),
        new("BUILD", "build and BMI", "Both books", "v2.0", BuildRules),
        new("SMK", "smoker status", "Both books", "v1.4", SmokerRules),
        new("CVS", "blood pressure", "Both books", "v2.1", BloodPressureRules),
        new("END", "diabetes", "Both books", "v1.5", DiabetesRules),
        new("MH", "mental health", "Both books", "v1.3", MentalHealthRules),
        new("OCC", "occupation classes", "Both books", "v2.2", OccupationRules),
        new("PUR", "pursuits: diving and flying", "Both books", "v1.7", PursuitRules),
        new("EXP", "exposure across the group", "Both books", "v1.0", GuidelineRules.Where(r => r.Id == "EXP-01").ToList()),
    ];

    // ── Contractual: the insurability option and reinstatement ──────────────

    public static ContractResult EvaluateGio(DeskScenario sc, decimal increase)
    {
        var g = sc.Gio ?? throw new InvalidOperationException($"{sc.CaseNumber} has no insurability option request.");
        var age = sc.Age;
        var days = sc.Received.DayNumber - g.EventDate.DayNumber + 1;
        var windowEnds = g.EventDate.AddDays(GioWindowDays - 1);
        var openClaims = sc.Claims.Where(c => c.Open).ToList();
        var underOption = Math.Min(increase, GioCap);
        var extra = Math.Max(0, increase - GioCap);
        var checks = new List<RuleCheck>
        {
            new("GIO-01", "cl. 9.2", "Qualifying event?", "pass", g.Event, $"{g.Verb} {DeskFmt.ShortYear(g.EventDate)}"),
            new("GIO-02", "cl. 9.3", "Within 90 days?", days <= GioWindowDays ? "pass" : "fail", $"{days} days", days <= GioWindowDays ? null : $"window ended {DeskFmt.ShortYear(windowEnds)}"),
            new("GIO-03", "cl. 9.4", "Within per-event cap?", extra == 0 ? "pass" : "warn",
                extra == 0 ? $"{DeskFmt.Compact(increase)} of {DeskFmt.Compact(GioCap)}" : $"{DeskFmt.Compact(increase)} asked · cap {DeskFmt.Compact(GioCap)}"),
            new("GIO-04", "cl. 9.5", $"Under age {GioMaxAge}?", age < GioMaxAge ? "pass" : "fail", $"Age {age}"),
            new("GIO-05", "cl. 9.6", "No claim in progress?", openClaims.Count == 0 ? "pass" : "fail",
                openClaims.Count == 0 ? "None open" : $"{openClaims.Count} open · {openClaims[0].Book}", openClaims.Count == 0 ? null : openClaims[0].Id),
        };
        var failed = checks.Where(c => c.Id != "GIO-03" && c.Result == "fail").ToList();
        string outcome, sub, kind;
        var eligible = false;
        if (increase <= 0) (outcome, sub, kind) = ("Nothing requested", "set the increase to test the option", "info");
        else if (failed.Count == 1 && failed[0].Id == "GIO-05")
            (outcome, sub, kind) = ("Not eligible while a claim is in progress", $"re-assess when the claim closes · window ends {DeskFmt.ShortYear(windowEnds)}", "bad");
        else if (failed.Count > 0) (outcome, sub, kind) = ("Not eligible under the option", "underwrite the increase in full", "bad");
        else if (extra > 0)
        {
            (outcome, sub, kind) = ("Eligible up to the cap", $"{DeskFmt.Compact(underOption)} under the option · {DeskFmt.Compact(extra)} fully underwritten", "warn");
            eligible = true;
        }
        else
        {
            (outcome, sub, kind) = ("Eligible", "Approve the increase", "ok");
            eligible = true;
        }
        return new(GioSet, GioVersion, GioEffective, "guaranteed insurability option", "if all pass, the increase must be granted",
            checks, eligible, outcome, sub, kind, underOption, extra, windowEnds);
    }

    public static ContractResult EvaluateReinstatement(DeskScenario sc)
    {
        var r = sc.Reinstatement ?? throw new InvalidOperationException($"{sc.CaseNumber} has no reinstatement request.");
        var days = sc.Received.DayNumber - r.LapsedOn.DayNumber;
        var deadline = r.LapsedOn.AddMonths(ReinstateMonths);
        var within = sc.Received <= deadline;
        var termsItem = sc.Items.FirstOrDefault(i => !i.Contractual)?.N;
        var checks = new List<RuleCheck>
        {
            new("REIN-01", "cl. 14.2", "Within 12 months of the lapse?", within ? "pass" : "fail", $"{days} days", $"lapsed {DeskFmt.ShortYear(r.LapsedOn)}"),
            new("REIN-02", "cl. 14.3", "Unpaid premiums paid?", r.ArrearsPaid > 0 ? "pass" : "fail", $"{DeskFmt.Money(r.ArrearsPaid)} paid", $"on {DeskFmt.ShortYear(r.ArrearsPaidOn)}"),
            new("REIN-03", "cl. 14.4", "Personal statement completed?", "pass", $"Signed {DeskFmt.ShortYear(r.StatementSigned)}", "health since the lapse"),
            new("REIN-04", "cl. 14.5", "No claim event since the lapse?", r.ClaimEventSinceLapse ? "fail" : "pass", r.ClaimEventSinceLapse ? "Claim event declared" : "None declared"),
        };
        var eligible = checks.All(c => c.Result == "pass");
        var (outcome, sub, kind) = eligible
            ? ("Eligible to reinstate", termsItem is { } n ? $"on the terms decided in item {n}" : "on the terms the personal statement supports", "ok")
            : !within && checks.Skip(1).All(c => c.Result == "pass")
                ? ("Not eligible to reinstate", "outside 12 months: a new application, or an exception the Chief Underwriter approves", "bad")
                : ("Not eligible to reinstate", "a new application is needed", "bad");
        return new(ReinSet, ReinVersion, ReinEffective, "reinstatement", "if all pass, the policy can be reinstated", checks, eligible, outcome, sub, kind, WindowEnds: deadline);
    }

    /// <summary>Applications still being underwritten that would replace the cover being reduced or cancelled (ALT-04).</summary>
    public static IReadOnlyList<DeskApplication> Replacements(DeskScenario sc) =>
        sc.Alteration is { } a
            ? sc.Applications.Where(x => x.Status == "Pending" && x.CoverText.Contains(a.Benefit, StringComparison.OrdinalIgnoreCase)).ToList()
            : [];

    public static ContractResult EvaluateAlteration(DeskScenario sc)
    {
        var a = sc.Alteration ?? throw new InvalidOperationException($"{sc.CaseNumber} isn't a request to reduce or cancel cover.");
        var replacing = Replacements(sc);
        var checks = new List<RuleCheck>
        {
            new("ALT-01", "cl. 11.1", "Requested by the policy owner?", "pass", $"Owner: {sc.Person.Name}", $"signed {DeskFmt.ShortYear(a.Signed)}"),
            new("ALT-02", "cl. 11.2", "No third-party interest?", a.InterestNoted is null ? "pass" : "fail",
                a.InterestNoted is null ? "None noted" : $"Noted: {a.InterestNoted}", a.InterestNoted is null ? null : "its written consent comes first"),
            new("ALT-03", "cl. 11.3", "When does it take effect?", "pass", $"From {DeskFmt.ShortYear(a.NextPremiumDue)}", "next premium due date"),
            new("ALT-04", "group guideline", "Not replacing cover still being underwritten?", replacing.Count == 0 ? "pass" : "warn",
                replacing.Count == 0 ? "None in either book" : $"{replacing[0].CoverText} pending", replacing.Count == 0 ? null : $"{replacing[0].Number} · {replacing[0].Book}"),
        };
        var eligible = a.InterestNoted is null;
        var (outcome, sub, kind) = !eligible
            ? ("Needs the interested party's consent", "hold the change until it consents in writing", "bad")
            : replacing.Count > 0
                ? ("Confirm with the adviser first", "the cover is being replaced by cover still being underwritten", "warn")
                : ("Can be changed", $"{a.Change.ToLowerInvariant()} from {DeskFmt.ShortYear(a.NextPremiumDue)}", "ok");
        return new(AltSet, AltVersion, AltEffective, "reducing or cancelling cover", "the owner's right, from the next premium due date", checks, eligible, outcome, sub, kind);
    }

    public static ContractResult Contract(DeskScenario sc, ScenarioItem item, WhatIf w) => item.RuleSet switch
    {
        GioSet => EvaluateGio(sc, w.Increase),
        ReinSet => EvaluateReinstatement(sc),
        AltSet => EvaluateAlteration(sc),
        _ => throw new ArgumentException($"{item.RuleSet} isn't a contractual rule set."),
    };

    // ── Guidelines: total cover across both books, FIN-NV, the treaty ──────

    public static Exposure TotalCover(DeskScenario sc, WhatIf w, DeskState? state = null)
    {
        var varied = state?.Variation is not null;
        var policy = state?.CurrentPolicy ?? sc.Policy;
        var sources = new List<CoverSource>
        {
            new("policy", policy.InForce || varied ? "Northvale Life policy" : "Northvale Life policy (to be reinstated)", Books.Northvale, policy.Life, "Policy admin (MCP)", true),
        };
        if (sc.Gio is not null && !varied)
            sources.Add(new("increase", "Insurability increase (this case)", Books.Northvale, w.Increase, $"Alteration form · {DeskFmt.Short(sc.Received)}", true));
        foreach (var g in sc.GroupCovers)
            sources.Add(new($"group:{g.Id}", $"Group cover · {g.Fund}", g.Book, w.GroupAt50 ? g.DeathTpd / 2 : g.DeathTpd,
                w.GroupAt50 ? $"{g.Fund} group policy (what-if: 50%)" : $"{g.Fund} group policy", true));
        foreach (var a in sc.Applications.Where(a => a.Status == "Pending" && a.Life > 0))
            sources.Add(new($"pending:{a.Number}", $"{a.Book} application (pending)", a.Book, a.Life, $"{a.Number} · {a.Book}", w.CountPending));

        var counted = sources.Where(s => s.Counted && s.Amount > 0).ToList();
        var total = counted.Sum(s => s.Amount);
        var northvale = counted.Where(s => s.Book == Books.Northvale).Sum(s => s.Amount);
        return new(total, sources, counted.Count, counted.Select(s => s.Book).Distinct().Count(), northvale);
    }

    public static GuidelineResult EvaluateGuidelines(DeskScenario sc, WhatIf w, DeskState? state = null)
    {
        var exposure = TotalCover(sc, w, state);
        var age = sc.Age;
        var multiple = Multiple(FinNorthvaleLive, age);
        var limit = multiple * sc.Person.Income;
        var over = Math.Max(0, exposure.Total - limit);
        var autoLimit = DeskSeed.TreatyNorthvale.AutoLimit;
        var treatyInside = exposure.NorthvaleTotal <= autoLimit;
        var aboveTreaty = Math.Max(0, exposure.NorthvaleTotal - autoLimit);
        var checks = new List<RuleCheck>
        {
            new("EXP-01", "EXP v1.0", "Total life cover on this life", "info", DeskFmt.Compact(exposure.Total),
                $"{exposure.SourceCount} source{(exposure.SourceCount == 1 ? "" : "s")}, {exposure.Entities} entit{(exposure.Entities == 1 ? "y" : "ies")}"),
            new("FIN-NV-03", $"FIN-NV {FinNorthvaleLive.Version}", $"Within {multiple} × income?", over > 0 ? "warn" : "pass",
                over > 0 ? $"Over by {DeskFmt.Compact(over)}" : $"{DeskFmt.Compact(exposure.Total)} of {DeskFmt.Compact(limit)}",
                $"limit {DeskFmt.Compact(limit)}"),
            new("TRT-NV-2012", "TRT-NV-2012 v6", "Within treaty auto limit?", treatyInside ? "pass" : "warn",
                $"{DeskFmt.Compact(exposure.NorthvaleTotal)} of {DeskFmt.Compact(autoLimit)}", "Northvale Life only"),
        };

        var pendingCounted = exposure.Sources.Any(s => s.Kind == "pending" && s.Counted);
        var (outcome, sub, kind) = over > 0 && pendingCounted
            ? ("Refer exposure", "to linked Caldova Life case", "warn")
            : over > 0 ? ("Above the guideline", "underwriter's judgement · document the need", "warn")
            : !treatyInside ? ("Refer to the reinsurer", $"{DeskFmt.Compact(aboveTreaty)} above Reinsurer A's automatic limit", "warn")
            : ("No exposure issue", "every guideline check passes", "ok");
        return new(checks, exposure, multiple, limit, over, treatyInside, aboveTreaty, outcome, sub, kind);
    }

    /// <summary>A contractual item's two lanes (contract and guidelines), the inputs traced to their sources, and what-if hints.</summary>
    public static EngineResult Evaluate(DeskScenario sc, ScenarioItem item, WhatIf w, DeskState? state = null)
    {
        var contract = Contract(sc, item, w);
        var g = EvaluateGuidelines(sc, w, state);
        var policyLife = g.Exposure.Sources.First(s => s.Key == "policy").Amount;
        var inputs = new List<InputTrace>();
        if (sc.Gio is { } gio && item.RuleSet == GioSet)
        {
            inputs.Add(new(gio.Event switch { var e when e.StartsWith("Home") => "Settlement date", var e when e.StartsWith("Birth") => "Date of birth (child)", var e when e.StartsWith("Marriage") => "Date of marriage", _ => "Event date" },
                DeskFmt.ShortYear(gio.EventDate), gio.Evidence));
            inputs.Add(new("Declared income", DeskFmt.Money(sc.Person.Income), $"Alteration form · {DeskFmt.Short(sc.Received)}"));
            inputs.Add(new("Age", $"{sc.Age}", "Customer record · date of birth"));
        }
        else if (sc.Reinstatement is { } r)
        {
            inputs.Add(new("Lapse date", DeskFmt.ShortYear(r.LapsedOn), $"Policy admin (MCP) · {r.LapseReason}"));
            inputs.Add(new("Unpaid premiums paid", DeskFmt.Money(r.ArrearsPaid), $"Premium receipt · {DeskFmt.Short(r.ArrearsPaidOn)}"));
            inputs.Add(new("Personal statement", $"signed {DeskFmt.ShortYear(r.StatementSigned)}", "Reinstatement request p.2"));
            inputs.Add(new("Declared income", DeskFmt.Money(sc.Person.Income), $"Reinstatement request · {DeskFmt.Short(sc.Received)}"));
            inputs.Add(new("Age", $"{sc.Age}", "Customer record · date of birth"));
        }
        else if (sc.Alteration is { } alt && item.RuleSet == AltSet)
        {
            inputs.Add(new("Change requested", $"{alt.Change} ({DeskFmt.Money(alt.Amount)})", $"Alteration form · {DeskFmt.Short(sc.Received)}"));
            inputs.Add(new("Signed by", $"{sc.Person.Name} (owner)", $"Alteration form · {DeskFmt.ShortYear(alt.Signed)}"));
            inputs.Add(new("Interest noted", alt.InterestNoted ?? "None", "Policy admin (MCP)"));
            inputs.Add(new("Next premium due", DeskFmt.ShortYear(alt.NextPremiumDue), "Policy schedule"));
            foreach (var app in Replacements(sc))
                inputs.Add(new("Application still being underwritten", $"{app.CoverText} · {app.Route}", $"{app.Number} · {app.Book} (summary)"));
        }
        inputs.Add(new("Northvale Life cover", DeskFmt.Money(policyLife), "Policy admin (MCP)"));
        foreach (var s in g.Exposure.Sources.Where(s => s.Kind == "group"))
            inputs.Add(new("Group cover", DeskFmt.Money(s.Amount) + (w.GroupAt50 ? " (50%)" : ""), s.Source.Replace(" (what-if: 50%)", "")));
        foreach (var s in g.Exposure.Sources.Where(s => s.Kind == "pending"))
            inputs.Add(new("Pending application", w.CountPending ? DeskFmt.Money(s.Amount) : "not counted", s.Source));
        foreach (var c in sc.Claims.Where(c => c.Open))
            inputs.Add(new("Claim in progress", $"{c.Type} · {c.Duration}", $"{c.Id} · {c.Book} (summary)"));

        var hints = new List<string>();
        var pending = g.Exposure.Sources.Where(s => s.Kind == "pending").Sum(s => s.Amount);
        if (pending > 0)
        {
            if (w.CountPending && g.Over > 0)
            {
                var without = g.Exposure.Total - pending;
                hints.Add(without <= g.Limit
                    ? $"without the pending application, total cover is {DeskFmt.Compact(without)} and every check passes."
                    : $"even without the pending application, total cover is {DeskFmt.Compact(without)}, above the guideline of {DeskFmt.Compact(g.Limit)}.");
            }
            else if (!w.CountPending)
                hints.Add($"counting the pending application adds {DeskFmt.Compact(pending)}, taking total cover to {DeskFmt.Compact(g.Exposure.Total + pending)} against a guideline of {DeskFmt.Compact(g.Limit)}.");
        }
        if (contract.RuleSet == GioSet)
        {
            if (contract.Checks.Any(c => c.Id == "GIO-05" && c.Result == "fail") && contract.WindowEnds is { } ends)
                hints.Add($"the option can be used once the claim closes, until {DeskFmt.Date(ends)}; after that the increase needs full underwriting.");
            if (contract.Checks.Any(c => c.Id == "GIO-02" && c.Result == "fail") && contract.WindowEnds is { } ended)
                hints.Add($"the option's 90-day window ended on {DeskFmt.Date(ended)}, so the increase can only be considered with full underwriting — the other conditions don't change that.");
            else
            {
                var ask = GioCap + 100_000m;
                hints.Add(w.Increase > GioCap
                    ? $"asking for {DeskFmt.Compact(w.Increase)} splits it: {DeskFmt.Compact(GioCap)} under the option, {DeskFmt.Compact(w.Increase - GioCap)} fully underwritten."
                    : $"asking for {DeskFmt.Compact(ask)} would split it: {DeskFmt.Compact(GioCap)} under the option, {DeskFmt.Compact(ask - GioCap)} fully underwritten.");
            }
        }
        if (contract.RuleSet == ReinSet && contract.WindowEnds is { } deadline)
            hints.Add(sc.Received <= deadline
                ? $"the policy can be reinstated until {DeskFmt.Date(deadline)}, 12 months from the lapse; after that a new application is needed."
                : $"the 12-month window ended on {DeskFmt.Date(deadline)}: reinstating now is an exception to the policy terms, which only the Chief Underwriter can approve.");
        if (contract.RuleSet == AltSet && sc.Alteration is { } change)
            hints.Add(Replacements(sc).Count > 0
                ? $"if the new cover is accepted on standard terms, the {change.Benefit.ToLowerInvariant()} cover can be cancelled from the next premium due date after the adviser confirms; if it comes with an exclusion or isn't accepted, cancelling now would leave {sc.Person.Him} without that cover."
                : $"the change takes effect from {DeskFmt.Date(change.NextPremiumDue)}; cover that's reduced or cancelled can only be restored with full underwriting.");
        if (!g.TreatyInside)
            hints.Add($"Northvale cover above {DeskFmt.Compact(DeskSeed.TreatyNorthvale.AutoLimit)} goes to Reinsurer A for facultative cover: {DeskFmt.Compact(g.AboveTreaty)} here, so the Chief Underwriter co-signs.");
        return new(contract, g, inputs, hints, w);
    }

    // ── Judgement rule sets ─────────────────────────────────────────────────

    public static string BuildBandNorthvale(decimal bmi) => bmi switch
    {
        < 18.5m => "under 18.5: refer",
        < 30m => "18.5–29.9: standard",
        < 33m => "30–32.9: +25%",
        < 37m => "33–36.9: +50%",
        < 40m => "37–39.9: +75%",
        _ => "40 or more: refer",
    };

    /// <summary>Caldova Life's build bands, as in the underwriting manual.</summary>
    public static string BuildBandCaldova(decimal bmi) => bmi switch
    {
        < 32.5m => "18.5–32.4: standard",
        < 35m => "32.5–34.9: +25%",
        < 40m => "35–39.9: +50%",
        _ => "40 or more: +100%",
    };

    /// <summary>Evaluates a judgement rule set (MSK, BUILD, SMK, CVS, PUR, MH, END or OCC) on the case's facts, in both books' manuals.</summary>
    public static JudgementEval? Judgement(DeskScenario sc, string ruleSet)
    {
        var set = ruleSet.Trim().ToUpperInvariant();
        if ((set.Contains("MSK") || set.Contains("BACK")) && sc.Msk is { } m)
        {
            var years = sc.Received.Year - m.LastEpisodeYear;
            var monthsFree = MonthsBetween(new DateOnly(m.LastEpisodeYear, m.LastEpisodeMonth, 1), sc.Received);
            var nv = years >= 5 && !m.CurrentTreatment ? "Consider removing the exclusion" : "Keep the exclusion";
            var cl = monthsFree >= 36 ? "Standard terms (no exclusion)" : monthsFree >= 12 ? "Lumbar spine exclusion" : "Postpone TPD";
            return new("MSK", "v1.8",
            [
                new("Last episode", DeskFmt.Month(new DateOnly(m.LastEpisodeYear, m.LastEpisodeMonth, 1)), "GP p.2 · physio p.1"),
                new("Years since", $"{years}", "Rules engine"),
                new("Current treatment", m.CurrentTreatment ? "Yes" : "None", "GP p.2"),
                new("Imaging since", m.ImagingSince ? "Yes" : "None", "GP p.2"),
                new("Duties", m.FullDuties ? "Full" : "Restricted", "GP p.2"),
            ], "NV-2012 · MSK-07", nv, "CL-2023 · MSK-04", cl);
        }
        if ((set.Contains("BUILD") || set.Contains("BMI")) && sc.Build is { } b)
        {
            var then = Bmi(b.WeightAtIssue, sc.Person.HeightCm);
            var now = Bmi(sc.Person.WeightKg, sc.Person.HeightCm);
            var nvNow = BuildBandNorthvale(now);
            return new("BUILD", "v2.0",
            [
                new("BMI at issue", $"{then}", "Policy schedule"),
                new("BMI now", $"{now}", $"GP-measured {DeskFmt.ShortYear(b.Measured)}"),
                new("Band now (Northvale)", nvNow, "BUILD-NV-02"),
                new("Months since the loss began", $"{b.MonthsSinceLoss}", "GP p.1"),
            ], "BUILD-NV-02", nvNow.EndsWith("standard", StringComparison.Ordinal) ? "Remove the loading (standard build)" : $"Rate at {nvNow}",
               "CL-2023 · BUILD-01", BuildBandCaldova(now).EndsWith("standard", StringComparison.Ordinal) ? "Standard (gives the same result)" : BuildBandCaldova(now));
        }
        if ((set.Contains("SMK") || set.Contains("SMOK")) && sc.Smoker is { } s)
        {
            var months = MonthsBetween(s.QuitDate, sc.Received);
            var ok = months >= 12 && s.Cotinine.Equals("Negative", StringComparison.OrdinalIgnoreCase) && !s.NicotineSinceQuit;
            return new("SMK", "v1.4",
            [
                new("Quit date", DeskFmt.ShortYear(s.QuitDate), "Alteration form p.2 · GP letter p.1"),
                new("Months nicotine-free", $"{months}", "Rules engine"),
                new("Cotinine test", $"{s.Cotinine} ({DeskFmt.ShortYear(s.CotinineOn)})", "Cotinine test p.1"),
                new("Nicotine since quitting", s.NicotineSinceQuit ? "Yes" : "None declared", "Alteration form p.2"),
            ], "NV-2012 · SMK-03", ok ? $"Non-smoker rates from the next anniversary ({DeskFmt.ShortYear(sc.NextAnniversary)})" : "Keep smoker rates",
               "CL-2023 · SMK-01", ok ? "Non-smoker rates (gives the same result)" : "Smoker rates");
        }
        if ((set.Contains("CVS") || set.Contains("BLOOD") || set.Contains("PRESSURE")) && sc.BloodPressure is { } bp)
        {
            var nv = bp.Systolic < 140 && bp.Diastolic < 90 && bp.Medications <= 2 && !bp.OrganDamage ? "+25% loading on life and TPD"
                : bp.Systolic < 160 && bp.Diastolic < 100 ? "+50% loading on life and TPD" : "Postpone";
            var cl = bp.Systolic < 140 && bp.Diastolic < 90 && !bp.OrganDamage ? "+25% (gives the same result)"
                : bp.Systolic < 160 && bp.Diastolic < 100 ? "+50%" : "Postpone until controlled";
            return new("CVS", "v2.1",
            [
                new("Diagnosed", DeskFmt.Month(bp.Diagnosed), "GP p.1"),
                new("Average reading", $"{bp.Systolic}/{bp.Diastolic}", "GP p.1"),
                new("Medications", $"{bp.Medications}", "GP p.1"),
                new("Organ damage", bp.OrganDamage ? "Yes" : "None (kidney, urine, ECG normal)", "GP p.1"),
            ], "NV-2012 · CVS-03", nv, "CL-2023 · CVS-02", cl);
        }
        if ((set.Contains("PUR") || set.Contains("DIV")) && sc.Diving is { } d)
        {
            var ok = d.DeepestNowM <= 40 && !d.Technical;
            return new("PUR", "v1.7",
            [
                new("Deepest dive before", $"{d.DeepestBeforeM} m", "Pursuits questionnaire p.1"),
                new($"Deepest dive since {d.RecreationalSince}", $"{d.DeepestNowM} m", "Dive log p.1"),
                new("Technical, cave or wreck diving", d.Technical ? "Yes" : "None", "Pursuits questionnaire p.1"),
                new("Incidents", d.Incidents ? "Yes" : "None", "Dive log p.1"),
            ], "NV-2012 · PUR-04", ok ? "Remove the exclusion (standard terms)" : "Keep the exclusion",
               "CL-2023 · PUR-02", d.DeepestNowM <= 40 ? "Standard (gives the same result)" : "Questionnaire and refer");
        }
        if ((set.Contains("PUR") || set.Contains("AVI") || set.Contains("FLY") || set.Contains("PILOT")) && sc.Aviation is { } av)
        {
            var ok = av.HoursNow >= 100 && !av.Aerobatics;
            return new("PUR", "v1.7",
            [
                new("Licence", $"{av.Licence} (since {DeskFmt.Month(av.Licensed)})", "Pilot logbook p.1"),
                new("Hours at issue", $"{av.HoursAtIssue}", "Aviation questionnaire p.1"),
                new("Hours now, as pilot in command", $"{av.HoursNow}", "Pilot logbook p.1"),
                new("Aerobatic, display or experimental flying", av.Aerobatics ? "Yes" : "None", "Aviation questionnaire p.1"),
                new("Incidents", av.Incidents ? "Yes" : "None", "Pilot logbook p.1"),
            ], "NV-2012 · PUR-07", ok ? "Remove the exclusion (standard terms)" : "Keep the exclusion",
               "CL-2023 · PUR-05", ok ? "Standard (gives the same result)" : "Aviation exclusion or a per mille loading");
        }
        if ((set.Contains("MH") || set.Contains("MENTAL")) && sc.MentalHealth is { } mh)
        {
            var months = MonthsBetween(mh.TreatmentEnded, sc.Received);
            var nvOk = months >= 36 && mh.Episodes <= 1 && !mh.Hospitalised && !mh.CurrentTreatment && !mh.TimeOffSince && mh.FullDuties;
            var clOk = months >= 24 && !mh.CurrentTreatment && !mh.TimeOffSince;
            return new("MH", "v1.3",
            [
                new("Condition", mh.Condition, "GP p.1"),
                new("Episodes", mh.Episodes == 1 ? $"One ({mh.EpisodeYear})" : $"{mh.Episodes} (first {mh.EpisodeYear})", "GP p.1"),
                new("Treatment ended", DeskFmt.Month(mh.TreatmentEnded), "GP p.1"),
                new("Years without treatment", $"{months / 12}", "Rules engine"),
                new("Hospital admission", mh.Hospitalised ? "Yes" : "None", "GP p.1"),
                new("Time off work for it since", mh.TimeOffSince ? "Yes" : "None", "GP p.1 · alteration form p.2"),
                new("Duties", mh.FullDuties ? "Full" : "Restricted", "GP p.1"),
            ], "NV-2012 · MH-04", nvOk ? "Remove the exclusion (standard terms)" : "Keep the exclusion",
               "CL-2023 · MH-02", clOk ? "Standard terms (gives the same result)" : "Exclusion on TPD and income protection");
        }
        if ((set.Contains("END") || set.Contains("DIAB")) && sc.Diabetes is { } dm)
        {
            static string Band(decimal a, bool controlled2y) =>
                a < 7.0m && controlled2y ? "+50%" : a < 8.0m ? "+100%" : a < 9.0m ? "+150%" : "refer";
            var refer = dm.Insulin || dm.Complications;
            var remission = !refer && dm.HbA1cAverage < 6.0m && dm.Treatment.StartsWith("None", StringComparison.OrdinalIgnoreCase) && dm.MonthsUnder7 >= 24;
            var band = Band(dm.HbA1cAverage, dm.MonthsUnder7 >= 24);
            var nv = refer || band == "refer" ? "Refer (postpone or decline)" : remission ? "Standard terms (remission)" : $"{band} on life, TPD and trauma";
            var cl = refer || band == "refer" ? "Refer" : remission ? "Standard (gives the same result)" : $"{band} (gives the same result)";
            return new("END", "v1.5",
            [
                new("Diagnosed", DeskFmt.Month(dm.Diagnosed), "GP p.1"),
                new("HbA1c at issue", $"{dm.HbA1cAtIssue:0.0}%", "Original underwriting file"),
                new("Average HbA1c", $"{dm.HbA1cAverage:0.0}% over {dm.MonthsUnder7} months", "Pathology p.1"),
                new("Treatment", dm.Treatment, "GP p.1"),
                new("Insulin", dm.Insulin ? "Yes" : "No", "GP p.1"),
                new("Complications", dm.Complications ? "Yes" : "None (eyes, kidneys, feet)", "GP p.1"),
            ], "NV-2012 · END-02", nv, "CL-2023 · END-01", cl);
        }
        if ((set.Contains("OCC") || set.Contains("OCCUP")) && sc.Occupation is { } o)
        {
            var months = MonthsBetween(o.StartedNewRole, sc.Received);
            var cls = months < 6 || !o.EmployerConfirms ? null : o.DeskPercent >= 80 && !o.ManualWork ? "A" : o.DeskPercent >= 75 ? "B" : null;
            return new("OCC", "v2.2",
            [
                new("Occupation at issue", $"{o.From} (class {o.FromClass})", "Policy schedule"),
                new("Occupation now", o.To, "Employer letter p.1"),
                new("In the new role", $"{months} months (since {DeskFmt.Month(o.StartedNewRole)})", "Employer letter p.1"),
                new("At a desk", $"{o.DeskPercent}% of the time", "Employer letter p.1 · alteration form p.2"),
                new("Manual work", o.ManualWork ? "Yes" : "None (site inspections only)", "Employer letter p.1"),
                new("Confirmed by the employer", o.EmployerConfirms ? "Yes" : "No", "Employer letter p.1"),
            ], "NV-2012 · OCC-03",
               cls is null ? $"Keep class {o.FromClass} for now" : $"Reclassify to class {cls} from the next anniversary ({DeskFmt.ShortYear(sc.NextAnniversary)})",
               "CL-2023 · OCC-01", cls is null ? $"Class {o.FromClass}" : $"Class {cls} (gives the same result)");
        }
        return null;
    }

    // ── Rules studio: tests and impact simulation ──────────────────────────

    public static TestRun RunTests(FinTable draft, DateTimeOffset at) =>
        new(at, draft.Version, DeskSeed.TestCases.Select(t =>
        {
            var total = t.Policies + t.Group + t.Pending;
            var limit = Multiple(draft, t.Age) * (t.Income + t.SecondIncome);
            var actual = total <= limit ? "Within" : "Over";
            return new TestOutcome(t, actual, actual == t.Expected);
        }).ToList());

    public static SimulationRun Simulate(FinTable live, FinTable draft, DateTimeOffset at)
    {
        static bool Within(FinTable t, int age, decimal income, decimal total) => total <= Multiple(t, age) * income;
        var rulesCases = DeskScenarios.All.Where(s => s.RulesChange).Select(s => s.CaseNumber).ToHashSet();
        var changedPast = DeskSeed.PastFinancialDecisions.Count(d => Within(live, d.Age, d.Income, d.TotalLife) != Within(draft, d.Age, d.Income, d.TotalLife));
        var changes = DeskSeed.OpenCases
            .Where(c => Within(live, c.Age, c.Income, c.TotalLife) != Within(draft, c.Age, c.Income, c.TotalLife))
            .Select(c => new SimChange(c.Case, c.Life,
                Within(live, c.Age, c.Income, c.TotalLife) ? "Within" : "Over",
                Within(draft, c.Age, c.Income, c.TotalLife) ? "Within" : "Over",
                c.TotalLife - Multiple(live, c.Age) * c.Income))
            .OrderByDescending(c => rulesCases.Contains(c.Case)).ThenByDescending(c => c.OverNow)
            .ToList();
        return new(at, draft.Version, DeskSeed.PastFinancialDecisions.Count, changedPast, DeskSeed.OpenCases.Count, changes);
    }
}
