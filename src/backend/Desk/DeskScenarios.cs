using System.Globalization;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// The underwriting desk's scenarios. Each is a Northvale Life request on one
/// person, with what's linked to them in the Caldova Life book, the documents,
/// the decision items and their rules, the agents' offline results and what the
/// people on the desk decide. Figures come from the rules engine and the
/// records; the people, businesses and numbers are fictional.
/// </summary>
public static class DeskScenarios
{
    public static IReadOnlyList<DeskScenario> All { get; } = [Aisha(), Liam(), Rohan(), Ella()];

    public static DeskScenario? Find(string? value) => All.FirstOrDefault(s => s.Matches(value));

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static string C(decimal v) => DeskFmt.Compact(v);
    private static string M(decimal v) => DeskFmt.Money(v);

    private static string Words(int n) => n switch
    {
        1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven",
        _ => n.ToString(CultureInfo.InvariantCulture),
    };

    private static Func<DeskPolicy, DeskPolicy> IncreaseLife(decimal by) =>
        p => p with { Benefits = p.Benefits.Select(b => b.Name == "Life" ? b with { SumInsured = b.SumInsured + by } : b).ToList() };

    private static Func<DeskPolicy, DeskPolicy> RemoveTerm(string startsWith) =>
        p => p.WithTerms(_ => true, t => t.Where(x => !x.Text.StartsWith(startsWith, StringComparison.Ordinal)));

    private static Func<DeskPolicy, DeskPolicy> ReplaceTerm(string startsWith, Func<TermTag, TermTag> with) =>
        p => p.WithTerms(_ => true, t => t.Select(x => x.Text.StartsWith(startsWith, StringComparison.Ordinal) ? with(x) : x));

    private static Func<DeskPolicy, DeskPolicy> AddTerm(Func<DeskBenefit, bool> which, TermTag tag) =>
        p => p.WithTerms(which, t => t.Append(tag));

    private static bool GioEligible(DeskState s) => DeskRules.EvaluateGio(s.Sc, s.Sc.Gio!.Requested).Eligible;

    private static bool ReinEligible(DeskState s) => DeskRules.EvaluateReinstatement(s.Sc).Eligible;

    private static int SimilarCount(string topic, string outcome) => DeskSeed.Decisions(topic).Count(d => d.Outcome == outcome);

    private static int SimilarTotal(string topic) => DeskSeed.Decisions(topic).Count;

    private static string Calls(params string[] calls) => string.Join("; ", calls);

    private const string GioCall = "rules.evaluate(NV-GIO-2012, v4.1)";

    // ── 1. Aisha Khan: home purchase increase, exclusion and loading reviews ─

