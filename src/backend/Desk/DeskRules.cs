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

public record GioResult(
    IReadOnlyList<RuleCheck> Checks, bool Eligible, decimal Requested, decimal UnderOption, decimal FullyUnderwritten,
    string Outcome, string OutcomeSub, string OutcomeKind);

public record CoverSource(string Key, string Label, string Book, decimal Amount, string Source, bool Counted);

public record Exposure(decimal Total, IReadOnlyList<CoverSource> Sources, int SourceCount, int Entities, decimal NorthvaleTotal);

public record GuidelineResult(
    IReadOnlyList<RuleCheck> Checks, Exposure Exposure, int Multiple, decimal Limit, decimal Over, bool TreatyInside,
    string Outcome, string OutcomeSub, string OutcomeKind);

/// <summary>The underwriter's what-if inputs on the decision logic screen.</summary>
public record WhatIf(bool CountPending = true, bool GroupAt50 = false, decimal Increase = 500_000m);

public record InputTrace(string Input, string Value, string Source);

public record EngineResult(GioResult Gio, GuidelineResult Guidelines, IReadOnlyList<InputTrace> Inputs, IReadOnlyList<string> Hints, WhatIf WhatIf);

public record MskResult(int YearsSince, bool NoTreatment, bool NoImaging, bool FullDuties, string NorthvaleOutcome, string CaldovaOutcome);

public record BuildResult(decimal Bmi2012, decimal BmiNow, string Band2012, string BandNow, string NorthvaleOutcome, string CaldovaOutcome);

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
/// guaranteed insurability option (contractual), the exposure, financial and
/// treaty guidelines, the musculoskeletal and build rules of both books, and the
/// financial guideline versions the rules studio edits. Same inputs, same answer,
/// every time — the agents explain these results, they never produce a figure.
/// Caldova Life's rows come from <see cref="UnderwritingManual"/>, so the
/// numbers live in one place.
/// </summary>
public static class DeskRules
{
    public const string GioSet = "NV-GIO-2012";
    public const string GioVersion = "v4.1";
    public static readonly DateOnly GioEffective = new(2024, 7, 1);
    public const decimal GioCap = 500_000m;
    public const int GioWindowDays = 90;
    public const int GioMaxAge = 55;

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

    public static int AishaAge => AgeAt(DeskSeed.Aisha.DateOfBirth, DeskSeed.Received);

    public static decimal Bmi(decimal kg, int cm)
    {
        var m = cm / 100m;
        return Math.Round(kg / (m * m), 1, MidpointRounding.AwayFromZero);
    }

    // ── The rules, as data ──────────────────────────────────────────────────

    public static readonly IReadOnlyList<RuleDef> GioRules =
    [
        new("GIO-01", "cl. 9.2", "Qualifying event? The life insured has a qualifying life event: marriage or a new de facto relationship, the birth or adoption of a child, a home purchase with a new or increased mortgage, a child starting secondary school, divorce or separation, or the death of a spouse.", Books.Northvale, GioVersion),
        new("GIO-02", "cl. 9.3", "Within 90 days? The request is made within 90 days of the event (counting the day of the event).", Books.Northvale, GioVersion),
        new("GIO-03", "cl. 9.4", "Within per-event cap? The increase is no more than $500,000 for each event; anything above the cap is fully underwritten.", Books.Northvale, GioVersion),
        new("GIO-04", "cl. 9.5", "Under age 55? The life insured is under 55 on the date of the request.", Books.Northvale, GioVersion),
        new("GIO-05", "cl. 9.6", "No claim in progress? No claim is in progress on the life insured.", Books.Northvale, GioVersion),
        new("GIO-06", "cl. 9.7", "Same terms: an increase under the option takes the terms of the existing cover (loadings and exclusions continue unless reviewed).", Books.Northvale, GioVersion),
    ];

