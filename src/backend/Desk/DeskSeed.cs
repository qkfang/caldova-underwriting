using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// The underwriting desk scenario: one life, two books, three requests.
/// Aisha Khan holds a 2012 Northvale Life policy and asks, through her
/// long-standing adviser, to increase her life cover under the policy's
/// guaranteed insurability option, remove a lumbar spine exclusion and review a
/// build loading. Four days earlier a different adviser lodged a new Caldova
/// Life application for her, and she also has group cover and a closed claim in
/// the Caldova Life book. Every name, policy and figure is fictional.
/// </summary>
public static class DeskSeed
{
    public const string CaseNumber = "UW-2026-10277";
    public const string PolicyNumber = "NV-LT-2012-118843";
    public const string ApplicationNumber = "CL-NB-88120";

    public const string Underwriter = "Sophie Turner";
    public const string UnderwriterRole = "Senior Underwriter";
    public const string UnderwriterInitials = "ST";
    public const string RulesOwner = "Grace Liu";
    public const string RulesOwnerRole = "Rules Owner";
    public const string RulesOwnerInitials = "GL";
    public const string ComplianceReviewer = "Quinn Harper";
    public const string ComplianceRole = "Underwriting Quality & Compliance Lead";

    public static readonly DateOnly Received = new(2026, 11, 24);
    public static readonly DateOnly HomeSettled = new(2026, 10, 30);
    public static readonly DateOnly ApplicationLodged = new(2026, 11, 20);
    public static readonly DateOnly GpMeasured = new(2026, 11, 12);
    public static readonly DateOnly ProposedEffective = new(2027, 2, 1);
    public const string ReviewMonth = "Nov 2027";

    /// <summary>When the request arrived and the agents worked it, for the "morning" state.</summary>
    public static readonly DateTimeOffset ArrivedAt = new(2026, 11, 24, 9, 12, 0, TimeSpan.FromHours(11));

    public static readonly DeskPerson Aisha = new(
        "aisha-khan", "Aisha Khan", "AK", new DateOnly(1987, 6, 9), "Brunswick", "VIC", "Pharmacist",
        135_000m, 2012, 167, 77m);

    /// <summary>Her husband. Sophie's security role doesn't include his records: the desk shows that a record exists, not what's in it.</summary>
    public static readonly DeskPerson Omar = new(
        "omar-khan", "Omar Khan", "OK", default, "", "", "", 0m, 0, 0, 0m, Restricted: true, Relationship: "Spouse");

    public const decimal Weight2012 = 95m;

    public static readonly DeskAdviser Moretti = new("ADV-NV-2207", "Daniel Moretti", "Northside Wealth", "since 2012");
    public static readonly DeskAdviser Nair = new("ADV-CL-5531", "Priya Nair", "Harbour Advice", "first contact");
    public static readonly DeskEmployer Employer = new("EMP-0412", "Brunswick Pharmacy Group", 2017);

    public static readonly DeskTreaty TreatyNorthvale = new(
        "TRT-NV-2012", "Northvale individual risk 2012", Books.Northvale, "Reinsurer A", 500_000m, 2_500_000m, "v6");

    /// <summary>Caldova Life's treaty: the Southern Cross Re limits from the underwriting manual.</summary>
    public static readonly DeskTreaty TreatyCaldova = new(
        "TRT-CL-2023", "Caldova individual risk 2023", Books.Caldova, "Southern Cross Re",
        UnderwritingManual.Retention["Life"], UnderwritingManual.AutomaticAcceptanceLimit["Life"], "v2");

    public static readonly DeskPolicy Policy = new(
        PolicyNumber, Books.Northvale, "Northvale Protect (2012)", "In force", new DateOnly(2012, 3, 14), Moretti.Id, Aisha.Id,
        [
            new("Life", 900_000m, [new("+50% loading · BMI", "loading")]),
            new("TPD (own occupation)", 900_000m, [new("Exclusion · lumbar spine", "exclusion"), new("+50% loading", "loading")]),
            new("Trauma", 150_000m, [new("+50% loading", "loading")]),
        ],
        "Up to $500,000 per event", "Life events incl. home purchase · within 90 days · before age 55",
        TreatyNorthvale.Id, [Omar.Id]);

    public static readonly DeskApplication Application = new(
        ApplicationNumber, Books.Caldova, Aisha.Id, 750_000m, "Pending", "Referred by automated underwriting (disclosed back history)",
        ApplicationLodged, Nair.Id, TreatyCaldova.Id);

    public static readonly DeskGroupCover Group = new(
        "GRP-KS-30718", Books.Caldova, "Kestrel Super", Aisha.Id, 310_000m, "salary continuance", 2017, Employer.Id);

    public static readonly DeskClaim Claim = new(
        "SC-2019-00417", Books.Caldova, "Salary continuance claim", 2019, "Closed", "6 weeks", "lumbar strain", "summary only",
        "Salary continuance through Kestrel Super (Caldova Life group policy): off work 8 Jul–16 Aug 2019 (6 weeks) with a lumbar strain; benefit paid; closed 20 Aug 2019. The medical file is restricted to the claims team.");

    public static readonly IReadOnlyList<RequestLine> RequestLines =
    [
        new(1, "Increase life cover +$500,000", "contractual", "Guaranteed insurability option · contractual right", "NV-GIO-2012", "Increase life cover +$500,000 (home purchase)"),
        new(2, "Remove lumbar spine exclusion", "judgement", "Medical underwriting · evidence and the manual", "MSK", "Remove lumbar spine exclusion"),
        new(3, "Review +50% loading", "judgement", "Build loading review · GP-measured height and weight", "BUILD-NV", "Review +50% loading (weight loss)"),
    ];