    private static DeskScenario Aisha()
    {
        const string caseNo = "UW-2026-10277";
        const string policyNo = "NV-LT-2012-118843";
        const string appNo = "CL-NB-88120";
        var received = new DateOnly(2026, 11, 24);
        var person = new DeskPerson("aisha-khan", "Aisha Khan", "AK", new DateOnly(1987, 6, 9), "Brunswick", "VIC", "Pharmacist",
            135_000m, 2012, 167, 77m, He: "she", His: "her");
        var omar = new DeskPerson("omar-khan", "Omar Khan", "OK", default, "", "", "", 0m, 0, 0, 0m, Restricted: true, Relationship: "Spouse", He: "he", His: "his");
        var moretti = new DeskAdviser("ADV-NV-2207", "Daniel Moretti", "Northside Wealth", "since 2012");
        var nair = new DeskAdviser("ADV-CL-5531", "Priya Nair", "Harbour Advice", "first contact", Books.Caldova);
        var employer = new DeskEmployer("EMP-0412", "Brunswick Pharmacy Group", 2017);
        const string genetic = "Ms Khan told me that in 2024 she had a predictive genetic test through a family cascade-testing program, and she shared the result with me.";

        return new DeskScenario
        {
            Key = "aisha-khan",
            Title = "Home purchase increase, exclusion and loading reviews",
            Tagline = "Two requests for more cover in one week across both books, a genetic passage withheld, an override on the loading — and a rules gap.",
            Icon = "🏠",
            Accent = "#f97316",
            Shows = ["Insurability option met", "Exposure across both books", "Genetic passage withheld", "Exclusion removed", "Override with a reason", "Rules change to compliance"],
            Outcome = "Increase approved and exposure shared · exclusion removed · loading reduced to +25% (Sophie overrides the AI) · FIN-NV alignment approved by compliance",
            RequestType = "alteration request",
            LinkFlag = "New linked record · 20 Nov",
            IntakeNote = "One request, three decisions with different rules: the increase is a contractual right under the insurability option; the exclusion and loading reviews are underwriting judgements on evidence.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 24, 9, 12, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7731",
            VariationId = "NV-VAR-2026-0412",
            RecBase = 55100,
            Person = person,
            Related = [omar],
            Adviser = moretti,
            OtherAdvisers = [nair],
            Employer = employer,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2012)", "In force", new DateOnly(2012, 3, 14), moretti.Id, person.Id,
            [
                new("Life", 900_000m, [new("+50% loading · BMI", "loading")]),
                new("TPD (own occupation)", 900_000m, [new("Exclusion · lumbar spine", "exclusion"), new("+50% loading", "loading")]),
                new("Trauma", 150_000m, [new("+50% loading", "loading")]),
            ], "Up to $500,000 per event", "Life events incl. home purchase · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, [omar.Id]),
            Applications = [new(appNo, Books.Caldova, person.Id, 750_000m, "Pending", "Referred by automated underwriting (disclosed back history)", new DateOnly(2026, 11, 20), nair.Id, DeskSeed.TreatyCaldova.Id)],
            GroupCovers = [new("GRP-KS-30718", Books.Caldova, "Kestrel Super", person.Id, 310_000m, "salary continuance", 2017, employer.Id)],
            Claims = [new("SC-2019-00417", Books.Caldova, "Salary continuance claim", 2019, "Closed", "6 weeks", "lumbar strain", "summary only",
                "Salary continuance through Kestrel Super (Caldova Life group policy): off work 8 Jul–16 Aug 2019 (6 weeks) with a lumbar strain; benefit paid; closed 20 Aug 2019. The medical file is restricted to the claims team.")],
            Gio = new GioFacts("Home purchase", "settled", new DateOnly(2026, 10, 30), "Contract of sale · adviser upload", 500_000m),
            Msk = new MskFacts(2019, 8, CurrentTreatment: false, ImagingSince: false, FullDuties: true),
            Build = new BuildFacts(95m, new DateOnly(2026, 11, 12), 9),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Daniel Moretti", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2012-118843. Life insured and owner: Aisha Khan. Adviser: Daniel Moretti, Northside Wealth (ADV-NV-2207). " +
                           "Requests: (1) increase life cover by $500,000 under the guaranteed insurability option — qualifying event: home purchase, settled Fri 30 Oct 2026 (contract of sale attached); " +
                           "(2) remove the lumbar spine exclusion — no back problems since 2019; (3) review the +50% build loading — weight now 77 kg. " +
                           "Declared annual income: $135,000 (pharmacist, Brunswick Pharmacy Group, full time). Signed Mon 23 Nov 2026; received Tue 24 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "In the last 5 years, have you seen anyone for back or neck pain? No. What is your current height and weight? 167 cm, 77 kg. " +
                           "Are you working full duties in your usual occupation? Yes. Since your policy started, have you had any condition you haven't told us about? No."),
                ], false, "The adviser's request: three changes, declared income and the disclosure answers", "alteration form"),
                new("DOC-SALE", "contract-of-sale.pdf", "Contract of sale (extract)", "Contract of sale", "Request evidence", "Adviser upload", received,
                    [new(1, "Contract of sale, residential property in Brunswick VIC. Purchaser: Aisha Khan (and co-purchaser). Settlement: Fri 30 Oct 2026. Uploaded by the adviser on Tue 24 Nov 2026.")],
                    false, "Home purchase settled Fri 30 Oct 2026", "contract of sale"),
                new("DOC-GP", "gp-report.pdf", "GP report — Dr Hannah Ito, Brunswick Family Doctors (12 Nov 2026)", "GP report", "Medical evidence", "Email capture (AI/OCR)", received,
                [
                    new(1, "Patient: Aisha Khan, known to this practice since 2010. History: mechanical lumbar strain in 2011 after lifting stock at work; physiotherapy; resolved within 8 weeks. " +
                           "Build measured in the clinic on 12 Nov 2026: height 167 cm, weight 77 kg (BMI 27.6). Weight was 95 kg in Feb 2026: 18 kg lost over the last 9 months through a structured diet and exercise program supervised by this practice and an endocrinologist. " +
                           "Blood pressure 118/76. Non-smoker."),
                    new(2, "Back: one further episode of lower back pain in Jul 2019 (lifting at work) — 6 weeks off work, physiotherapy, full recovery. No back consultations, imaging or treatment since 2019. No current medication. " +
                           "Work: full duties as a pharmacist, a standing role, full time. No other significant history."),
                ], true, "History, current status, BMI", "GP"),
                new("DOC-PHYSIO", "physio-discharge-2019.pdf", "Physiotherapy discharge summary — Brunswick Physiotherapy (16 Aug 2019)", "Physio discharge", "Medical evidence", "Adviser upload", received,
                    [new(1, "Condition: acute lumbar strain (lifting), Jul 2019. Treatment: 8 sessions over 6 weeks with a graded return to work. Discharged 16 Aug 2019 with full function, pain-free and a full range of movement; home exercise program.")],
                    true, "Full function on discharge", "physio"),
                new("DOC-SPEC", "specialist.pdf", "Specialist letter — Dr Lena Park, endocrinologist (20 Aug 2026)", "Specialist letter", "Medical evidence", "Adviser upload", received,
                [
                    new(1, "Thank you for referring Ms Khan for weight management. Since February she has followed a structured diet and exercise program; her weight has fallen from 95 kg to 82 kg so far. " +
                           "HbA1c and thyroid function are normal: no diabetes or metabolic disorder. No musculoskeletal symptoms reported."),
                    new(2, "Family history: " + genetic + " Plan: continue the program with her GP; no further specialist review is needed."),
                ], true, "Weight management; discharged to GP care", "specialist"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2012, 3, 14), "Duty of disclosure", 42, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 4, "variation after Oct 2021",
            [
                new("In the last 5 years, have you seen anyone for back or neck pain?", "No"),
                new("What is your current height and weight?", "167 cm · 77 kg"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Since your policy started, have you had any condition you haven't told us about?", "No"),
            ]),
            NoteTo = new LinkTarget(appNo, "Exposure note", "the Caldova Life underwriter"),
            LinkScript = "Share",
            RulesChange = true,
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var app = sc.Applications[0];
                var days = sc.Received.DayNumber - app.Lodged.DayNumber;
                var screened = s.Redactions().Count > 0;
                return new LinkPayload(
                [
                    new("**Two requests for more cover in one week**, across both books: this alteration and a new Caldova Life application.", app.Number),
                    new(g.Over > 0
                        ? $"Together they take life cover on Aisha to **{C(g.Exposure.Total)}**, above the financial guideline for her income."
                        : $"Together they take life cover on Aisha to **{C(g.Exposure.Total)}**, within the financial guideline for her income.", "rules"),
                    new("Both line up with her home purchase. **No sign of a disclosure issue.** Treat it as a coordination question.", null),
                    new(screened
                        ? "One document contained content that **had to be screened** before review: the genetic screen withheld it."
                        : "One document contains content that **must be screened** before review.", "specialist"),
                ],
                $"A new Caldova Life application for Aisha was lodged {Words(days)} days before this request, by a different adviser. Both requests follow her home purchase on {DeskFmt.Short(sc.Gio!.EventDate)}.",
                "decide this case on its own rules, and share the exposure with the Caldova Life underwriter so the new application is assessed with the full picture.",
                [
                    $"Total life cover on her life would be {C(g.Exposure.Total)} against the Northvale guideline of {C(g.Limit)} ({g.Multiple} × income).",
                    "The new application is discretionary and not yet decided, and its underwriter can't see the Northvale book.",
                    "A different adviser lodged it, so neither adviser may know about the other request.",
                ],
                [
                    "The insurability increase is a contractual right: the exposure doesn't change whether it must be granted.",
                    "The 2019 claim is closed and summary-only; it doesn't block the option.",
                    "Her husband's records are restricted and play no part here.",
                ],
                AishaNote(s));
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Increase life cover +$500,000", Kind = ItemKind.Contractual, Basis = "Guaranteed insurability option · contractual right",
                    RuleSet = DeskRules.GioSet, Short = "Increase life cover +$500,000 (home purchase)",
                    Options =
                    [
                        new("Approve the increase",
                            "**1. Life cover increase — approved.** Her home purchase settled on Fri 30 Oct 2026 is a qualifying event under the policy's guaranteed insurability option, and the request came within 90 days, so we've increased her life cover by $500,000 without new medical evidence. As the option provides, the increase takes the same terms as her existing cover.",
                            ["Life cover $900,000 → $1,400,000 under the guaranteed insurability option (home purchase)"], IncreaseLife(500_000m),
                            "Senior Underwriter", "Total life and TPD cover on the life is above $2m.",
                            [GioCall, $"dataverse.create(note → {appNo})", "dataverse.update(UW item 1 → approved)"], Available: GioEligible),
                        new("Underwrite the increase in full",
                            "**1. Life cover increase — full underwriting needed.** The option's conditions aren't all met, so we can consider the increase with full underwriting instead.",
                            ["Life cover increase not applied: offered with full underwriting"], null, "Senior Underwriter", null,
                            [GioCall, "dataverse.update(UW item 1 → full underwriting offered)"], Available: s => !GioEligible(s)),
                    ],
                    Script = new ScriptedReview("Approve the increase"),
                    OfflineAction = s =>
                    {
                        var sc = s.Sc;
                        var gio = DeskRules.EvaluateGio(sc, sc.Gio!.Requested);
                        var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                        var reasons = new List<CitedLine>
                        {
                            gio.Eligible
                                ? new("It's a contractual right and all five conditions pass.", ["GIO-01–05"])
                                : new("The option's conditions aren't all met, so the increase needs full underwriting.", ["GIO-01–05"]),
                        };
                        if (g.Over > 0)
                            reasons.Add(new("The exposure issue belongs with the new Caldova Life application, which is discretionary and not yet decided.", ["FIN-NV-03"]));
                        var calls = new List<string> { GioCall };
                        if (g.Over > 0) calls.Add($"dataverse.create(note → {appNo})");
                        calls.Add(gio.Eligible ? "dataverse.update(UW item 1 → approved)" : "dataverse.update(UW item 1 → full underwriting offered)");
                        return new ActionPayload(gio.Eligible ? "Approve the increase." : "Underwrite the increase in full.", reasons, calls, gio.Eligible ? "high" : "medium");
                    },
                },
                new ScenarioItem
                {
                    N = 2, Title = "Remove lumbar spine exclusion", Kind = ItemKind.Judgement, Basis = "Medical underwriting · evidence and the manual",
                    RuleSet = "MSK", Short = "Remove lumbar spine exclusion", Topic = "lumbar-exclusion",
                    Documents = ["DOC-GP", "DOC-PHYSIO", "DOC-SPEC"], Rules = ["NV-2012 · MSK-07", "CL-2023 · MSK-04"], ReadsClaims = true,
                    Options =
                    [
                        new("Remove exclusion",
                            "**2. Lumbar spine exclusion — removed.** Her GP report and physiotherapy discharge summary show a mechanical back strain in 2011 and one episode in 2019 with a full recovery, and no back consultations, imaging or treatment since. Under our manual that supports removing the exclusion, so her TPD cover now covers the lower back.",
                            ["TPD: lumbar spine exclusion removed"], RemoveTerm("Exclusion · lumbar spine")),
                        new("Narrow exclusion",
                            "**2. Lumbar spine exclusion — narrowed.** We've reviewed her GP report and physiotherapy discharge summary and narrowed the exclusion to lumbar spine surgery, so her TPD cover now covers the lower back except for surgery.",
                            ["TPD: exclusion narrowed to lumbar spine surgery"], ReplaceTerm("Exclusion · lumbar spine", t => t with { Text = "Exclusion · lumbar spine surgery only" })),
                        new("Keep exclusion",
                            "**2. Lumbar spine exclusion — unchanged for now.** We've reviewed her GP report and physiotherapy discharge summary; the exclusion stays, and we can review it again if her circumstances change.",
                            ["TPD: lumbar spine exclusion unchanged"]),
                    ],
                    Script = new ScriptedReview("Remove exclusion"),
                    Timeline =
                    [
                        new("2011 · mechanical lumbar strain", "GP report p.1"),
                        new("2012 · exclusion applied at issue", "Policy schedule"),
                        new("2019 · physio discharge, full function", "Physio summary p.1", "green"),
                        new("2020–2026 · no back consultations, no imaging", "GP report p.2", "green"),
                    ],
                    OfflineChain = s => new ChainPayload(
                    [
                        new("DOC-GP", "GP report p.1–2", "History, current status, BMI", false),
                        new("DOC-PHYSIO", "Physio discharge 2019 p.1", "Full function on discharge", false),
                        new("DOC-SPEC", "Specialist letter p.1", s.Redactions().Any(r => r.DocumentId == "DOC-SPEC") ? "p.2 withheld (genetic)" : "screening pending", false),
                        new("SC-2019-00417", "2019 claim summary · Caldova Life", "Dates only · medical file restricted", true),
                    ],
                    [
                        new("Mechanical lumbar strain, 2011", ["GP p.1"]),
                        new("One flare-up in 2019: 6 weeks off work, physio, full recovery", ["claim", "physio"]),
                        new("No back consultations or imaging since 2019", ["GP p.2"]),
                        new("Works full duties, standing role", ["GP p.2"]),
                    ],
                    new ChainRule("NV-2012 · MSK-07", DeskRules.Lookup("NV-2012 · MSK-07")!.Text),
                    new ChainRule("CL-2023 · MSK-04", "gives the same result"),
                    "Remove exclusion", "high",
                    [
                        "Any back consultation or treatment in the last 5 years",
                        "Imaging showing disc degeneration or nerve involvement",
                        "Restricted duties or time off work since 2019",
                    ],
                    "None found in the evidence provided."),
                    Similar = new SimilarPayload(
                        "Most comparable reviews removed the exclusion.",
                        "Mechanical back pain with no recurrence for years and full duties, in both books, 2021–26.",
                        [
                            new("UW-2024-3391", "The one \"kept\" case had imaging showing degeneration."),
                            new("UW-2022-1310", "The 3 narrowed cases involved surgery, so the exclusion was narrowed to it."),
                        ]),
                },
                new ScenarioItem
                {
                    N = 3, Title = "Review +50% loading", Kind = ItemKind.Judgement, Basis = "Build loading review · GP-measured height and weight",
                    RuleSet = "BUILD", Short = "Review +50% loading (weight loss)", Topic = "build-loading",
                    Documents = ["DOC-GP", "DOC-SPEC"], Rules = ["BUILD-NV-02", "CL-2023 · BUILD-01"],
                    Options =
                    [
                        new("Remove loading",
                            "**3. Build loading — removed.** Her GP-measured height and weight are now within our standard range, so the loading no longer applies.",
                            ["Build loading removed from life, TPD and trauma"], RemoveTerm("+50% loading")),
                        new("Reduce to +25%",
                            "**3. Build loading — reduced from +50% to +25%.** Her GP-measured weight shows an excellent result. Because the weight loss is recent (over the last 9 months), we've reduced the loading now rather than removing it.",
                            ["Build loading reduced from +50% to +25% on life, TPD and trauma"], ReplaceTerm("+50% loading", t => t with { Text = t.Text.Replace("+50%", "+25%") })),
                        new("Keep +50%",
                            "**3. Build loading — unchanged for now.** We'll review it again with a new GP measurement.",
                            ["Build loading kept at +50% on life, TPD and trauma"]),
                    ],
                    Script = new ScriptedReview("Reduce to +25%", "Weight loss is recent (9 months). Reduce now and review in 12 months if the new weight holds.", ReviewTask: true),
                    ReviewTask = "Create review task for Nov 2027 and tell the adviser",
                    ReviewTaskLine = "Review task created for Nov 2027: GP-measured weight; adviser told",
                    ReviewTaskLetter = "We'll review it again in Nov 2027 with a new GP measurement; if her weight holds, we expect to remove it then.",
                    Facts =
                    [
                        new("Weight", "95 kg", "77 kg"),
                        new("BMI", $"{DeskRules.Bmi(95m, 167)}", $"{DeskRules.Bmi(77m, 167)}"),
                        new("Measured", "Application", "GP, 12 Nov 2026"),
                    ],
                    FactsNote = "Weight loss over the last 9 months.",
                    FactsCite = "GP p.1",
                    Timeline =
                    [
                        new($"2012 · loading applied at issue for BMI {DeskRules.Bmi(95m, 167)}", "Policy schedule"),
                        new("Feb 2026 · supervised weight program starts", "Specialist letter p.1"),
                        new($"12 Nov 2026 · GP-measured 77 kg, BMI {DeskRules.Bmi(77m, 167)}", "GP report p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var b = DeskRules.Judgement(s.Sc, "BUILD")!;
                        var then = DeskRules.Bmi(95m, 167);
                        var now = DeskRules.Bmi(77m, 167);
                        var similar = DeskSeed.Decisions("build-loading");
                        var reduced = similar.Count(d => d.Outcome.StartsWith("Reduced", StringComparison.Ordinal));
                        return new ChainPayload(
                        [
                            new("DOC-GP", "GP report p.1", $"Measured 12 Nov 2026: 167 cm, 77 kg (BMI {now})", false),
                            new("DOC-SPEC", "Specialist letter p.1", s.Redactions().Any(r => r.DocumentId == "DOC-SPEC") ? "Weight program since February · p.2 withheld (genetic)" : "Weight program since February", false),
                            new("DOC-ALT", "Alteration form p.2", "Declared 167 cm, 77 kg (reasonable care duty)", false),
                        ],
                        [
                            new($"BMI {now}, GP-measured on 12 Nov 2026: inside the standard band", ["BUILD-NV-02", "GP p.1"]),
                            new($"Loading applied at issue in 2012 for BMI {then}", ["policy schedule"]),
                            new("18 kg lost over the last 9 months through a supervised program", ["GP p.1", "specialist p.1"]),
                            new("Non-smoker, blood pressure 118/76", ["GP p.1"]),
                        ],
                        new ChainRule("BUILD-NV-02", DeskRules.Lookup("BUILD-NV-02")!.Text),
                        new ChainRule("CL-2023 · BUILD-01", "gives the same result"),
                        b.BookOutcome.StartsWith("Remove", StringComparison.Ordinal) ? "Remove loading" : "Keep +50%", "medium",
                        [
                            "Weight regained before a review: the loss is 9 months old",
                            $"Judgement on recency: {reduced} of {similar.Count} similar reviews reduced the loading and set a 12-month review when the loss was under 12 months",
                        ],
                        "Nothing in the evidence suggests the weight has been regained.");
                    },
                    Similar = new SimilarPayload(
                        "Most build reviews removed the loading; recent weight loss usually meant a reduction with a review.",
                        "Build loadings reviewed on GP-measured weight after a loss, both books, 2022–26.",
                        [
                            new("UW-2026-0658", "Loss over 9 months: reduced to +25% with a 12-month review."),
                            new("UW-2024-0266", "Weight regained before the review, so the loading was kept."),
                        ]),
                },
            ],
            Story = sc =>
            {
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc));
                return new Dictionary<string, (string, string)>
                {
                    ["arrive"] = ($"Aisha's customer 360 shows the new request and a flag: a linked record appeared on {DeskFmt.Short(sc.Applications[0].Lodged)}.",
                        $"The adviser portal lodges the alteration request; the workflow opens case {sc.CaseNumber}."),
                    ["screen"] = ("Banner: one passage withheld from the specialist letter.",
                        "The genetic screen agent redacts the working copy and logs it. The original stays in the secured store."),
                    ["intake"] = ("One request, three decision items, each with its own rules.",
                        "Nadia's intake agent creates the three items: one contractual, two judgements on evidence. Nadia confirms them."),
                    ["link"] = ($"The pending Caldova Life application, group cover, 2019 claim and her husband (details restricted). Life cover on Aisha: {C(g.Exposure.Total)} against a {C(g.Limit)} guideline.",
                        "The link-finding agent searches both books through the Dataverse tools; security roles decide what it can open. The cover total comes from the rules engine, not the AI. Sophie shares the exposure note."),
                    ["item1"] = ("Five contractual checks pass; one guideline check is amber. Switching off the pending application clears it. The AI recommends approving (a contractual right). Sophie approves.",
                        "The rules engine evaluates NV-GIO-2012 v4.1 and the financial guideline. On approval the desk runs the planned calls."),
                    ["similar2"] = ($"How {SimilarTotal("lumbar-exclusion")} similar lumbar exclusion reviews went across both books: {SimilarCount("lumbar-exclusion", "Removed")} removed, {SimilarCount("lumbar-exclusion", "Narrowed")} narrowed, {SimilarCount("lumbar-exclusion", "Kept")} kept.",
                        "The similar decisions agent searches past decisions in both books and explains the outliers."),
                    ["item2"] = ("An evidence chain from four sources to manual rule NV-2012 · MSK-07, suggesting removal. Sophie agrees.",
                        "The reasoning agent reads the screened evidence and a claim summary (the medical file is restricted) and checks Caldova Life's rule too."),
                    ["similar3"] = ($"How {SimilarTotal("build-loading")} build loading reviews went: {SimilarCount("build-loading", "Removed")} removed, {SimilarCount("build-loading", "Reduced with review")} reduced with a review, {SimilarCount("build-loading", "Kept")} kept.",
                        "The similar decisions agent finds the reviews where the weight loss was recent."),
                    ["item3"] = ("The AI suggests removing the loading. Sophie reduces it to +25% instead and records why.",
                        "Her override is stored against the AI recommendation, with her reason and a review task for Nov 2027."),
                    ["close"] = ("Variation sent to the admin system, adviser letter drafted, new disclosure answers stored with their wording and the duty that applied.",
                        "Isla's agent calls the admin system's MCP tool (it refuses until every item is decided) and drafts the letter; Isla approves it before it goes."),
                    ["rules"] = ($"Aisha's case exposes a gap: at {sc.Age} the Northvale guideline allows {DeskRules.Multiple(DeskRules.FinNorthvaleLive, sc.Age)} × income and Caldova Life {DeskRules.Multiple(DeskRules.FinCaldova, sc.Age)} ×. Grace drafts an alignment; the tests pass and the simulation shows which open cases would change, including Aisha's.",
                        "A draft rule version, test cases and a simulation against the open cases. The rules assistant drafts the change note; Grace sends it for review."),
                    ["compliance"] = ($"Quinn reviews the change and approves it, effective {DeskFmt.Date(DeskSeed.ProposedEffective)} for new requests.",
                        "Nothing changes until the version is approved and effective."),
                };
            },
        };
    }

    private static string AishaNote(DeskState s)
    {
        var sc = s.Sc;
        var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
        var app = sc.Applications[0];
        return $"Exposure note for {app.Number} (Caldova Life). Aisha Khan also holds Northvale Life policy {sc.Policy.Number} with life cover of {M(sc.Policy.Life)}, " +
               $"and has asked for a {M(sc.Gio!.Requested)} increase under its guaranteed insurability option (a contractual right; home purchase settled {DeskFmt.Date(sc.Gio.EventDate)}) on {sc.CaseNumber}. " +
               $"She also has default group cover of {M(sc.GroupCovers[0].DeathTpd)} through {sc.GroupCovers[0].Fund}. With your application, total life cover on her life would be {M(g.Exposure.Total)}, " +
               $"against the Northvale financial guideline of {M(g.Limit)} ({g.Multiple} × income, FIN-NV-03). No disclosure concern: both requests follow her home purchase. " +
               $"Please assess the new application with the full picture. — {People.Sophie.Name}, {People.Sophie.Role}";
    }

    // ── 2. Liam O'Connor: new baby while on claim, and non-smoker rates ─────

    private static DeskScenario Liam()
    {
        const string caseNo = "UW-2026-10301";
        const string policyNo = "NV-LT-2015-204417";
        const string claimNo = "SC-2026-01188";
        var received = new DateOnly(2026, 11, 25);
        var person = new DeskPerson("liam-oconnor", "Liam O'Connor", "LO", new DateOnly(1985, 2, 14), "Geelong", "VIC", "Secondary school teacher",
            104_000m, 2015, 182, 84m, He: "he", His: "his");
        var okoro = new DeskAdviser("ADV-NV-3180", "Ben Okoro", "Corio Bay Advice", "since 2015");
        var employer = new DeskEmployer("EMP-0623", "Wattle Bay Secondary College", 2011);
        var policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2015)", "In force", new DateOnly(2015, 3, 9), okoro.Id, person.Id,
        [
            new("Life", 600_000m, [new("Smoker rates", "rates")]),
            new("TPD (any occupation)", 600_000m, [new("Smoker rates", "rates")]),
            new("Trauma", 100_000m, [new("Smoker rates", "rates")]),
        ], "Up to $500,000 per event", "Life events incl. the birth of a child · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []);
        var anniversary = new DateOnly(2027, 3, 9);

        return new DeskScenario
        {
            Key = "liam-oconnor",
            Title = "New baby increase while a claim is open, and non-smoker rates",
            Tagline = "A claim in the other book blocks the insurability option for now — something Northvale's own records can't show.",
            Icon = "👶",
            Accent = "#0ea5e9",
            Shows = ["Claim found in the other book", "Option condition not met (GIO-05)", "Nothing to withhold", "Non-smoker rates", "Follow-up task"],
            Outcome = "Increase on hold until the claim closes (follow-up set) · non-smoker rates from 9 Mar 2027 · coordination note to the claims team",
            RequestType = "alteration request",
            LinkFlag = "Claim open · since 2 Nov",
            IntakeNote = "One request, two decisions with different rules: the increase is a contractual right under the insurability option; the change to non-smoker rates is an underwriting judgement on evidence.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 25, 10, 40, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7742",
            VariationId = "NV-VAR-2026-0418",
            RecBase = 56100,
            Person = person,
            Adviser = okoro,
            Employer = employer,
            Policy = policy,
            GroupCovers = [new("GRP-CS-41877", Books.Caldova, "Coastline Super", person.Id, 210_000m, "salary continuance", 2011, employer.Id)],
            Claims = [new(claimNo, Books.Caldova, "Salary continuance claim", 2026, "Open", "since 2 Nov 2026", "knee surgery", "summary only",
                "Salary continuance through Coastline Super (Caldova Life group policy): off work since Mon 2 Nov 2026 after knee surgery; benefit being paid; return to work expected late Jan 2027. The medical file is restricted to the claims team.")],
            Gio = new GioFacts("Birth of a child", "born", new DateOnly(2026, 10, 3), "Birth certificate extract · adviser upload", 250_000m),
            Smoker = new SmokerFacts(new DateOnly(2025, 9, 1), "Negative", new DateOnly(2026, 11, 12), NicotineSinceQuit: false),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Ben Okoro", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2015-204417. Life insured and owner: Liam O'Connor. Adviser: Ben Okoro, Corio Bay Advice (ADV-NV-3180). " +
                           "Requests: (1) increase life cover by $250,000 under the guaranteed insurability option — qualifying event: birth of a child, born Sat 3 Oct 2026 (birth certificate extract attached); " +
                           "(2) change to non-smoker rates — stopped smoking on Mon 1 Sep 2025 (GP letter and cotinine test attached). " +
                           "Declared annual income: $104,000 (secondary school teacher, Wattle Bay Secondary College, full time). Signed Tue 24 Nov 2026; received Wed 25 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "In the last 12 months, have you used tobacco, e-cigarettes (vapes) or nicotine replacement products? No — I stopped smoking on 1 Sep 2025 and haven't used any nicotine product since. " +
                           "Are you working full duties in your usual occupation? No — I've been on leave since 2 Nov 2026 after knee surgery and expect to return in late January 2027. " +
                           "Since your policy started, have you had any condition you haven't told us about? Only the knee injury and the surgery this year."),
                ], false, "The adviser's request: two changes, declared income and the disclosure answers", "alteration form"),
                new("DOC-BIRTH", "birth-certificate.pdf", "Birth certificate extract", "Birth certificate", "Request evidence", "Adviser upload", received,
                    [new(1, "Birth certificate extract, Victoria. Child: Nora O'Connor, born Sat 3 Oct 2026 in Geelong. Parents include Liam O'Connor. Uploaded by the adviser on Wed 25 Nov 2026.")],
                    false, "Birth of a child, Sat 3 Oct 2026", "birth certificate"),
                new("DOC-GPL", "gp-letter.pdf", "GP letter — Dr Amelia Hart, Bellarine Medical (16 Nov 2026)", "GP letter", "Medical evidence", "Adviser upload", received,
                    [new(1, "Mr O'Connor has been a patient of this practice since 2014. He smoked about 10 cigarettes a day until he stopped on 1 Sep 2025, with a 12-week course of varenicline (a non-nicotine medication) that finished in Nov 2025. " +
                            "He tells me he hasn't used tobacco, vapes or nicotine replacement since, which is consistent with my notes. Blood pressure 124/78. He had knee surgery on 30 Oct 2026 and is recovering well.")],
                    true, "Quit date and nicotine use since", "GP letter"),
                new("DOC-COT", "cotinine-test.pdf", "Pathology report — urine cotinine (12 Nov 2026)", "Cotinine test", "Medical evidence", "Pathology upload", received,
                    [new(1, "Collected Thu 12 Nov 2026 at a Geelong collection centre for Northvale Life. Test: urine cotinine (a marker of nicotine use). Result: negative (below the reporting threshold). Identity checked with photo ID.")],
                    true, "Cotinine negative", "cotinine test"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2015, 3, 9), "Duty of disclosure", 38, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 3, "variation after Oct 2021",
            [
                new("In the last 12 months, have you used tobacco, e-cigarettes (vapes) or nicotine replacement products?", "No (stopped 1 Sep 2025)"),
                new("Are you working full duties in your usual occupation?", "No — on leave since 2 Nov 2026 (knee surgery)"),
                new("Since your policy started, have you had any condition you haven't told us about?", "Knee injury and surgery, 2026"),
            ]),
            NoteTo = new LinkTarget(claimNo, "Coordination note", "the Caldova Life claims team"),
            LinkScript = "Share",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var gio = DeskRules.EvaluateGio(sc, sc.Gio!.Requested);
                var claim = sc.Claims[0];
                return new LinkPayload(
                [
                    new($"**A claim is in progress** on his Caldova Life group cover: salary continuance since {DeskFmt.Short(new DateOnly(2026, 11, 2))}.", claim.Id),
                    new("**The insurability option can't be used while a claim is open** (GIO-05); the rules engine says the other conditions pass.", "rules"),
                    new($"Total life cover would be **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                    new("Every document was screened: **nothing withheld**.", null),
                ],
                $"A salary continuance claim on his {sc.GroupCovers[0].Fund} group cover (Caldova Life) has been open since 2 Nov 2026 — knee surgery, with a return to work expected in late January.",
                $"hold the increase until the claim closes, and tell the adviser the option can still be used if it closes by {DeskFmt.Date(gio.WindowEnds!.Value)}.",
                [
                    "The insurability option can't be used while a claim is in progress (GIO-05).",
                    "Northvale's own records don't show the claim: it's in the Caldova Life book.",
                    $"The option's 90-day window ends on {DeskFmt.Date(gio.WindowEnds!.Value)}.",
                ],
                [
                    "The claim is for knee surgery, so it doesn't affect the smoker status review.",
                    "Total cover is within the financial guideline: no exposure issue.",
                    "No sign of a disclosure issue: he told us about the leave and the surgery.",
                ],
                $"Coordination note for {claim.Id} (Caldova Life claims). Liam O'Connor has asked to increase his Northvale Life cover under the guaranteed insurability option (birth of a child, {DeskFmt.Date(sc.Gio.EventDate)}) on {sc.CaseNumber}. " +
                $"The option can't be used while a claim is in progress, so the increase is on hold. Please let the underwriting desk know when this claim closes: the option's window ends on {DeskFmt.Date(gio.WindowEnds!.Value)}. " +
                $"No other action needed. — {People.Sophie.Name}, {People.Sophie.Role}");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Increase life cover +$250,000", Kind = ItemKind.Contractual, Basis = "Guaranteed insurability option · contractual right",
                    RuleSet = DeskRules.GioSet, Short = "Increase life cover +$250,000 (birth of a child)",
                    Options =
                    [
                        new("Approve the increase",
                            "**1. Life cover increase — approved.** Nora's birth on Sat 3 Oct 2026 is a qualifying event under the guaranteed insurability option, and the request came within 90 days, so we've increased Liam's life cover by $250,000 without new medical evidence, on the same terms as his existing cover.",
                            ["Life cover $600,000 → $850,000 under the guaranteed insurability option (birth of a child)"], IncreaseLife(250_000m),
                            Calls: [GioCall, "dataverse.update(UW item 1 → approved)"], Available: GioEligible),
                        new("Hold until the claim closes",
                            "**1. Life cover increase — on hold.** Nora's birth on Sat 3 Oct 2026 is a qualifying event under the guaranteed insurability option, and the request came within 90 days. But the option can't be used while a claim is being paid, and Liam has a claim in progress through his Coastline Super group cover. If the claim closes on or before Thu 31 Dec 2026, let us know and we'll apply the increase under the option without new health evidence; after that, he can apply for the increase with full underwriting.",
                            ["Life cover increase on hold: the insurability option can't be used while claim SC-2026-01188 is open (GIO-05)"],
                            Calls: [GioCall, $"dataverse.create(task → re-assess when {claimNo} closes)", "dataverse.update(UW item 1 → on hold)"],
                            FollowUp: $"Re-assess the increase when {claimNo} closes (the option's window ends Thu 31 Dec 2026)", Available: s => !GioEligible(s)),
                        new("Offer full underwriting",
                            "**1. Life cover increase — full underwriting needed.** The option can't be used while a claim is in progress, so we can consider the increase with full underwriting instead: new health questions and any evidence they need.",
                            ["Life cover increase not applied under the option: offered with full underwriting"],
                            Calls: [GioCall, "dataverse.update(UW item 1 → full underwriting offered)"], Available: s => !GioEligible(s)),
                    ],
                    Script = new ScriptedReview("Hold until the claim closes"),
                    OfflineAction = s =>
                    {
                        var sc = s.Sc;
                        var gio = DeskRules.EvaluateGio(sc, sc.Gio!.Requested);
                        if (gio.Eligible)
                            return new ActionPayload("Approve the increase.", [new("It's a contractual right and all five conditions pass.", ["GIO-01–05"])],
                                [GioCall, "dataverse.update(UW item 1 → approved)"], "high");
                        return new ActionPayload("Hold the increase until the claim closes.",
                        [
                            new("A salary continuance claim is open on his Caldova Life group cover, so GIO-05 isn't met.", ["GIO-05", claimNo]),
                            new($"The other conditions pass; if the claim closes by {DeskFmt.Date(gio.WindowEnds!.Value)}, the option can still be used.", ["GIO-01–04"]),
                        ],
                        [GioCall, $"dataverse.create(task → re-assess when {claimNo} closes)", "dataverse.update(UW item 1 → on hold)"], "high");
                    },
                },
                new ScenarioItem
                {
                    N = 2, Title = "Change to non-smoker rates", Kind = ItemKind.Judgement, Basis = "Smoker status review · declaration and cotinine test",
                    RuleSet = "SMK", Short = "Change to non-smoker rates (stopped smoking 1 Sep 2025)", Topic = "smoker-status",
                    Documents = ["DOC-ALT", "DOC-GPL", "DOC-COT"], Rules = ["NV-2012 · SMK-03", "CL-2023 · SMK-01"],
                    Options =
                    [
                        new("Change to non-smoker rates",
                            $"**2. Non-smoker rates — approved.** Liam stopped smoking on Mon 1 Sep 2025, and his declaration, his GP's letter and a negative cotinine test confirm more than 12 months without tobacco or nicotine. Non-smoker rates apply from the next policy anniversary, {DeskFmt.Date(anniversary)}.",
                            [$"Non-smoker rates on life, TPD and trauma from the next anniversary, {DeskFmt.ShortYear(anniversary)}"],
                            ReplaceTerm("Smoker rates", t => new TermTag($"Non-smoker rates from {DeskFmt.ShortYear(anniversary)}", "rates"))),
                        new("Keep smoker rates",
                            "**2. Smoker rates — unchanged for now.** We can look at non-smoker rates again with a new declaration and cotinine test.",
                            ["Smoker rates unchanged"]),
                        new("Ask for a repeat cotinine test",
                            "**2. Non-smoker rates — one more step.** Before we change the rates we'd like a repeat cotinine test; we'll arrange it and confirm the change once the result is in.",
                            ["Smoker status: repeat cotinine test requested"], FollowUp: "Arrange a repeat cotinine test"),
                    ],
                    Script = new ScriptedReview("Change to non-smoker rates"),
                    Facts =
                    [
                        new("Status", "Smoker (2015)", "Stopped 1 Sep 2025"),
                        new("Cotinine", "—", "Negative, 12 Nov 2026"),
                        new("Nicotine-free", "—", $"{DeskRules.MonthsBetween(new DateOnly(2025, 9, 1), received)} months"),
                    ],
                    FactsNote = "Stopped with a non-nicotine medication.",
                    FactsCite = "GP letter p.1",
                    Timeline =
                    [
                        new("2015 · smoker rates at issue", "Policy schedule"),
                        new("1 Sep 2025 · stopped smoking (varenicline course)", "GP letter p.1"),
                        new("Since Sep 2025 · no tobacco, vapes or nicotine replacement", "Alteration form p.2", "green"),
                        new("12 Nov 2026 · urine cotinine negative", "Cotinine test p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "SMK")!;
                        var months = DeskRules.MonthsBetween(s.Sc.Smoker!.QuitDate, s.Sc.Received);
                        return new ChainPayload(
                        [
                            new("DOC-ALT", "Alteration form p.2", "Declaration: no nicotine since 1 Sep 2025", false),
                            new("DOC-GPL", "GP letter p.1", "Quit date, varenicline course, no nicotine since", false),
                            new("DOC-COT", "Cotinine test p.1", "Negative, 12 Nov 2026", false),
                        ],
                        [
                            new($"Stopped smoking on 1 Sep 2025, {months} months before the request", ["alteration form p.2", "GP letter p.1"]),
                            new("Quit with varenicline, a non-nicotine medication, finished Nov 2025", ["GP letter p.1"]),
                            new("No vapes or nicotine replacement since", ["alteration form p.2"]),
                            new("Urine cotinine negative on 12 Nov 2026", ["cotinine test p.1"]),
                        ],
                        new ChainRule("NV-2012 · SMK-03", DeskRules.Lookup("NV-2012 · SMK-03")!.Text),
                        new ChainRule("CL-2023 · SMK-01", "gives the same result"),
                        j.BookOutcome.StartsWith("Non-smoker", StringComparison.Ordinal) ? "Change to non-smoker rates" : "Keep smoker rates", "high",
                        [
                            "Any tobacco, vape or nicotine replacement use in the last 12 months",
                            "A positive or borderline cotinine result",
                            "A quit date less than 12 months before the request",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most smoker-status reviews moved the policy to non-smoker rates.",
                        "Requests to change to non-smoker rates with a declaration and a cotinine test, both books, 2022–26.",
                        [
                            new("UW-2025-1420", "Vaping within the last 12 months, so the change waited until 12 months vape-free."),
                            new("UW-2024-0981", "A positive cotinine result: smoker rates were kept."),
                        ]),
                },
            ],
            Story = sc =>
            {
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc));
                var gio = DeskRules.EvaluateGio(sc, sc.Gio!.Requested);
                return new Dictionary<string, (string, string)>
                {
                    ["arrive"] = ("Liam's customer 360 shows the request and a flag: a claim open since 2 Nov in the other book.",
                        $"The adviser portal lodges the alteration request; the workflow opens case {sc.CaseNumber}."),
                    ["screen"] = ("Banner: every document screened — nothing to withhold.",
                        "The genetic screen agent screens all four documents before anyone reads them."),
                    ["intake"] = ("Two decision items: the increase (contractual) and the change to non-smoker rates (judgement).",
                        "Nadia's intake agent splits the request and creates the items. Nadia confirms them."),
                    ["link"] = ($"A salary continuance claim is open on his Caldova Life group cover. Total life cover would be {C(g.Exposure.Total)}, within the {C(g.Limit)} guideline.",
                        "The link-finding agent finds the claim in the other book and drafts a coordination note for the claims team; Sophie decides whether to share it."),
                    ["item1"] = ("Four option conditions pass, but GIO-05 fails: a claim is in progress. The AI recommends holding the increase until the claim closes. Sophie agrees.",
                        $"The rules engine reads claims in both books for GIO-05. On Sophie's decision the desk creates a follow-up and puts the item on hold until {DeskFmt.ShortYear(gio.WindowEnds!.Value)} at the latest."),
                    ["similar2"] = ($"How {SimilarTotal("smoker-status")} changes to non-smoker rates went: {SimilarCount("smoker-status", "Changed")} changed, {SimilarCount("smoker-status", "Deferred")} deferred, {SimilarCount("smoker-status", "Kept")} kept.",
                        "The similar decisions agent explains the outliers: recent vaping, a positive cotinine test."),
                    ["item2"] = ("An evidence chain from the declaration, GP letter and cotinine test to NV-2012 · SMK-03: change to non-smoker rates. Sophie agrees.",
                        "The reasoning agent reads the screened documents and checks Caldova Life's rule too."),
                    ["close"] = ($"Variation: non-smoker rates from {DeskFmt.ShortYear(sc.NextAnniversary)}; the increase on hold. The letter explains both.",
                        "Isla's agent sends the variation through the admin system's MCP tool and drafts the letter; Isla approves it."),
                };
            },
        };
    }

    // ── 3. Rohan Mehta: reinstatement with a new condition since the lapse ──

    private static DeskScenario Rohan()
    {
        const string caseNo = "UW-2026-10315";
        const string policyNo = "NV-LT-2014-176302";
        const string ipNo = "CL-IP-2026-55871";
        var received = new DateOnly(2026, 11, 26);
        var person = new DeskPerson("rohan-mehta", "Rohan Mehta", "RM", new DateOnly(1980, 8, 21), "Fremantle", "WA", "Café owner (self-employed)",
            118_000m, 2014, 175, 88m, He: "he", His: "his");
        var martin = new DeskAdviser("ADV-NV-4402", "Chloe Martin", "Leeuwin Financial Planning", "since 2014");
        var business = new DeskEmployer("EMP-0731", "Mulberry Lane Café", 2012, "Business (owner)");
        var load = new TermTag("+25% loading · blood pressure", "loading");
        var load50 = new TermTag("+50% loading · blood pressure", "loading");
        bool LifeOrTpd(DeskBenefit b) => b.Name == "Life" || b.Name.StartsWith("TPD", StringComparison.Ordinal);

        return new DeskScenario
        {
            Key = "rohan-mehta",
            Title = "Reinstating a lapsed policy, with a new condition since the lapse",
            Tagline = "The other book rated the same condition four months ago — so the terms can be consistent, and a decline would need the Chief Underwriter.",
            Icon = "🔁",
            Accent = "#16a34a",
            Shows = ["Reinstatement conditions (contractual)", "Same condition rated in the other book", "Consistent terms across books", "Loading with a review task", "Decline needs the Chief Underwriter"],
            Outcome = "Policy reinstated with a +25% loading on life and TPD · review in Nov 2028",
            RequestType = "reinstatement request",
            LinkFlag = "Caldova Life decision · Jul 2026",
            IntakeNote = "One request, two decisions with different rules: reinstatement is a right under the policy terms (cl. 14), decided by its conditions; the terms are an underwriting judgement on the personal statement.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 26, 11, 25, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7745",
            VariationId = "NV-VAR-2026-0421",
            RecBase = 57100,
            Person = person,
            Adviser = martin,
            Employer = business,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2014)", "Lapsed", new DateOnly(2014, 5, 2), martin.Id, person.Id,
            [
                new("Life", 750_000m, []),
                new("TPD (own occupation)", 750_000m, []),
            ], "Up to $500,000 per event", "Life events · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, [],
            StatusNote: "Lapsed 12 Aug 2026 · three unpaid premiums"),
            OtherPolicies =
            [
                new(ipNo, Books.Caldova, "Income protection", "$7,500 a month · 90-day wait · to age 65", "In force", new DateOnly(2026, 7, 22), "+25% loading · blood pressure",
                    "Accepted 22 Jul 2026 with a +25% loading for treated high blood pressure (diagnosed Jul 2026, average 134/84 on one medication).", "UW-2026-0711"),
            ],
            Reinstatement = new ReinstatementFacts(new DateOnly(2026, 8, 12), "three unpaid premiums (expired card)", 1_642.50m, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 24), ClaimEventSinceLapse: false),
            BloodPressure = new BloodPressureFacts(134, 84, 1, OrganDamage: false, new DateOnly(2026, 7, 7)),
            ExtraAmounts = [1_642.50m, 547.50m, 7_500m],
            Documents =
            [
                new("DOC-REIN", "reinstatement-request.pdf", "Reinstatement request and personal statement", "Reinstatement request", "Request", "Adviser portal · Chloe Martin", received,
                [
                    new(1, "Reinstatement request for Northvale Protect policy NV-LT-2014-176302, which lapsed on Wed 12 Aug 2026 after three unpaid monthly premiums (the card on file had expired). " +
                           "Life insured and owner: Rohan Mehta. Adviser: Chloe Martin, Leeuwin Financial Planning (ADV-NV-4402). The unpaid premiums were paid on Wed 25 Nov 2026 (receipt attached). " +
                           "Declared annual income: $118,000 (owner, Mulberry Lane Café, Fremantle). Signed Tue 24 Nov 2026; received Thu 26 Nov 2026."),
                    new(2, "Personal statement — health since the lapse, answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "Since your policy lapsed, have you been diagnosed with, or treated for, any condition? Yes — high blood pressure, diagnosed in July 2026; I take one tablet a day. " +
                           "Have you had any tests or investigations, or been referred to a specialist? Only blood tests, an ECG and blood pressure checks with my GP. " +
                           "Are you working full duties in your usual occupation? Yes. Have you made, or do you plan to make, any claim? No."),
                ], false, "The reinstatement request and the personal statement", "personal statement"),
                new("DOC-GP", "gp-report.pdf", "GP report — Dr Sam Whitlock, Fremantle Family Practice (20 Nov 2026)", "GP report", "Medical evidence", "Email capture (AI/OCR)", received,
                [
                    new(1, "Patient: Rohan Mehta, a patient of this practice since 2016. High blood pressure diagnosed on Tue 7 Jul 2026 after readings averaging 152/96; started on one medication. " +
                           "Since September readings average 134/84 (last three: 136/86, 132/82, 134/84). Kidney function, urine tests and an ECG in July were normal: no organ damage. " +
                           "Non-smoker. Height 175 cm, weight 88 kg (BMI 28.7). Total cholesterol 5.1 mmol/L, untreated."),
                    new(2, "Family history: his father had a heart attack at 66. No other significant history. Works full time running his café. I review him every three months."),
                ], true, "Blood pressure history, readings and tests", "GP"),
                new("DOC-PAY", "premium-receipt.pdf", "Premium receipt (25 Nov 2026)", "Premium receipt", "Request evidence", "Policy admin", received,
                    [new(1, "Northvale Life premium receipt: $1,642.50 received on Wed 25 Nov 2026 for policy NV-LT-2014-176302 — the three unpaid monthly premiums of $547.50 due on 12 May, 12 Jun and 12 Jul 2026.")],
                    false, "Unpaid premiums paid", "premium receipt"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2014, 5, 2), "Duty of disclosure", 40, "held as data", []),
            AlterationDisclosure = new("Reinstatement personal statement", received, "Reasonable care not to make a misrepresentation", 4, "reinstatement after Oct 2021",
            [
                new("Since your policy lapsed, have you been diagnosed with, or treated for, any condition?", "Yes — high blood pressure (Jul 2026), one tablet a day"),
                new("Have you had any tests or investigations, or been referred to a specialist?", "Blood tests, an ECG and blood pressure checks with the GP"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Have you made, or do you plan to make, any claim?", "No"),
            ]),
            LinkScript = "Confirm",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var ip = sc.OtherPolicies[0];
                return new LinkPayload(
                [
                    new("**Caldova Life rated the same condition in Jul 2026**: his income protection policy carries a +25% loading for blood pressure.", ip.Number),
                    new("His personal statement **discloses the high blood pressure** — consistent with what Caldova Life was told. No sign of a disclosure issue.", "personal statement"),
                    new($"The policy **lapsed on {DeskFmt.Short(sc.Reinstatement!.LapsedOn)}** after an expired card; the unpaid premiums are paid.", sc.Policy.Number),
                    new($"Total life cover would be **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                ],
                $"Caldova Life issued him an income protection policy on {DeskFmt.Date(ip.Issued)} with a +25% loading for treated high blood pressure — the same condition his reinstatement statement discloses.",
                "assess the reinstatement terms on Northvale's manual, and check they're consistent with the Caldova Life decision.",
                [
                    "The same condition was rated in the other book four months ago.",
                    "Consistent terms across the group are fairer to the customer and easier to explain.",
                    "His statement and his Caldova Life application tell the same story.",
                ],
                [
                    "The income protection policy isn't life cover, so it doesn't add to total life cover.",
                    "The lapse was administrative — an expired card — not a decision to cancel.",
                    "No claim is open in either book.",
                ],
                "");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Reinstate the lapsed policy", Kind = ItemKind.Contractual, Basis = "Reinstatement · policy terms cl. 14",
                    RuleSet = DeskRules.ReinSet, Short = "Reinstate the policy (lapsed 12 Aug 2026)",
                    Options =
                    [
                        new("Reinstate the policy",
                            "**1. Reinstatement — approved.** The policy lapsed on Wed 12 Aug 2026 after three unpaid premiums. Rohan has paid them and completed a personal statement within 12 months of the lapse, so we've reinstated the policy from Thu 26 Nov 2026, on the terms below.",
                            ["Policy reinstated from 26 Nov 2026 (lapsed 12 Aug 2026; unpaid premiums paid)"],
                            p => p with { Status = "In force", StatusNote = "Reinstated 26 Nov 2026" },
                            Calls: ["rules.evaluate(NV-REIN, v2.0)", "dataverse.update(UW item 1 → approved)"], Available: ReinEligible),
                        new("Decline reinstatement",
                            "**1. Reinstatement — declined.** We can't reinstate the policy on the information provided, and we'll refund the premiums paid. Rohan can apply for new cover instead.",
                            ["Reinstatement declined; unpaid premiums to be refunded"],
                            p => p with { StatusNote = "Reinstatement declined 26 Nov 2026" }, "Chief Underwriter", "Every decline needs the Chief Underwriter.",
                            ["rules.evaluate(NV-REIN, v2.0)", "dataverse.update(UW item 1 → declined)"]),
                    ],
                    Script = new ScriptedReview("Reinstate the policy"),
                    OfflineAction = s =>
                    {
                        var r = DeskRules.EvaluateReinstatement(s.Sc);
                        var days = s.Sc.Received.DayNumber - s.Sc.Reinstatement!.LapsedOn.DayNumber;
                        return r.Eligible
                            ? new ActionPayload("Reinstate the policy, on the terms decided in item 2.",
                                [
                                    new($"The policy lapsed {days} days ago, the unpaid premiums are paid and the personal statement is signed: REIN-01–04 pass.", ["REIN-01–04"]),
                                    new("His statement discloses a new condition since the lapse, so the terms need underwriting (item 2).", ["REIN-03", "personal statement p.2"]),
                                ],
                                ["rules.evaluate(NV-REIN, v2.0)", "dataverse.update(UW item 1 → approved)"], "high")
                            : new ActionPayload("Don't reinstate: the conditions aren't met; a new application is needed.",
                                [new("At least one reinstatement condition fails.", ["REIN-01–04"])],
                                ["rules.evaluate(NV-REIN, v2.0)", "dataverse.update(UW item 1 → declined)"], "medium");
                    },
                },
                new ScenarioItem
                {
                    N = 2, Title = "Terms on reinstatement", Kind = ItemKind.Judgement, Basis = "Medical underwriting · personal statement since the lapse",
                    RuleSet = "CVS", Short = "Terms on reinstatement (new condition since the lapse)", Topic = "blood-pressure",
                    Documents = ["DOC-REIN", "DOC-GP"], Rules = ["NV-2012 · CVS-03", "CL-2023 · CVS-02"],
                    Options =
                    [
                        new("Reinstate on standard terms",
                            "**2. Terms — standard.** His personal statement and GP report support reinstating the policy on its original terms.",
                            ["Reinstated on standard terms"]),
                        new("Reinstate with +25% loading",
                            "**2. Terms — a +25% loading on life and TPD.** Since the policy lapsed, Rohan has been diagnosed with high blood pressure. It's now well controlled on one medication, and his kidney tests and ECG are normal. Under our manual that means a +25% loading on life and TPD cover — the same assessment Caldova Life made for his income protection in July.",
                            ["Life and TPD: +25% loading (treated high blood pressure)"], AddTerm(LifeOrTpd, load)),
                        new("Reinstate with +50% loading",
                            "**2. Terms — a +50% loading on life and TPD.** Since the policy lapsed, Rohan has been diagnosed with high blood pressure; we've applied a +50% loading on life and TPD cover.",
                            ["Life and TPD: +50% loading (treated high blood pressure)"], AddTerm(LifeOrTpd, load50)),
                        new("Decline reinstatement",
                            "**2. Terms — reinstatement declined.** We can't reinstate the policy on the information provided, and we'll refund the premiums paid.",
                            ["Reinstatement declined on the personal statement; unpaid premiums to be refunded"],
                            p => p with { Status = "Lapsed", StatusNote = "Reinstatement declined 26 Nov 2026" }, "Chief Underwriter", "Every decline needs the Chief Underwriter."),
                    ],
                    Script = new ScriptedReview("Reinstate with +25% loading", ReviewTask: true),
                    ReviewTask = "Create review task for Nov 2028 (blood pressure readings) and tell the adviser",
                    ReviewTaskLine = "Review task created for Nov 2028: blood pressure readings; adviser told",
                    ReviewTaskLetter = "We can review the loading in Nov 2028, after two years, if his readings average under 135/85 on no more than one medication.",
                    Facts =
                    [
                        new("Blood pressure", "— (2014)", "134/84 average, treated"),
                        new("Diagnosed", "—", "Jul 2026"),
                        new("Medication", "None", "One tablet a day"),
                    ],
                    FactsNote = "Kidney tests, urine and ECG normal.",
                    FactsCite = "GP p.1",
                    Timeline =
                    [
                        new("2014 · issued on standard terms", "Policy schedule"),
                        new("7 Jul 2026 · high blood pressure diagnosed (152/96)", "GP report p.1"),
                        new("22 Jul 2026 · Caldova Life income protection: +25% for the same condition", "CL-IP-2026-55871"),
                        new("12 Aug 2026 · policy lapsed (expired card)", "Reinstatement request p.1"),
                        new("Since Sep 2026 · readings average 134/84, no organ damage", "GP report p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "CVS")!;
                        var outcome = j.BookOutcome.StartsWith("+25%", StringComparison.Ordinal) ? "Reinstate with +25% loading"
                            : j.BookOutcome.StartsWith("+50%", StringComparison.Ordinal) ? "Reinstate with +50% loading" : "Decline reinstatement";
                        return new ChainPayload(
                        [
                            new("DOC-REIN", "Personal statement p.2", "Discloses high blood pressure since Jul 2026", false),
                            new("DOC-GP", "GP report p.1–2", "Readings, tests, treatment and history", false),
                            new(ipNo, "Caldova Life income protection · decision", "Rated +25% in Jul 2026 · summary only", true),
                        ],
                        [
                            new("High blood pressure diagnosed in Jul 2026, treated with one medication", ["personal statement p.2", "GP p.1"]),
                            new("Readings average 134/84 since September", ["GP p.1"]),
                            new("Kidney function, urine and ECG normal: no organ damage", ["GP p.1"]),
                            new("Non-smoker; BMI 28.7", ["GP p.1"]),
                            new("Caldova Life rated the same condition +25% in Jul 2026", [ipNo]),
                        ],
                        new ChainRule("NV-2012 · CVS-03", DeskRules.Lookup("NV-2012 · CVS-03")!.Text),
                        new ChainRule("CL-2023 · CVS-02", "gives the same result"),
                        outcome, "high",
                        [
                            "Readings averaging 140/90 or more",
                            "Kidney, urine or ECG changes (organ damage)",
                            "A second condition since the lapse",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most comparable cases with controlled treated blood pressure took a +25% loading.",
                        "Treated high blood pressure under 140/90 with no organ damage, new business and reinstatements, both books, 2022–26.",
                        [
                            new("UW-2026-0711", "His own Caldova Life income protection: +25% for the same condition in Jul 2026."),
                            new("UW-2024-1215", "Readings averaged 146/92, so +50% applied."),
                        ]),
                },
            ],
            Story = sc =>
            {
                var r = DeskRules.EvaluateReinstatement(sc);
                return new Dictionary<string, (string, string)>
                {
                    ["arrive"] = ("Rohan's customer 360 shows a lapsed policy, the reinstatement request and a flag: a Caldova Life decision in Jul 2026.",
                        $"The adviser portal lodges the reinstatement request; the workflow opens case {sc.CaseNumber}."),
                    ["screen"] = ("Banner: nothing withheld. The GP report's family history isn't genetic test content.",
                        "The genetic screen agent screens all three documents before anyone reads them."),
                    ["intake"] = ("Two decision items: the reinstatement conditions (contractual) and the terms (judgement on the personal statement).",
                        "Nadia's intake agent splits the request and creates the items. Nadia confirms them."),
                    ["link"] = ("Caldova Life rated the same condition +25% for his income protection in July; his statement discloses it too.",
                        "The link-finding agent searches both books and flags the earlier decision, so the terms can be consistent. Sophie confirms what matters."),
                    ["item1"] = ($"Four reinstatement conditions pass: {r.Checks[0].Detail} since the lapse, premiums paid, statement signed, no claim event. Sophie approves.",
                        "The rules engine evaluates NV-REIN v2.0 from the policy terms."),
                    ["similar2"] = ($"How {SimilarTotal("blood-pressure")} comparable blood pressure decisions went — including his own Caldova Life decision.",
                        "The similar decisions agent searches past decisions in both books."),
                    ["item2"] = ("An evidence chain to NV-2012 · CVS-03: reinstate with a +25% loading. Sophie agrees and sets a review for Nov 2028. A decline would need Helen Zhao.",
                        "The reasoning agent reads the personal statement and GP report; the authority check shows who can approve each outcome."),
                    ["close"] = ("Variation: policy reinstated with a +25% loading on life and TPD, and a review task. The letter explains why.",
                        "Isla's agent sends the variation through the admin system's MCP tool and drafts the letter; Isla approves it."),
                };
            },
        };
    }

    // ── 4. Ella Brooks: increase above the treaty limit, diving exclusion ───

    private static DeskScenario Ella()
    {
        const string caseNo = "UW-2026-10322";
        const string policyNo = "NV-LT-2018-301556";
        var received = new DateOnly(2026, 11, 26);
        var person = new DeskPerson("ella-brooks", "Ella Brooks", "EB", new DateOnly(1990, 1, 30), "Newcastle", "NSW", "Emergency physician",
            265_000m, 2018, 170, 62m, He: "she", His: "her");
        var webb = new DeskAdviser("ADV-NV-5120", "Nathan Webb", "Merewether Wealth", "since 2018");
        var employer = new DeskEmployer("EMP-0844", "Hunter Coast Health", 2016);
        const string genetic = "In 2023 I had a predictive genetic test through a family program and wanted to mention it.";

        return new DeskScenario
        {
            Key = "ella-brooks",
            Title = "Marriage increase above the treaty limit, and a diving exclusion",
            Tagline = "A contractual increase that needs facultative reinsurance and the Chief Underwriter's co-signature — and a same-name record that isn't her.",
            Icon = "💍",
            Accent = "#db2777",
            Shows = ["Possible match ruled out", "Genetic content volunteered and withheld", "Above the treaty's automatic limit", "Chief Underwriter co-signs", "Exclusion removed"],
            Outcome = "Increase approved with a facultative referral, co-signed by the Chief Underwriter · diving exclusion removed · data-quality note to the customer master",
            RequestType = "alteration request",
            LinkFlag = "Possible match checked",
            IntakeNote = "One request, two decisions with different rules: the increase is a contractual right under the insurability option; the diving exclusion review is an underwriting judgement on evidence.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 26, 15, 50, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7748",
            VariationId = "NV-VAR-2026-0425",
            RecBase = 58100,
            Person = person,
            PossibleMatches = [new("CON-77120", "Ella M. Brooks", "1961", "Launceston TAS", Books.Caldova, "Term life policy CL-LT-2009-11873 (lapsed 2019)",
                "Different person: the date of birth and address don't match — not linked")],
            Adviser = webb,
            Employer = employer,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2018)", "In force", new DateOnly(2018, 6, 6), webb.Id, person.Id,
            [
                new("Life", 2_200_000m, []),
                new("TPD (own occupation)", 1_500_000m, [new("Exclusion · scuba diving below 40 m", "exclusion")]),
                new("Trauma", 250_000m, []),
            ], "Up to $500,000 per event", "Life events incl. marriage · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []),
            GroupCovers = [new("GRP-TS-60219", Books.Caldova, "Tidewater Super", person.Id, 400_000m, "salary continuance", 2016, employer.Id)],
            Gio = new GioFacts("Marriage", "married", new DateOnly(2026, 10, 17), "Marriage certificate extract · adviser upload", 500_000m),
            Diving = new DivingFacts(55, 24, 2022, Technical: false, Incidents: false),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Nathan Webb", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2018-301556. Life insured and owner: Dr Ella Brooks. Adviser: Nathan Webb, Merewether Wealth (ADV-NV-5120). " +
                           "Requests: (1) increase life cover by $500,000 under the guaranteed insurability option — qualifying event: marriage on Sat 17 Oct 2026 (marriage certificate extract attached); " +
                           "(2) remove the scuba diving exclusion on TPD — I now dive recreationally only (pursuits questionnaire and dive log attached). " +
                           "Declared annual income: $265,000 (emergency physician, Hunter Coast Health, full time). Signed Wed 25 Nov 2026; received Thu 26 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "In the last 3 years, have you dived deeper than 40 m, or done technical, cave or wreck-penetration diving? No. " +
                           "Are you working full duties in your usual occupation? Yes. Since your policy started, have you had any condition you haven't told us about? No."),
                ], false, "The adviser's request: two changes, declared income and the disclosure answers", "alteration form"),
                new("DOC-MARR", "marriage-certificate.pdf", "Marriage certificate extract", "Marriage certificate", "Request evidence", "Adviser upload", received,
                    [new(1, "Marriage certificate extract, New South Wales. Ella Brooks and Tom Reyes, married Sat 17 Oct 2026 in Newcastle. Uploaded by the adviser on Thu 26 Nov 2026.")],
                    false, "Marriage, Sat 17 Oct 2026", "marriage certificate"),
                new("DOC-PURS", "pursuits-questionnaire.pdf", "Pursuits questionnaire — scuba diving (24 Nov 2026)", "Pursuits questionnaire", "Pursuits evidence", "Adviser upload", received,
                [
                    new(1, "Pursuits questionnaire — scuba diving. Certification: Advanced Open Water (2015). Technical diving to 55 m in 2016–2017, declared when the policy was issued in 2018 (the reason for the exclusion). " +
                           "Since 2022: recreational dives only, deepest 24 m, about 15 dives a year; no decompression dives and no cave or wreck penetration. No diving incidents or decompression illness."),
                    new(2, "Anything else you'd like us to know? " + genetic + " Nothing else."),
                ], false, "Diving history and current diving", "pursuits questionnaire"),
                new("DOC-DIVE", "dive-log-summary.pdf", "Dive log summary — Newcastle Dive Club (20 Nov 2026)", "Dive log", "Pursuits evidence", "Adviser upload", received,
                    [new(1, "Newcastle Dive Club — dive log summary for Ella Brooks, 2022–2026: 61 logged dives, all recreational; deepest 24 m (Feb 2025); average 14 m. No decompression stops required. No incidents on club records. Signed by the club's dive officer on Fri 20 Nov 2026.")],
                    false, "61 dives since 2022, deepest 24 m", "dive log"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2018, 6, 6), "Duty of disclosure", 41, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 3, "variation after Oct 2021",
            [
                new("In the last 3 years, have you dived deeper than 40 m, or done technical, cave or wreck-penetration diving?", "No"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Since your policy started, have you had any condition you haven't told us about?", "No"),
            ]),
            NoteTo = new LinkTarget("CON-77120", "Data-quality note", "the customer master team"),
            LinkScript = "Share",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var match = sc.PossibleMatches[0];
                var screened = s.Redactions().Count > 0;
                return new LinkPayload(
                [
                    new($"**One linked record**: her {sc.GroupCovers[0].Fund} group cover through {sc.Employer!.Name}.", sc.GroupCovers[0].Id),
                    new($"**A possible match isn't her**: {match.Name}, born {match.Born}, {match.Place} — a different person, not linked.", match.Id),
                    new($"Total life cover would be **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                    new(screened ? "**One passage withheld** from the pursuits questionnaire before review." : "One document **must be screened** before review.", "pursuits questionnaire"),
                ],
                $"The only linked record is her {sc.GroupCovers[0].Fund} group cover; a same-name Caldova Life record belongs to someone else (born {match.Born}, {match.Place}).",
                "decide this case on its own rules — the treaty limit, not exposure, needs attention on item 1 — and tell the customer master team the two records aren't the same person.",
                [
                    "Group cover counts towards total life cover across both books.",
                    "Merging the same-name record would mix two people's records.",
                ],
                [
                    "Total cover is within the financial guideline: no exposure issue.",
                    $"The other {match.Name} has a different date of birth and address.",
                    "Nothing in either book suggests a claim or another application.",
                ],
                $"Data-quality note for the customer master: {match.Id} ({match.Name}) is a different person from Dr Ella Brooks on {sc.CaseNumber} — the date of birth and address don't match. " +
                $"Please mark the pair as not a match so the records aren't merged. — {People.Sophie.Name}, {People.Sophie.Role}");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Increase life cover +$500,000", Kind = ItemKind.Contractual, Basis = "Guaranteed insurability option · contractual right",
                    RuleSet = DeskRules.GioSet, Short = "Increase life cover +$500,000 (marriage)",
                    Options =
                    [
                        new("Approve the increase",
                            "**1. Life cover increase — approved.** Ella's marriage on Sat 17 Oct 2026 is a qualifying event under the guaranteed insurability option, and the request came within 90 days, so we've increased her life cover by $500,000 without new medical evidence, on the same terms as her existing cover. Part of her cover is now above our reinsurer's automatic limit, so we've referred that part to the reinsurer; this doesn't change her cover.",
                            ["Life cover $2,200,000 → $2,700,000 under the guaranteed insurability option (marriage)", "Facultative referral to Reinsurer A: $200,000 above the automatic limit (TRT-NV-2012)"],
                            IncreaseLife(500_000m), "Chief Underwriter", "Northvale cover would be above Reinsurer A's automatic limit: the Chief Underwriter co-signs every facultative case.",
                            [GioCall, "dataverse.create(facultative referral → Reinsurer A)", "dataverse.update(UW item 1 → approved)"], Available: GioEligible),
                        new("Underwrite the increase in full",
                            "**1. Life cover increase — full underwriting needed.** The option's conditions aren't all met, so we can consider the increase with full underwriting instead.",
                            ["Life cover increase not applied: offered with full underwriting"], null, "Senior Underwriter", null,
                            [GioCall, "dataverse.update(UW item 1 → full underwriting offered)"], Available: s => !GioEligible(s)),
                    ],
                    Script = new ScriptedReview("Approve the increase", CoSign: true),
                    OfflineAction = s =>
                    {
                        var sc = s.Sc;
                        var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                        var reasons = new List<CitedLine> { new("It's a contractual right and all five conditions pass.", ["GIO-01–05"]) };
                        if (!g.TreatyInside)
                            reasons.Add(new($"Northvale cover would be {C(g.Exposure.NorthvaleTotal)}, {C(g.AboveTreaty)} above Reinsurer A's automatic limit, so that part needs facultative reinsurance and the Chief Underwriter's co-signature.", ["TRT-NV-2012"]));
                        return new ActionPayload("Approve the increase, and refer the cover above the automatic limit to Reinsurer A.", reasons,
                            [GioCall, "dataverse.create(facultative referral → Reinsurer A)", "dataverse.update(UW item 1 → approved)"], "high");
                    },
                },
                new ScenarioItem
                {
                    N = 2, Title = "Remove the scuba diving exclusion", Kind = ItemKind.Judgement, Basis = "Pursuits review · questionnaire and dive log",
                    RuleSet = "PUR", Short = "Remove the scuba diving exclusion", Topic = "diving",
                    Documents = ["DOC-PURS", "DOC-DIVE", "DOC-ALT"], Rules = ["NV-2012 · PUR-04", "CL-2023 · PUR-02"],
                    Options =
                    [
                        new("Remove exclusion",
                            "**2. Scuba diving exclusion — removed.** Ella's pursuits questionnaire and her dive club's log show recreational dives only since 2022, no deeper than 24 m, with no incidents. Under our manual recreational diving to 40 m is standard, so we've removed the exclusion from her TPD cover.",
                            ["TPD: scuba diving exclusion removed"], RemoveTerm("Exclusion · scuba diving")),
                        new("Narrow exclusion",
                            "**2. Scuba diving exclusion — narrowed.** We've narrowed the exclusion to technical, cave and wreck-penetration diving, so her recreational diving is covered.",
                            ["TPD: exclusion narrowed to technical, cave and wreck-penetration diving"],
                            ReplaceTerm("Exclusion · scuba diving", t => t with { Text = "Exclusion · technical, cave and wreck diving" })),
                        new("Keep exclusion",
                            "**2. Scuba diving exclusion — unchanged for now.** We can review it again with an updated dive log.",
                            ["TPD: scuba diving exclusion unchanged"]),
                    ],
                    Script = new ScriptedReview("Remove exclusion"),
                    Facts =
                    [
                        new("Deepest dive", "55 m (2017)", "24 m (2025)"),
                        new("Diving", "Technical", "Recreational only"),
                        new("Dives a year", "—", "About 15"),
                    ],
                    FactsNote = "61 logged dives since 2022, no incidents.",
                    FactsCite = "dive log p.1",
                    Timeline =
                    [
                        new("2016–2017 · technical diving to 55 m", "Pursuits questionnaire p.1"),
                        new("2018 · exclusion applied at issue", "Policy schedule"),
                        new("Since 2022 · recreational only, deepest 24 m", "Dive log p.1", "green"),
                        new("No incidents or decompression illness", "Dive log p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "PUR")!;
                        var withheld = s.Redactions().Any(r => r.DocumentId == "DOC-PURS");
                        return new ChainPayload(
                        [
                            new("DOC-PURS", "Pursuits questionnaire p.1", withheld ? "Diving history · p.2 withheld (genetic)" : "Diving history and current diving", false),
                            new("DOC-DIVE", "Dive log p.1", "61 dives since 2022, deepest 24 m", false),
                            new("DOC-ALT", "Alteration form p.2", "No diving below 40 m in 3 years", false),
                        ],
                        [
                            new("Technical diving to 55 m in 2016–2017 was the reason for the exclusion", ["pursuits questionnaire p.1"]),
                            new("Recreational dives only since 2022, deepest 24 m", ["pursuits questionnaire p.1", "dive log p.1"]),
                            new("No decompression dives, incidents or decompression illness", ["dive log p.1"]),
                            new("Declares no diving below 40 m in the last 3 years", ["alteration form p.2"]),
                        ],
                        new ChainRule("NV-2012 · PUR-04", DeskRules.Lookup("NV-2012 · PUR-04")!.Text),
                        new ChainRule("CL-2023 · PUR-02", "gives the same result"),
                        j.BookOutcome.StartsWith("Remove", StringComparison.Ordinal) ? "Remove exclusion" : "Keep exclusion", "high",
                        [
                            "Any dive deeper than 40 m in the last 3 years",
                            "Technical, cave or wreck-penetration diving",
                            "A diving incident or decompression illness",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most diving exclusion reviews removed the exclusion.",
                        "Divers who moved to recreational diving within 40 m, with a questionnaire and a dive log, both books, 2021–26.",
                        [
                            new("UW-2025-1830", "Still technical diving to 60 m, so the exclusion stayed."),
                            new("UW-2023-0952", "Occasional dives to 45 m: narrowed to dives below 40 m."),
                        ]),
                },
            ],
            Story = sc =>
            {
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc));
                return new Dictionary<string, (string, string)>
                {
                    ["arrive"] = ("Ella's customer 360 shows the request and a flag: a possible match was checked.",
                        $"The adviser portal lodges the alteration request; the workflow opens case {sc.CaseNumber}."),
                    ["screen"] = ("Banner: one passage withheld from the pursuits questionnaire — she volunteered a genetic test result.",
                        "The genetic screen agent removes it from the working copy before anyone reads the questionnaire."),
                    ["intake"] = ("Two decision items: the increase (contractual) and the diving exclusion (judgement).",
                        "Nadia's intake agent splits the request and creates the items. Nadia confirms them."),
                    ["link"] = ($"One linked record ({sc.GroupCovers[0].Fund}), and a same-name record that's a different person. Total cover {C(g.Exposure.Total)} is within the {C(g.Limit)} guideline.",
                        "The link-finding agent rules out the possible match and drafts a data-quality note for the customer master team; Sophie shares it."),
                    ["item1"] = ($"All five option conditions pass, but Northvale cover would be {C(g.Exposure.NorthvaleTotal)}, above Reinsurer A's {C(DeskSeed.TreatyNorthvale.AutoLimit)} automatic limit. Sophie approves; Helen Zhao co-signs the facultative referral.",
                        $"The authority check needs the Chief Underwriter for every facultative case. On approval the desk refers {C(g.AboveTreaty)} to Reinsurer A."),
                    ["similar2"] = ($"How {SimilarTotal("diving")} diving exclusion reviews went: {SimilarCount("diving", "Removed")} removed, {SimilarCount("diving", "Narrowed")} narrowed, {SimilarCount("diving", "Kept")} kept.",
                        "The similar decisions agent searches past decisions in both books and explains the outliers."),
                    ["item2"] = ("An evidence chain to NV-2012 · PUR-04: remove the exclusion. Sophie agrees.",
                        "The reasoning agent reads the screened questionnaire (one passage withheld) and the dive log, and checks Caldova Life's rule too."),
                    ["close"] = ("Variation: life cover $2.7m, the exclusion removed and the facultative referral recorded. The letter explains.",
                        "Isla's agent sends the variation through the admin system's MCP tool and drafts the letter; Isla approves it."),
                };
            },
        };
    }
}