    public static readonly IReadOnlyList<RuleDef> GuidelineRules =
    [
        new("EXP-01", "EXP v1.0", "Total life cover on this life: count all life cover on the person across both books — policies in force, the increase requested, group cover in full and applications not yet decided.", Books.Group, "v1.0"),
        new("FIN-NV-03", "FIN-NV v3.0", "Within the income multiple? Total life cover on the life is within the Northvale financial guideline's multiple of income for the age band (18–29: 20 ×, 30–39: 15 ×, 40–49: 12 ×, 50–59: 8 ×, 60+: 5 ×). Guidelines inform the underwriter; they don't override the contract.", Books.Northvale, "v3.0"),
        new("TRT-NV-2012", "TRT-NV-2012 v6", "Within the treaty's automatic limit? Northvale life cover on the life is within Reinsurer A's automatic acceptance limit of $2,500,000; Northvale retains $500,000.", Books.Northvale, "v6"),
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

    public static IEnumerable<RuleDef> AllRules => GioRules.Concat(GuidelineRules).Concat(MskRules).Concat(BuildRules);

    /// <summary>Finds a rule by id, accepting "MSK-07", "NV-2012 MSK-07", "NV-2012 · MSK-07", "GIO-01" and so on.</summary>
    public static RuleDef? Lookup(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var key = Norm(id);
        return AllRules.FirstOrDefault(r => Norm(r.Id) == key)
            ?? AllRules.FirstOrDefault(r => Norm(r.Id).EndsWith(key, StringComparison.Ordinal) || key.EndsWith(Norm(r.Id), StringComparison.Ordinal));
    }

    private static string Norm(string s) => new string(s.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Rule ids an agent may cite (plus ranges like "GIO-01–05" and rule set ids like "MSK" or "TRT-NV-2012").</summary>
    public static bool IsKnownRule(string cite)
    {
        var c = cite.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(c, @"^GIO-0[1-6]\s*[–-]\s*0?[1-6]$")) return true;
        if (c.Equals("NV-GIO-2012", StringComparison.OrdinalIgnoreCase) || c.StartsWith("FIN-NV", StringComparison.OrdinalIgnoreCase) || c.StartsWith("FIN-CL", StringComparison.OrdinalIgnoreCase)) return true;
        if (c.ToUpperInvariant() is "MSK" or "BUILD" or "EXP" or "TRT-NV-2012" or "TRT-CL-2023") return true;
        return Lookup(c) is not null;
    }

    public static IReadOnlyList<RuleSetInfo> RuleSets(DeskState state) =>
    [
        new("FIN-NV", "financial guideline", Books.Northvale, state.Draft is null ? FinNorthvaleLive.Version : $"{FinNorthvaleLive.Version} / draft {state.Draft.Version}", GuidelineRules.Where(r => r.Id == "FIN-NV-03").ToList()),
        new("FIN-CL", "financial guideline", Books.Caldova, FinCaldova.Version, GuidelineRules.Where(r => r.Id == "FIN-CL").ToList()),
        new(GioSet, "insurability option", Books.Northvale, GioVersion, GioRules),
        new("TRT-NV-2012", "treaty limits", "Reinsurer A", "v6", GuidelineRules.Where(r => r.Id == "TRT-NV-2012").ToList()),
        new("TRT-CL-2023", "treaty limits", "Southern Cross Re", "v2", GuidelineRules.Where(r => r.Id == "TRT-CL-2023").ToList()),
        new("MSK", "musculoskeletal referral", "Both books", "v1.8", MskRules),
        new("BUILD", "build and BMI", "Both books", "v2.0", BuildRules),
        new("EXP", "exposure across the group", "Both books", "v1.0", GuidelineRules.Where(r => r.Id == "EXP-01").ToList()),
    ];

    // ── Evaluation ──────────────────────────────────────────────────────────

    public static GioResult EvaluateGio(decimal increase)
    {
        var age = AishaAge;
        var days = DeskSeed.Received.DayNumber - DeskSeed.HomeSettled.DayNumber + 1;
        var underOption = Math.Min(increase, GioCap);
        var extra = Math.Max(0, increase - GioCap);
        var checks = new List<RuleCheck>
        {
            new("GIO-01", "cl. 9.2", "Qualifying event?", "pass", "Home purchase", $"settled {DeskFmt.ShortYear(DeskSeed.HomeSettled)}"),
            new("GIO-02", "cl. 9.3", "Within 90 days?", days <= GioWindowDays ? "pass" : "fail", $"{days} days"),
            new("GIO-03", "cl. 9.4", "Within per-event cap?", extra == 0 ? "pass" : "warn",
                extra == 0 ? $"{DeskFmt.Compact(increase)} of {DeskFmt.Compact(GioCap)}" : $"{DeskFmt.Compact(increase)} asked · cap {DeskFmt.Compact(GioCap)}"),
            new("GIO-04", "cl. 9.5", $"Under age {GioMaxAge}?", age < GioMaxAge ? "pass" : "fail", $"Age {age}"),
            new("GIO-05", "cl. 9.6", "No claim in progress?", DeskSeed.Claim.Status == "Closed" ? "pass" : "fail", "None open"),
        };
        var contractual = checks.Where(c => c.Id != "GIO-03").All(c => c.Result == "pass");
        if (increase <= 0)
            return new(checks, false, increase, 0, 0, "Nothing requested", "set the increase to test the option", "info");
        if (!contractual)
            return new(checks, false, increase, 0, increase, "Not eligible under the option", "underwrite the increase in full", "bad");
        if (extra > 0)
            return new(checks, true, increase, underOption, extra, "Eligible up to the cap",
                $"{DeskFmt.Compact(underOption)} under the option · {DeskFmt.Compact(extra)} fully underwritten", "warn");
        return new(checks, true, increase, underOption, 0, "Eligible", "Approve the increase", "ok");
    }

    public static Exposure TotalCover(WhatIf w, DeskState? state = null)
    {
        var varied = state?.Variation is not null;
        var policyLife = state?.CurrentPolicy.Benefits.First(b => b.Name == "Life").SumInsured ?? DeskSeed.Policy.Benefits[0].SumInsured;
        var groupAmount = w.GroupAt50 ? DeskSeed.Group.DeathTpd / 2 : DeskSeed.Group.DeathTpd;
        var sources = new List<CoverSource>
        {
            new("policy", "Northvale Life policy", Books.Northvale, policyLife, "Policy admin (MCP)", true),
        };
        if (!varied)
            sources.Add(new("increase", "Insurability increase (this case)", Books.Northvale, w.Increase, "Alteration form · 24 Nov", true));
        sources.Add(new("group", $"Group cover · {DeskSeed.Group.Fund}", Books.Caldova, groupAmount,
            w.GroupAt50 ? $"{DeskSeed.Group.Fund} group policy (what-if: 50%)" : $"{DeskSeed.Group.Fund} group policy", true));
        sources.Add(new("pending", "Caldova Life application (pending)", Books.Caldova, DeskSeed.Application.Life,
            $"{DeskSeed.ApplicationNumber} · Caldova Life", w.CountPending));

        var counted = sources.Where(s => s.Counted && s.Amount > 0).ToList();
        var total = counted.Sum(s => s.Amount);
        var northvale = counted.Where(s => s.Book == Books.Northvale).Sum(s => s.Amount);
        return new(total, sources, counted.Count, counted.Select(s => s.Book).Distinct().Count(), northvale);
    }

    public static GuidelineResult EvaluateGuidelines(WhatIf w, DeskState? state = null)
    {
        var exposure = TotalCover(w, state);
        var age = AishaAge;
        var multiple = Multiple(FinNorthvaleLive, age);
        var limit = multiple * DeskSeed.Aisha.Income;
        var over = Math.Max(0, exposure.Total - limit);
        var treatyInside = exposure.NorthvaleTotal <= DeskSeed.TreatyNorthvale.AutoLimit;
        var checks = new List<RuleCheck>
        {
            new("EXP-01", "EXP v1.0", "Total life cover on this life", "info", DeskFmt.Compact(exposure.Total),
                $"{exposure.SourceCount} sources, {exposure.Entities} entit{(exposure.Entities == 1 ? "y" : "ies")}"),
            new("FIN-NV-03", $"FIN-NV {FinNorthvaleLive.Version}", $"Within {multiple} × income?", over > 0 ? "warn" : "pass",
                over > 0 ? $"Over by {DeskFmt.Compact(over)}" : $"{DeskFmt.Compact(exposure.Total)} of {DeskFmt.Compact(limit)}",
                $"limit {DeskFmt.Compact(limit)}"),
            new("TRT-NV-2012", "TRT-NV-2012 v6", "Within treaty auto limit?", treatyInside ? "pass" : "warn",
                $"{DeskFmt.Compact(exposure.NorthvaleTotal)} of {DeskFmt.Compact(DeskSeed.TreatyNorthvale.AutoLimit)}", "Northvale Life only"),
        };

        var pendingCounted = exposure.Sources.Any(s => s.Key == "pending" && s.Counted);
        var (outcome, sub, kind) = over > 0 && pendingCounted
            ? ("Refer exposure", "to linked Caldova Life case", "warn")
            : over > 0 ? ("Above the guideline", "underwriter's judgement · document the need", "warn")
            : !treatyInside ? ("Refer to the reinsurer", "outside Reinsurer A's automatic limit", "warn")
            : ("No exposure issue", "every guideline check passes", "ok");
        return new(checks, exposure, multiple, limit, over, treatyInside, outcome, sub, kind);
    }

    public static EngineResult Evaluate(WhatIf w, DeskState? state = null)
    {
        var gio = EvaluateGio(w.Increase);
        var g = EvaluateGuidelines(w, state);
        var inputs = new List<InputTrace>
        {
            new("Settlement date", DeskFmt.ShortYear(DeskSeed.HomeSettled), "Contract of sale · adviser upload"),
            new("Declared income", DeskFmt.Money(DeskSeed.Aisha.Income), "Alteration form · 24 Nov"),
            new("Age", $"{AishaAge}", "Customer record · date of birth"),
            new("Northvale Life cover", DeskFmt.Money(g.Exposure.Sources.First(s => s.Key == "policy").Amount), "Policy admin (MCP)"),
            new("Group cover", DeskFmt.Money(g.Exposure.Sources.First(s => s.Key == "group").Amount) + (w.GroupAt50 ? " (50%)" : ""), $"{DeskSeed.Group.Fund} group policy"),
            new("Pending application", w.CountPending ? DeskFmt.Money(DeskSeed.Application.Life) : "not counted", $"{DeskSeed.ApplicationNumber} · Caldova Life"),
        };

        var hints = new List<string>();
        var pending = DeskSeed.Application.Life;
        if (w.CountPending && g.Over > 0)
        {
            var without = g.Exposure.Total - pending;
            hints.Add(without <= g.Limit
                ? $"without the pending application, total cover is {DeskFmt.Compact(without)} and every check passes."
                : $"even without the pending application, total cover is {DeskFmt.Compact(without)}, above the guideline of {DeskFmt.Compact(g.Limit)}.");
        }
        else if (!w.CountPending)
            hints.Add($"counting the pending application adds {DeskFmt.Compact(pending)}, taking total cover to {DeskFmt.Compact(g.Exposure.Total + pending)} against a guideline of {DeskFmt.Compact(g.Limit)}.");
        var ask = GioCap + 100_000m;
        hints.Add(w.Increase > GioCap
            ? $"asking for {DeskFmt.Compact(w.Increase)} splits it: {DeskFmt.Compact(GioCap)} under the option, {DeskFmt.Compact(w.Increase - GioCap)} fully underwritten."
            : $"asking for {DeskFmt.Compact(ask)} would split it: {DeskFmt.Compact(GioCap)} under the option, {DeskFmt.Compact(ask - GioCap)} fully underwritten.");
        return new(gio, g, inputs, hints, w);
    }

    public static MskResult EvaluateMsk()
    {
        const int lastEpisodeYear = 2019;
        var years = DeskSeed.Received.Year - lastEpisodeYear;
        var monthsSymptomFree = (DeskSeed.Received.Year - 2019) * 12 + DeskSeed.Received.Month - 8;
        var nv = years >= 5 ? "Consider removing the exclusion" : "Keep the exclusion";
        var cl = monthsSymptomFree >= 36 ? "Standard terms (no exclusion)" : monthsSymptomFree >= 12 ? "Lumbar spine exclusion" : "Postpone TPD";
        return new(years, true, true, true, nv, cl);
    }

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

    public static BuildResult EvaluateBuild()
    {
        var then = Bmi(DeskSeed.Weight2012, DeskSeed.Aisha.HeightCm);
        var now = Bmi(DeskSeed.Aisha.WeightKg, DeskSeed.Aisha.HeightCm);
        var nvNow = BuildBandNorthvale(now);
        return new(then, now, BuildBandNorthvale(then), nvNow,
            nvNow.EndsWith("standard", StringComparison.Ordinal) ? "Remove the loading (standard build)" : $"Rate at {nvNow}",
            BuildBandCaldova(now).EndsWith("standard", StringComparison.Ordinal) ? "Standard (gives the same result)" : BuildBandCaldova(now));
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
        var changedPast = DeskSeed.PastFinancialDecisions.Count(d => Within(live, d.Age, d.Income, d.TotalLife) != Within(draft, d.Age, d.Income, d.TotalLife));
        var changes = DeskSeed.OpenCases
            .Where(c => Within(live, c.Age, c.Income, c.TotalLife) != Within(draft, c.Age, c.Income, c.TotalLife))
            .Select(c => new SimChange(c.Case, c.Life,
                Within(live, c.Age, c.Income, c.TotalLife) ? "Within" : "Over",
                Within(draft, c.Age, c.Income, c.TotalLife) ? "Within" : "Over",
                c.TotalLife - Multiple(live, c.Age) * c.Income))
            .OrderByDescending(c => c.Case == DeskSeed.CaseNumber).ThenByDescending(c => c.OverNow)
            .ToList();
        return new(at, draft.Version, DeskSeed.PastFinancialDecisions.Count, changedPast, DeskSeed.OpenCases.Count, changes);
    }
}