    /// <summary>The genetic passage on the specialist letter. It stays in the secured store: no tool returns it.</summary>
    internal const string GeneticPassage =
        "Ms Khan told me that in 2024 she had a predictive genetic test through a family cascade-testing program, and she shared the result with me.";

    public static readonly IReadOnlyList<DeskDocument> Documents =
    [
        new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Daniel Moretti",
            Received,
            [
                new(1, "Alteration request for Northvale Protect policy NV-LT-2012-118843. Life insured and owner: Aisha Khan. Adviser: Daniel Moretti, Northside Wealth (ADV-NV-2207). " +
                       "Requests: (1) increase life cover by $500,000 under the guaranteed insurability option — qualifying event: home purchase, settled Fri 30 Oct 2026 (contract of sale attached); " +
                       "(2) remove the lumbar spine exclusion — no back problems since 2019; (3) review the +50% build loading — weight now 77 kg. " +
                       "Declared annual income: $135,000 (pharmacist, Brunswick Pharmacy Group, full time). Signed Mon 23 Nov 2026; received Tue 24 Nov 2026."),
                new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                       "In the last 5 years, have you seen anyone for back or neck pain? No. What is your current height and weight? 167 cm, 77 kg. " +
                       "Are you working full duties in your usual occupation? Yes. Since your policy started, have you had any condition you haven't told us about? No."),
            ],
            false, "The adviser's request: three changes, declared income and the disclosure answers"),
        new("DOC-SALE", "contract-of-sale.pdf", "Contract of sale (extract)", "Contract of sale", "Request evidence", "Adviser upload", Received,
            [new(1, "Contract of sale, residential property in Brunswick VIC. Purchaser: Aisha Khan (and co-purchaser). Settlement: Fri 30 Oct 2026. Uploaded by the adviser on Tue 24 Nov 2026.")],
            false, "Home purchase settled Fri 30 Oct 2026"),
        new("DOC-GP", "gp-report.pdf", "GP report — Dr Hannah Ito, Brunswick Family Doctors (12 Nov 2026)", "GP report", "Medical evidence", "Email capture (AI/OCR)", Received,
            [
                new(1, "Patient: Aisha Khan, known to this practice since 2010. History: mechanical lumbar strain in 2011 after lifting stock at work; physiotherapy; resolved within 8 weeks. " +
                       "Build measured in the clinic on 12 Nov 2026: height 167 cm, weight 77 kg (BMI 27.6). Weight was 95 kg in Feb 2026: 18 kg lost over the last 9 months through a structured diet and exercise program supervised by this practice and an endocrinologist. " +
                       "Blood pressure 118/76. Non-smoker."),
                new(2, "Back: one further episode of lower back pain in Jul 2019 (lifting at work) — 6 weeks off work, physiotherapy, full recovery. No back consultations, imaging or treatment since 2019. No current medication. " +
                       "Work: full duties as a pharmacist, a standing role, full time. No other significant history."),
            ],
            true, "History, current status, BMI"),
        new("DOC-PHYSIO", "physio-discharge-2019.pdf", "Physiotherapy discharge summary — Brunswick Physiotherapy (16 Aug 2019)", "Physio discharge", "Medical evidence", "Adviser upload", Received,
            [new(1, "Condition: acute lumbar strain (lifting), Jul 2019. Treatment: 8 sessions over 6 weeks with a graded return to work. Discharged 16 Aug 2019 with full function, pain-free and a full range of movement; home exercise program.")],
            true, "Full function on discharge"),
        new("DOC-SPEC", "specialist.pdf", "Specialist letter — Dr Lena Park, endocrinologist (20 Aug 2026)", "Specialist letter", "Medical evidence", "Adviser upload", Received,
            [
                new(1, "Thank you for referring Ms Khan for weight management. Since February she has followed a structured diet and exercise program; her weight has fallen from 95 kg to 82 kg so far. " +
                       "HbA1c and thyroid function are normal: no diabetes or metabolic disorder. No musculoskeletal symptoms reported."),
                new(2, "Family history: " + GeneticPassage + " Plan: continue the program with her GP; no further specialist review is needed."),
            ],
            true, "Weight management; discharged to GP care"),
    ];

    public static DeskDocument Document(string idOrName) =>
        Documents.FirstOrDefault(d =>
            d.Id.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            d.FileName.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            d.ShortName.Equals(idOrName, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"No document '{idOrName}' on {CaseNumber}.");

    public static readonly DisclosureSet OriginalDisclosure = new(
        "Original application", new DateOnly(2012, 3, 14), "Duty of disclosure", 42, "held as data", []);

    public static readonly DisclosureSet AlterationDisclosure = new(
        "Alteration request", Received, "Reasonable care not to make a misrepresentation", 4, "variation after Oct 2021",
        [
            new("In the last 5 years, have you seen anyone for back or neck pain?", "No"),
            new("What is your current height and weight?", "167 cm · 77 kg"),
            new("Are you working full duties in your usual occupation?", "Yes"),
            new("Since your policy started, have you had any condition you haven't told us about?", "No"),
        ]);

    /// <summary>Lumbar exclusion reviews across both books, 2021–26: what the similar-decisions search finds.</summary>
    public static readonly IReadOnlyList<PastDecision> PastDecisions =
    [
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
    ];

    /// <summary>Build loading reviews after weight loss, both books, 2022–26.</summary>
    public static readonly IReadOnlyList<PastDecision> PastBuildDecisions =
    [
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
    ];

    /// <summary>Open Northvale cases with their total life cover, re-run by the impact simulation.</summary>
    public static readonly IReadOnlyList<OpenCase> OpenCases =
    [
        new(CaseNumber, "A. Khan", 39, 135_000m, 2_460_000m),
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
