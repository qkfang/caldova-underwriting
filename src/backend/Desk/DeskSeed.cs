using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>An outcome of a similar-decisions topic, with the label and colour the screens use.</summary>
public record TopicOutcome(string Outcome, string Label, string Colour);

/// <summary>A kind of past decision the similar-decisions search can find.</summary>
public record DecisionTopic(string Key, string Title, string Query, string Years, IReadOnlyList<TopicOutcome> Outcomes);

/// <summary>
/// Data shared by every scenario on the desk: the people, the two treaties,
/// past decisions (searched for similar decisions), and the rules studio's
/// open cases, past financial decisions and test cases. The scenarios
/// themselves are in <see cref="DeskScenarios"/>. Everything is fictional.
/// </summary>
public static class DeskSeed
{
    public const string Underwriter = "Sophie Turner";
    public const string UnderwriterRole = "Senior Underwriter";
    public const string UnderwriterInitials = "ST";
    public const string RulesOwner = "Grace Liu";
    public const string RulesOwnerRole = "Rules Owner";
    public const string RulesOwnerInitials = "GL";
    public const string ComplianceReviewer = "Quinn Harper";
    public const string ComplianceRole = "Underwriting Quality & Compliance Lead";
    public const string ChiefUnderwriter = "Helen Zhao";

    /// <summary>When the rules studio's FIN-NV alignment would take effect, if approved.</summary>
    public static readonly DateOnly ProposedEffective = new(2027, 2, 1);

    public static readonly DeskTreaty TreatyNorthvale = new(
        "TRT-NV-2012", "Northvale individual risk 2012", Books.Northvale, "Reinsurer A", 500_000m, 2_500_000m, "v6");

    /// <summary>Caldova Life's treaty: the Southern Cross Re limits from the underwriting manual.</summary>
    public static readonly DeskTreaty TreatyCaldova = new(
        "TRT-CL-2023", "Caldova individual risk 2023", Books.Caldova, "Southern Cross Re",
        UnderwritingManual.Retention["Life"], UnderwritingManual.AutomaticAcceptanceLimit["Life"], "v2");

    // ── Similar decisions ───────────────────────────────────────────────────

    public static readonly IReadOnlyList<DecisionTopic> Topics =
    [
        new("lumbar-exclusion", "Lumbar spine exclusion reviews (mechanical back pain)", "lumbar exclusion review", "2021–26",
        [
            new("Removed", "Exclusion removed", "#12a37a"),
            new("Narrowed", "Narrowed (e.g. surgery only)", "#d99a1c"),
            new("Kept", "Kept", "#d0473a"),
        ]),
        new("build-loading", "Build loading reviews after weight loss", "build loading review", "2022–26",
        [
            new("Removed", "Loading removed", "#12a37a"),
            new("Reduced with review", "Reduced, with a review", "#d99a1c"),
            new("Kept", "Kept", "#d0473a"),
        ]),
        new("smoker-status", "Changes to non-smoker rates (declaration and cotinine test)", "smoker status review", "2022–26",
        [
            new("Changed", "Changed to non-smoker rates", "#12a37a"),
            new("Deferred", "Deferred (nicotine within 12 months)", "#d99a1c"),
            new("Kept", "Kept smoker rates", "#d0473a"),
        ]),
        new("blood-pressure", "Treated high blood pressure (new business and reinstatements)", "treated blood pressure terms", "2022–26",
        [
            new("+25% loading", "+25% loading", "#12a37a"),
            new("+50% loading", "+50% loading", "#d99a1c"),
            new("Standard", "Standard terms", "#3d6fd9"),
            new("Postponed", "Postponed", "#d0473a"),
        ]),
        new("diving", "Scuba diving exclusion reviews", "diving exclusion review", "2021–26",
        [
            new("Removed", "Exclusion removed", "#12a37a"),
            new("Narrowed", "Narrowed", "#d99a1c"),
            new("Kept", "Kept", "#d0473a"),
        ]),
        new("aviation", "Private flying exclusion reviews", "aviation exclusion review", "2021–26",
        [
            new("Removed", "Exclusion removed", "#12a37a"),
            new("Deferred", "Reviewed again at 100 hours", "#d99a1c"),
            new("Kept", "Kept", "#d0473a"),
        ]),
        new("mental-health", "Mental health exclusion reviews (anxiety or depression)", "mental health exclusion review", "2021–26",
        [
            new("Removed", "Exclusion removed", "#12a37a"),
            new("Standard", "Standard terms (new cover)", "#3d6fd9"),
            new("Narrowed", "Narrowed to the condition treated", "#d99a1c"),
            new("Kept", "Kept", "#d0473a"),
        ]),
        new("diabetes", "Type 2 diabetes loading reviews", "diabetes loading review", "2022–26",
        [
            new("+50% loading", "Reduced to +50%", "#12a37a"),
            new("Removed", "Removed (remission)", "#3d6fd9"),
            new("Kept", "Kept", "#d0473a"),
            new("Referred", "Referred", "#d99a1c"),
        ]),
        new("occupation", "Occupation class reviews after a change of role", "occupation class review", "2022–26",
        [
            new("Class A", "Reclassified to class A (office)", "#12a37a"),
            new("Class B", "Reclassified to class B", "#3d6fd9"),
            new("Deferred", "Reviewed again at 6 months", "#d99a1c"),
            new("Kept", "Class kept", "#d0473a"),
        ]),
    ];

    public static DecisionTopic Topic(string key) => Topics.First(t => t.Key == key);

    /// <summary>The topic a free-text search is about, e.g. "lumbar exclusion review" → lumbar-exclusion.</summary>
    public static DecisionTopic? TopicFor(string? text)
    {
        var t = (text ?? "").ToLowerInvariant();
        if (t.Contains("mental") || t.Contains("anxiety") || t.Contains("depress") || t.Contains("psych")) return Topic("mental-health");
        if (t.Contains("diabet") || t.Contains("hba1c") || t.Contains("metformin") || t.Contains("glucose")) return Topic("diabetes");
        if (t.Contains("occupation") || t.Contains("duties") || t.Contains("reclass") || t.Contains("estimator")) return Topic("occupation");
        if (t.Contains("aviation") || t.Contains("flying") || t.Contains("pilot") || t.Contains("aircraft")) return Topic("aviation");
        if (t.Contains("lumbar") || t.Contains("back") || t.Contains("spine") || t.Contains("msk")) return Topic("lumbar-exclusion");
        if (t.Contains("build") || t.Contains("bmi") || t.Contains("weight")) return Topic("build-loading");
        if (t.Contains("smok") || t.Contains("nicotine") || t.Contains("cotinine") || t.Contains("vap") || t.Contains("tobacco")) return Topic("smoker-status");
        if (t.Contains("blood") || t.Contains("pressure") || t.Contains("hypertens") || t.Contains("cvs") || t.Contains("reinstat")) return Topic("blood-pressure");
        if (t.Contains("div") || t.Contains("scuba") || t.Contains("pursuit")) return Topic("diving");
        return null;
    }

    public static IReadOnlyList<PastDecision> Decisions(string topic) => PastDecisions.Where(d => d.Topic == topic).ToList();

    public static readonly IReadOnlyList<PastDecision> PastDecisions =
    [
        // Lumbar exclusion reviews across both books, 2021–26.
        new("UW-2021-0418", 2021, Books.Northvale, "lumbar-exclusion", "Removed", "Mechanical low back strain 2013, nothing since, full duties"),
        new("UW-2021-1132", 2021, Books.Caldova, "lumbar-exclusion", "Removed", "Lumbar strain 2015, physiotherapy only, symptom-free 6 years"),
        new("UW-2022-0257", 2022, Books.Northvale, "lumbar-exclusion", "Removed", "Two episodes 2014–15, none since, office work"),
        new("UW-2022-0890", 2022, Books.Caldova, "lumbar-exclusion", "Removed", "Sciatica 2016 resolved with physiotherapy, no imaging"),
        new("UW-2022-1310", 2022, Books.Northvale, "lumbar-exclusion", "Narrowed", "Discectomy 2014: narrowed to surgery and its complications"),
        new("UW-2022-1544", 2022, Books.Northvale, "lumbar-exclusion", "Removed", "Mechanical back pain 2010, 11 years symptom-free"),
        new("UW-2023-0311", 2023, Books.Northvale, "lumbar-exclusion", "Removed", "Lifting strain 2016, full duties as a nurse"),
        new("UW-2023-0602", 2023, Books.Caldova, "lumbar-exclusion", "Removed", "Back strain 2017 with a 4-week claim, none since"),
        new("UW-2023-1208", 2023, Books.Northvale, "lumbar-exclusion", "Removed", "Mechanical low back pain 2015–16, none since"),
        new("UW-2023-1655", 2023, Books.Caldova, "lumbar-exclusion", "Removed", "Lumbar strain 2018, GP confirms no recurrence"),
        new("UW-2024-0147", 2024, Books.Northvale, "lumbar-exclusion", "Removed", "Back strain 2017, physio discharge with full function"),
        new("UW-2024-0733", 2024, Books.Caldova, "lumbar-exclusion", "Removed", "Mechanical back pain 2018, standing role, full duties"),
        new("UW-2024-1102", 2024, Books.Caldova, "lumbar-exclusion", "Narrowed", "Recurrent episodes until 2020: narrowed to lumbar disc surgery only"),
        new("UW-2024-1490", 2024, Books.Northvale, "lumbar-exclusion", "Removed", "Lumbar strain 2016, no treatment since"),
        new("UW-2024-2016", 2024, Books.Northvale, "lumbar-exclusion", "Removed", "Back strain 2018 with a 3-week claim, none since"),
        new("UW-2024-3391", 2024, Books.Northvale, "lumbar-exclusion", "Kept", "Imaging (MRI 2023) showed degeneration at L4/5"),
        new("UW-2025-0388", 2025, Books.Caldova, "lumbar-exclusion", "Removed", "Mechanical low back pain 2019, 6 years symptom-free"),
        new("UW-2025-0921", 2025, Books.Northvale, "lumbar-exclusion", "Removed", "Lifting injury 2017, full duties as a warehouse supervisor"),
        new("UW-2025-1377", 2025, Books.Caldova, "lumbar-exclusion", "Removed", "Lumbar strain 2019, physiotherapy only"),
        new("UW-2025-1765", 2025, Books.Northvale, "lumbar-exclusion", "Narrowed", "Spinal fusion 2012: narrowed to the fused levels"),
        new("UW-2025-2240", 2025, Books.Northvale, "lumbar-exclusion", "Removed", "Mechanical back pain 2018–19, none since"),
        new("UW-2026-0415", 2026, Books.Northvale, "lumbar-exclusion", "Removed", "Back strain 2019 with a 5-week claim, GP confirms no recurrence"),
        new("UW-2026-0872", 2026, Books.Caldova, "lumbar-exclusion", "Removed", "Mechanical low back pain 2020, full duties"),

        // Build loading reviews after weight loss, 2022–26.
        new("UW-2022-0644", 2022, Books.Northvale, "build-loading", "Removed", "BMI 34 → 26, stable for 18 months (GP-measured)"),
        new("UW-2022-1903", 2022, Books.Caldova, "build-loading", "Reduced with review", "BMI 36 → 29 over 6 months: +25%, review in 12 months"),
        new("UW-2023-0519", 2023, Books.Northvale, "build-loading", "Removed", "BMI 33 → 27, stable for 2 years"),
        new("UW-2023-1122", 2023, Books.Northvale, "build-loading", "Reduced with review", "BMI 35 → 28 over 8 months: +25%, review in 12 months"),
        new("UW-2023-1780", 2023, Books.Caldova, "build-loading", "Removed", "BMI 34 → 28, stable for 14 months"),
        new("UW-2024-0266", 2024, Books.Northvale, "build-loading", "Kept", "Weight regained before the review (BMI 35)"),
        new("UW-2024-0950", 2024, Books.Caldova, "build-loading", "Removed", "BMI 33 → 26, stable for 3 years"),
        new("UW-2024-1834", 2024, Books.Northvale, "build-loading", "Reduced with review", "BMI 37 → 29 over 7 months: +25%, review in 12 months"),
        new("UW-2025-0403", 2025, Books.Northvale, "build-loading", "Removed", "BMI 34 → 27, stable for 15 months"),
        new("UW-2025-1111", 2025, Books.Caldova, "build-loading", "Reduced with review", "BMI 35 → 28 over 10 months: +25%, review in 12 months"),
        new("UW-2025-1599", 2025, Books.Northvale, "build-loading", "Removed", "BMI 33 → 25, stable for 2 years"),
        new("UW-2026-0233", 2026, Books.Caldova, "build-loading", "Removed", "BMI 34 → 27, stable for 13 months"),
        new("UW-2026-0658", 2026, Books.Northvale, "build-loading", "Reduced with review", "BMI 36 → 28 over 9 months: +25%, review in 12 months"),
        new("UW-2026-0907", 2026, Books.Northvale, "build-loading", "Removed", "BMI 34 → 26, stable for 20 months"),

        // Changes to non-smoker rates, 2022–26.
        new("UW-2022-0318", 2022, Books.Northvale, "smoker-status", "Changed", "Quit 2020, cotinine negative, no nicotine since"),
        new("UW-2022-1177", 2022, Books.Caldova, "smoker-status", "Changed", "Quit with nicotine patches; last patch 14 months before"),
        new("UW-2023-0204", 2023, Books.Northvale, "smoker-status", "Changed", "Quit 18 months, GP letter and negative cotinine"),
        new("UW-2023-0866", 2023, Books.Caldova, "smoker-status", "Changed", "Stopped vaping 13 months before, cotinine negative"),
        new("UW-2023-1492", 2023, Books.Northvale, "smoker-status", "Changed", "Quit 2 years, declaration and cotinine"),
        new("UW-2024-0137", 2024, Books.Caldova, "smoker-status", "Changed", "Quit with varenicline, 12 months nicotine-free"),
        new("UW-2024-0981", 2024, Books.Northvale, "smoker-status", "Kept", "Cotinine positive: smoker rates kept"),
        new("UW-2024-1340", 2024, Books.Northvale, "smoker-status", "Changed", "Quit 15 months, negative cotinine"),
        new("UW-2024-1922", 2024, Books.Caldova, "smoker-status", "Changed", "Occasional cigars stopped 2 years before"),
        new("UW-2025-0251", 2025, Books.Northvale, "smoker-status", "Changed", "Quit 13 months, GP confirms"),
        new("UW-2025-0739", 2025, Books.Caldova, "smoker-status", "Changed", "Quit 20 months, cotinine negative"),
        new("UW-2025-1420", 2025, Books.Northvale, "smoker-status", "Deferred", "Vaping within the last 12 months: changed when 12 months vape-free"),
        new("UW-2025-1688", 2025, Books.Northvale, "smoker-status", "Changed", "Quit 16 months with counselling"),
        new("UW-2026-0119", 2026, Books.Caldova, "smoker-status", "Deferred", "Nicotine gum 4 months before: waited until 12 months free"),
        new("UW-2026-0384", 2026, Books.Northvale, "smoker-status", "Changed", "Quit 14 months, cotinine negative"),
        new("UW-2026-0592", 2026, Books.Caldova, "smoker-status", "Changed", "Quit 2 years"),
        new("UW-2026-0763", 2026, Books.Northvale, "smoker-status", "Changed", "Quit 12 months, declaration and cotinine"),
        new("UW-2026-0918", 2026, Books.Caldova, "smoker-status", "Changed", "Quit 3 years, cotinine negative"),

        // Treated high blood pressure, new business and reinstatements, 2022–26.
        new("UW-2022-0471", 2022, Books.Northvale, "blood-pressure", "+25% loading", "Treated, average 132/84 on one medication, normal ECG"),
        new("UW-2022-1265", 2022, Books.Caldova, "blood-pressure", "+25% loading", "Treated, average 136/86, normal kidney function"),
        new("UW-2023-0389", 2023, Books.Northvale, "blood-pressure", "+50% loading", "Average 148/94 on two medications"),
        new("UW-2023-1014", 2023, Books.Caldova, "blood-pressure", "+25% loading", "Treated 4 years, average 130/82"),
        new("UW-2023-1733", 2023, Books.Northvale, "blood-pressure", "Standard", "Readings under 135/85 for 2 years on one medication: loading removed on review"),
        new("UW-2024-0522", 2024, Books.Caldova, "blood-pressure", "+25% loading", "Reinstatement: treated since the lapse, average 134/80"),
        new("UW-2024-1215", 2024, Books.Northvale, "blood-pressure", "+50% loading", "Average 146/92 on one medication"),
        new("UW-2024-1866", 2024, Books.Caldova, "blood-pressure", "+25% loading", "Treated, average 128/84, no organ damage"),
        new("UW-2025-0634", 2025, Books.Northvale, "blood-pressure", "Postponed", "Average 164/102, not yet controlled"),
        new("UW-2025-1192", 2025, Books.Caldova, "blood-pressure", "+50% loading", "Average 152/96 on two medications"),
        new("UW-2025-1871", 2025, Books.Northvale, "blood-pressure", "+25% loading", "Reinstatement: diagnosed after the lapse, average 136/84"),
        new("UW-2026-0228", 2026, Books.Northvale, "blood-pressure", "+25% loading", "Treated 2 years, average 134/86"),
        new("UW-2026-0711", 2026, Books.Caldova, "blood-pressure", "+25% loading", "R. Mehta's income protection: diagnosed Jul 2026, average 134/84 on one medication"),
        new("UW-2026-0845", 2026, Books.Caldova, "blood-pressure", "+25% loading", "Treated, average 138/88, normal ECG"),

        // Scuba diving exclusion reviews, 2021–26.
        new("UW-2021-0675", 2021, Books.Northvale, "diving", "Removed", "Stopped deep diving in 2018; recreational to 25 m since"),
        new("UW-2022-0412", 2022, Books.Caldova, "diving", "Removed", "Recreational to 30 m, certified, no incidents"),
        new("UW-2022-1588", 2022, Books.Northvale, "diving", "Removed", "Technical diving ended 2019; dives to 20 m"),
        new("UW-2023-0952", 2023, Books.Northvale, "diving", "Narrowed", "Occasional dives to 45 m: narrowed to dives below 40 m"),
        new("UW-2023-1416", 2023, Books.Caldova, "diving", "Removed", "Recreational only, deepest 28 m"),
        new("UW-2024-0308", 2024, Books.Northvale, "diving", "Removed", "Dive log shows 18 m maximum for 4 years"),
        new("UW-2024-1077", 2024, Books.Caldova, "diving", "Removed", "Stopped wreck penetration in 2020"),
        new("UW-2024-1955", 2024, Books.Northvale, "diving", "Removed", "Recreational to 30 m with a club log"),
        new("UW-2025-0569", 2025, Books.Caldova, "diving", "Narrowed", "Still cave diving occasionally: narrowed to cave diving"),
        new("UW-2025-1830", 2025, Books.Northvale, "diving", "Kept", "Technical diving to 60 m continues"),
        new("UW-2026-0302", 2026, Books.Northvale, "diving", "Removed", "Recreational to 24 m since 2021"),
        new("UW-2026-0690", 2026, Books.Caldova, "diving", "Removed", "Deepest 22 m in 3 years, no incidents"),

        // Private flying exclusion reviews, 2021–26.
        new("UW-2021-0892", 2021, Books.Northvale, "aviation", "Removed", "Private pilot since 2012, 600 hours, no aerobatics"),
        new("UW-2022-0640", 2022, Books.Caldova, "aviation", "Removed", "Private pilot, 250 hours, certified aircraft"),
        new("UW-2022-1455", 2022, Books.Northvale, "aviation", "Kept", "Aerobatic competition flying continues"),
        new("UW-2023-0533", 2023, Books.Northvale, "aviation", "Removed", "Recreational pilot, 180 hours, day flying only"),
        new("UW-2023-1840", 2023, Books.Caldova, "aviation", "Removed", "Private pilot, 320 hours, no incidents"),
        new("UW-2024-0815", 2024, Books.Northvale, "aviation", "Deferred", "62 hours as pilot in command: reviewed again at 100 hours"),
        new("UW-2024-1702", 2024, Books.Caldova, "aviation", "Removed", "Private pilot, 140 hours"),
        new("UW-2025-0477", 2025, Books.Northvale, "aviation", "Kept", "Aerobatic flying: the exclusion stayed"),
        new("UW-2025-1259", 2025, Books.Caldova, "aviation", "Removed", "Private pilot, 410 hours, instrument rated"),
        new("UW-2026-0338", 2026, Books.Northvale, "aviation", "Removed", "Private pilot, 220 hours, no displays or racing"),
        new("UW-2026-0781", 2026, Books.Caldova, "aviation", "Removed", "Private pilot, 150 hours, certified aircraft"),

        // Mental health exclusion reviews (anxiety or depression), 2021–26.
        new("UW-2021-0533", 2021, Books.Northvale, "mental-health", "Removed", "Depression 2014, no treatment since 2016, full duties"),
        new("UW-2021-1408", 2021, Books.Caldova, "mental-health", "Removed", "Anxiety after a bereavement in 2015, counselling only, none since"),
        new("UW-2022-0379", 2022, Books.Northvale, "mental-health", "Removed", "Postnatal depression 2016, treatment ended 2017"),
        new("UW-2022-1102", 2022, Books.Caldova, "mental-health", "Narrowed", "Two episodes of depression 2018–20: narrowed to depression"),
        new("UW-2022-1717", 2022, Books.Northvale, "mental-health", "Removed", "Anxiety 2013, no treatment or time off since"),
        new("UW-2023-0718", 2023, Books.Northvale, "mental-health", "Narrowed", "Two episodes in 5 years: narrowed to depression"),
        new("UW-2023-1290", 2023, Books.Caldova, "mental-health", "Removed", "Work-related stress 2017 with 4 weeks off, none since"),
        new("UW-2024-0412", 2024, Books.Caldova, "mental-health", "Standard", "M. Thompson's income protection: anxiety 2015, no treatment since 2016"),
        new("UW-2024-1063", 2024, Books.Northvale, "mental-health", "Removed", "Anxiety 2016–17 treated with therapy only, none since"),
        new("UW-2024-1596", 2024, Books.Caldova, "mental-health", "Removed", "Depression 2015, medication stopped 2018"),
        new("UW-2025-0315", 2025, Books.Northvale, "mental-health", "Removed", "Panic disorder 2017, therapy ended 2018, full duties"),
        new("UW-2025-1144", 2025, Books.Northvale, "mental-health", "Kept", "Medication stopped 14 months before: reviewed again at 3 years"),
        new("UW-2026-0187", 2026, Books.Caldova, "mental-health", "Removed", "Adjustment disorder 2019, resolved, no treatment since"),
        new("UW-2026-0524", 2026, Books.Northvale, "mental-health", "Removed", "Anxiety 2018, counselling ended 2019, none since"),

        // Type 2 diabetes loading reviews, 2022–26.
        new("UW-2022-0198", 2022, Books.Northvale, "diabetes", "+50% loading", "HbA1c 6.6% for 2 years on metformin: +100% reduced to +50%"),
        new("UW-2022-1033", 2022, Books.Caldova, "diabetes", "+50% loading", "HbA1c 6.8%, no complications"),
        new("UW-2023-0457", 2023, Books.Northvale, "diabetes", "+50% loading", "HbA1c 6.5% for 3 years, metformin only"),
        new("UW-2023-1166", 2023, Books.Northvale, "diabetes", "Kept", "HbA1c 7.4%: +100% kept"),
        new("UW-2023-1902", 2023, Books.Caldova, "diabetes", "+50% loading", "Diet-controlled, HbA1c 6.3%"),
        new("UW-2024-0638", 2024, Books.Northvale, "diabetes", "+50% loading", "HbA1c 6.7%, eye and kidney checks normal"),
        new("UW-2024-1781", 2024, Books.Caldova, "diabetes", "Removed", "Off medication with HbA1c under 6.0% for 2 years (remission)"),
        new("UW-2025-0262", 2025, Books.Northvale, "diabetes", "Kept", "HbA1c 7.3%: +100% kept"),
        new("UW-2025-0848", 2025, Books.Caldova, "diabetes", "+50% loading", "HbA1c 6.4% on metformin"),
        new("UW-2025-1617", 2025, Books.Northvale, "diabetes", "+50% loading", "HbA1c 6.9% for 2 years"),
        new("UW-2026-0151", 2026, Books.Caldova, "diabetes", "+50% loading", "HbA1c 6.5%, no complications"),
        new("UW-2026-0477", 2026, Books.Northvale, "diabetes", "+50% loading", "HbA1c 6.2% on metformin"),
        new("UW-2026-0890", 2026, Books.Northvale, "diabetes", "Referred", "Started insulin: referred"),

        // Occupation class reviews after a change of role, 2022–26.
        new("UW-2022-0451", 2022, Books.Northvale, "occupation", "Class A", "Carpenter to building estimator, 18 months, 90% at a desk"),
        new("UW-2022-1388", 2022, Books.Caldova, "occupation", "Class A", "Plumber to hydraulic designer; employer confirms office duties"),
        new("UW-2023-0277", 2023, Books.Northvale, "occupation", "Class B", "Electrician to site supervisor, 30% on site"),
        new("UW-2023-0943", 2023, Books.Caldova, "occupation", "Class A", "Mechanic to service adviser, 85% at a desk"),
        new("UW-2023-1561", 2023, Books.Northvale, "occupation", "Class A", "Welder to quality inspector (office), 2 years in the role"),
        new("UW-2024-0389", 2024, Books.Northvale, "occupation", "Class A", "Electrician to project estimator, 12 months, no tools"),
        new("UW-2024-1630", 2024, Books.Caldova, "occupation", "Deferred", "3 months in the new role: reviewed again at 6 months"),
        new("UW-2024-2104", 2024, Books.Northvale, "occupation", "Class A", "Landscaper to council planner"),
        new("UW-2025-0911", 2025, Books.Northvale, "occupation", "Class B", "Still on site 40% of the time: class B"),
        new("UW-2025-1342", 2025, Books.Caldova, "occupation", "Class A", "Electrician to energy auditor, 85% at a desk"),
        new("UW-2026-0266", 2026, Books.Northvale, "occupation", "Class A", "Plumber to estimator, 20 months in the role"),
        new("UW-2026-0612", 2026, Books.Caldova, "occupation", "Kept", "No employer confirmation of the duties: class kept"),
    ];

    // ── Rules studio data ───────────────────────────────────────────────────

    /// <summary>Open Northvale cases other than the desk's scenarios, with their total life cover.</summary>
    private static readonly IReadOnlyList<OpenCase> OtherOpenCases =
    [
        new("UW-2026-10102", "S. Wright", 41, 140_000m, 1_200_000m),
        new("UW-2026-10115", "D. Clarke", 35, 60_000m, 2_000_000m),
        new("UW-2026-10128", "P. Rossi", 54, 100_000m, 1_000_000m),
        new("UW-2026-10133", "K. Lim", 29, 70_000m, 900_000m),
        new("UW-2026-10139", "H. Walker", 62, 90_000m, 400_000m),
        new("UW-2026-10144", "J. Ferris", 33, 98_000m, 1_900_000m),
        new("UW-2026-10150", "N. Fraser", 46, 210_000m, 1_800_000m),
        new("UW-2026-10157", "B. Singh", 38, 105_000m, 1_400_000m),
        new("UW-2026-10161", "T. Nguyen", 27, 82_000m, 1_850_000m),
        new("UW-2026-10166", "E. Morgan", 57, 130_000m, 1_300_000m),
        new("UW-2026-10172", "F. Costa", 31, 88_000m, 950_000m),
        new("UW-2026-10179", "G. Hughes", 43, 95_000m, 2_300_000m),
        new("UW-2026-10185", "I. Romano", 25, 65_000m, 1_000_000m),
        new("UW-2026-10188", "R. Patel", 36, 120_000m, 2_100_000m),
        new("UW-2026-10192", "C. Tran", 50, 160_000m, 1_100_000m),
        new("UW-2026-10198", "O. Murphy", 37, 75_000m, 2_200_000m),
        new("UW-2026-10203", "M. Osei", 44, 150_000m, 2_200_000m),
        new("UW-2026-10207", "Y. Chen", 59, 120_000m, 700_000m),
        new("UW-2026-10211", "W. Bell", 34, 115_000m, 1_600_000m),
        new("UW-2026-10219", "L. Brennan", 48, 110_000m, 1_500_000m),
        new("UW-2026-10224", "Z. Ahmed", 47, 175_000m, 1_950_000m),
        new("UW-2026-10230", "V. Kelly", 64, 85_000m, 600_000m),
        new("UW-2026-10236", "U. Davies", 40, 100_000m, 1_150_000m),
    ];

    private static readonly Lazy<IReadOnlyList<OpenCase>> OpenCasesLazy = new(() =>
        DeskScenarios.All.Select(sc => new OpenCase(sc.CaseNumber, $"{sc.Person.Name[0]}. {sc.Person.Name.Split(' ')[^1]}", sc.Age, sc.Person.Income,
                DeskRules.TotalCover(sc, WhatIf.For(sc)).Total))
            .Concat(OtherOpenCases).ToList());

    /// <summary>Open Northvale cases (the desk's scenarios and the rest of the queue), re-run by the impact simulation.</summary>
    public static IReadOnlyList<OpenCase> OpenCases => OpenCasesLazy.Value;

    /// <summary>Northvale financial underwriting decisions in the last 12 months (synthetic, generated deterministically).</summary>
    public static readonly IReadOnlyList<PastFinancialDecision> PastFinancialDecisions = GeneratePastFinancialDecisions();

    private static List<PastFinancialDecision> GeneratePastFinancialDecisions()
    {
        var rng = new Random(2026);
        var list = new List<PastFinancialDecision>(412);
        for (var i = 0; i < 412; i++)
        {
            var age = rng.Next(20, 65);
            var income = Math.Round((decimal)(45_000 + rng.Next(0, 190) * 1_000), 0);
            var multiple = DeskRules.Multiple(DeskRules.FinNorthvaleLive, age);
            // Most requests sit inside the guideline; some are above it.
            var factor = (decimal)(0.35 + rng.NextDouble() * 1.05);
            var total = Math.Round(income * multiple * factor / 10_000m, 0) * 10_000m;
            list.Add(new($"UW-{(i < 200 ? 2025 : 2026)}-{(i < 200 ? 6000 + i * 7 : 1000 + (i - 200) * 4):D4}", age, income, total));
        }
        return list;
    }

    /// <summary>
    /// Test cases for the Northvale financial guideline, stored as data with the
    /// result the rules owner expects under the draft. 36 existing cases plus 12
    /// edge cases suggested by AI and reviewed by the rules owner.
    /// </summary>
    public static IReadOnlyList<RuleTestCase> TestCases { get; } = GenerateTests();

    private static List<RuleTestCase> GenerateTests()
    {
        // The intended draft (v3.1): ages 18–49 aligned with Caldova Life; 50+ unchanged.
        static int Intended(int age) => DeskRules.Multiple(DeskRules.IntendedDraft, age);
        static string Expect(int age, decimal income, decimal total) => total <= Intended(age) * income ? "Within" : "Over";

        var tests = new List<RuleTestCase>();
        var n = 0;
        var ages = new[] { 25, 35, 45, 55, 62 };
        foreach (var age in ages)
        {
            const decimal income = 100_000m;
            var limit = Intended(age) * income;
            void Add(string name, decimal policies, decimal group, decimal pending, decimal second = 0m)
            {
                var total = policies + group + pending;
                tests.Add(new($"T-{++n:D2}", name, age, income, second, policies, group, pending, Expect(age, income + second, total), "Existing test case"));
            }
            Add($"Age {age}: well within", limit * 0.5m, 0, 0);
            Add($"Age {age}: exactly at the limit", limit, 0, 0);
            Add($"Age {age}: just over the limit", limit + 10_000m, 0, 0);
            Add($"Age {age}: well over the limit", limit * 1.5m, 0, 0);
            Add($"Age {age}: group cover tips it over", limit - 100_000m, 150_000m, 0);
            Add($"Age {age}: pending application tips it over", limit * 0.6m, 0, limit * 0.5m);
            tests.Add(new($"T-{++n:D2}", $"Age {age}: two incomes, within", age, 60_000m, 40_000m, Intended(age) * 100_000m * 0.9m, 0, 0,
                Expect(age, 100_000m, Intended(age) * 100_000m * 0.9m), "Existing test case"));
        }
        tests.Add(new($"T-{++n:D2}", "No declared income: refer", 35, 0m, 0m, 250_000m, 0, 0, Expect(35, 0m, 250_000m), "Existing test case"));

        const string ai = "Suggested by AI · reviewed by Grace";
        void Edge(string name, int age, decimal income, decimal second, decimal policies, decimal group, decimal pending) =>
            tests.Add(new($"E-{tests.Count - 35:D2}", name, age, income, second, policies, group, pending, Expect(age, income + second, policies + group + pending), ai));
        Edge("Band boundary: age 29 at 25 × income", 29, 100_000m, 0, 2_500_000m, 0, 0);
        Edge("Band boundary: age 30 at 25 × income", 30, 100_000m, 0, 2_500_000m, 0, 0);
        Edge("Band boundary: age 39 at 25 × income", 39, 100_000m, 0, 2_500_000m, 0, 0);
        Edge("Band boundary: age 40 at 25 × income", 40, 100_000m, 0, 2_500_000m, 0, 0);
        Edge("Band boundary: age 49 at 20 × income", 49, 100_000m, 0, 2_000_000m, 0, 0);
        Edge("Band boundary: age 50 at 20 × income", 50, 100_000m, 0, 2_000_000m, 0, 0);
        Edge("Group cover counts in full (over)", 39, 100_000m, 0, 2_000_000m, 600_000m, 0);
        Edge("Group cover counts in full (within)", 39, 100_000m, 0, 2_000_000m, 400_000m, 0);
        Edge("Pending application counts (over)", 39, 100_000m, 0, 1_800_000m, 0, 800_000m);
        Edge("Pending application counts (within)", 39, 100_000m, 0, 1_500_000m, 0, 900_000m);
        Edge("Income from two jobs (within)", 39, 90_000m, 45_000m, 3_375_000m, 0, 0);
        Edge("Income from two jobs (over)", 39, 90_000m, 45_000m, 3_500_000m, 0, 0);
        return tests;
    }
}
