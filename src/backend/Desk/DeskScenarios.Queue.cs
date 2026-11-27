namespace CaldovaUnderwriting.App.Desk;

/// <summary>The rest of the queue: cases 5–10.</summary>
public static partial class DeskScenarios
{
    // ── 5. Mia Thompson: mental health exclusion review ─────────────────────

    private static DeskScenario Mia()
    {
        const string caseNo = "UW-2026-10329";
        const string policyNo = "NV-LT-2016-219874";
        const string ipNo = "CL-IP-2024-31207";
        var received = new DateOnly(2026, 11, 26);
        var person = new DeskPerson("mia-thompson", "Mia Thompson", "MT", new DateOnly(1992, 4, 18), "Ballarat", "VIC", "Primary school teacher",
            98_000m, 2016, 166, 61m, He: "she", His: "her");
        var cole = new DeskAdviser("ADV-NV-2290", "Harriet Cole", "Sturt Street Financial", "since 2016");
        var employer = new DeskEmployer("EMP-0912", "Lake Wendouree Primary School", 2015);
        const string genetic = "In our sessions she also talked about a predictive genetic test she had in 2015 and its result.";

        return new DeskScenario
        {
            Key = "mia-thompson",
            Title = "Mental health exclusion review",
            RequestType = "alteration request",
            LinkFlag = "Caldova Life decision · Mar 2024",
            IntakeNote = "One request, one decision: removing the exclusion is an underwriting judgement on the medical evidence.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 26, 16, 40, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7751",
            VariationId = "NV-VAR-2026-0428",
            RecBase = 59100,
            Person = person,
            Adviser = cole,
            Employer = employer,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2016)", "In force", new DateOnly(2016, 8, 22), cole.Id, person.Id,
            [
                new("Life", 650_000m, []),
                new("TPD (own occupation)", 650_000m, [new("Exclusion · mental health conditions", "exclusion")]),
                new("Trauma", 100_000m, []),
            ], "Up to $500,000 per event", "Life events · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []),
            OtherPolicies =
            [
                new(ipNo, Books.Caldova, "Income protection", "$5,700 a month · 60-day wait · to age 65", "In force", new DateOnly(2024, 3, 18), "Standard terms",
                    "Accepted 18 Mar 2024 on standard terms after full underwriting, including her 2015 anxiety episode (no treatment since Feb 2016).", "UW-2024-0412"),
            ],
            MentalHealth = new MentalHealthFacts("Generalised anxiety", 1, 2015, new DateOnly(2016, 2, 12), TimeOffSince: false, Hospitalised: false, CurrentTreatment: false, FullDuties: true),
            ExtraAmounts = [5_700m],
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Harriet Cole", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2016-219874. Life insured and owner: Mia Thompson. Adviser: Harriet Cole, Sturt Street Financial (ADV-NV-2290). " +
                           "Request: remove the mental health exclusion on TPD — it was applied in 2016 for an episode of anxiety in 2015, treated with counselling and medication that finished in February 2016; nothing since (GP report and the psychologist's discharge letter attached). " +
                           "Declared annual income: $98,000 (primary school teacher, Lake Wendouree Primary School, full time). Signed Wed 25 Nov 2026; received Thu 26 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "In the last 5 years, have you had treatment, counselling or time off work for a mental health condition? No. " +
                           "Are you working full duties in your usual occupation? Yes. Since your policy started, have you had any condition you haven't told us about? No."),
                ], false, "The adviser's request, declared income and the disclosure answers", "alteration form"),
                new("DOC-GP", "gp-report.pdf", "GP report — Dr Nikhil Rao, Sturt Street Medical (19 Nov 2026)", "GP report", "Medical evidence", "Email capture (AI/OCR)", received,
                [
                    new(1, "Patient: Mia Thompson, a patient of this practice since 2013. In May 2015, after a family member's serious illness, she had an episode of generalised anxiety. She was treated with sertraline and saw a psychologist for 10 sessions; the medication was tapered and stopped in February 2016. " +
                           "There has been no recurrence: no mental health treatment, referral or time off work since, and no hospital admission at any time. She works full time as a teacher and takes no regular medication. Non-smoker. Height 166 cm, weight 61 kg (BMI 22.1)."),
                ], true, "The 2015 episode, its treatment and her health since", "GP"),
                new("DOC-PSY", "psychologist-discharge.pdf", "Psychologist's discharge letter — Ballarat Psychology Clinic (12 Feb 2016)", "Psychologist letter", "Medical evidence", "Adviser upload", received,
                [
                    new(1, "Ms Thompson attended 10 sessions of cognitive behavioural therapy between June 2015 and February 2016 for generalised anxiety, which began after a family member's serious illness. Her symptoms have resolved and she is discharged; no further treatment is planned. She took two weeks' leave in June 2015 and otherwise worked throughout."),
                    new(2, genetic + " Prognosis is good. No follow-up is planned."),
                ], true, "Therapy, discharge and prognosis", "psychologist letter"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2016, 8, 22), "Duty of disclosure", 39, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 3, "variation after Oct 2021",
            [
                new("In the last 5 years, have you had treatment, counselling or time off work for a mental health condition?", "No"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Since your policy started, have you had any condition you haven't told us about?", "No"),
            ]),
            LinkScript = "Confirm",
            StartsAt = "link",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var ip = sc.OtherPolicies[0];
                var withheld = s.Redactions().Count > 0;
                return new LinkPayload(
                [
                    new($"**Caldova Life underwrote the same history in {DeskFmt.Month(ip.Issued)}**: her income protection was accepted on standard terms.", ip.Number),
                    new("Her request and her GP describe **one episode, in 2015**, with treatment finished in Feb 2016.", "GP"),
                    new(withheld ? "**One passage was withheld** from the psychologist's letter before review." : "One document **must be screened** before review.", "psychologist letter"),
                    new($"Total life cover is **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                ],
                $"Caldova Life accepted her income protection policy on {DeskFmt.Date(ip.Issued)} on standard terms, after underwriting the same 2015 anxiety episode.",
                "review the exclusion on Northvale's manual, and check the result is consistent with the Caldova Life decision.",
                [
                    "The other book has already assessed the same history, recently and in full.",
                    "Consistent terms across the group are fairer to her and easier to explain.",
                    "Mental health terms must rest on the evidence and the manual, not on the diagnosis alone.",
                ],
                [
                    "The income protection policy isn't life cover, so it doesn't add to total life cover.",
                    "No claim in either book.",
                    "No sign of a disclosure issue: her answers match her GP's report.",
                ],
                "");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Remove the mental health exclusion", Kind = ItemKind.Judgement, Basis = "Medical underwriting · GP report and the psychologist's discharge letter",
                    RuleSet = "MH", Short = "Remove the mental health exclusion (TPD)", Topic = "mental-health",
                    Documents = ["DOC-ALT", "DOC-GP", "DOC-PSY"], Rules = ["NV-2012 · MH-04", "CL-2023 · MH-02"],
                    Options =
                    [
                        new("Remove exclusion",
                            "**1. Mental health exclusion — removed.** Mia had one episode of anxiety in 2015, treated with counselling and medication that finished in February 2016. Her GP confirms there's been no treatment or time off work for it since, and she works full time. Under our manual that means standard terms, so we've removed the exclusion from her TPD cover — consistent with how Caldova Life assessed the same history in 2024.",
                            ["TPD: mental health exclusion removed"], RemoveTerm("Exclusion · mental health")),
                        new("Narrow exclusion",
                            "**1. Mental health exclusion — narrowed.** We've narrowed the exclusion to generalised anxiety, so other conditions are covered.",
                            ["TPD: exclusion narrowed to generalised anxiety"],
                            ReplaceTerm("Exclusion · mental health", t => t with { Text = "Exclusion · generalised anxiety" })),
                        new("Keep exclusion",
                            "**1. Mental health exclusion — unchanged for now.** We can review it again with an updated report from her GP.",
                            ["TPD: mental health exclusion unchanged"]),
                    ],
                    Script = new ScriptedReview("Remove exclusion"),
                    Facts =
                    [
                        new("Last treatment", "Feb 2016 (6 months before issue)", "None for 10 years"),
                        new("Episodes", "One (2015)", "None since"),
                        new("Work", "Two weeks' leave (2015)", "Full time, full duties"),
                    ],
                    FactsNote = "No hospital admission at any time.",
                    FactsCite = "GP p.1",
                    Timeline =
                    [
                        new("May 2015 · anxiety after a family member's serious illness", "GP report p.1"),
                        new("Jun 2015 – Feb 2016 · therapy and medication", "Psychologist letter p.1"),
                        new("Aug 2016 · exclusion applied at issue, 6 months after treatment ended", "Policy schedule"),
                        new("Mar 2024 · Caldova Life income protection on standard terms", ipNo),
                        new("Since Feb 2016 · no treatment, no time off work", "GP report p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "MH")!;
                        var withheld = s.Redactions().Any(r => r.DocumentId == "DOC-PSY");
                        return new ChainPayload(
                        [
                            new("DOC-GP", "GP report p.1", "The episode, its treatment and her health since", false),
                            new("DOC-PSY", "Psychologist letter p.1", withheld ? "Therapy and discharge · p.2 withheld (genetic)" : "Therapy and discharge", false),
                            new("DOC-ALT", "Alteration form p.2", "No treatment or time off in 5 years", false),
                            new(ipNo, "Caldova Life income protection · decision", "Standard terms in Mar 2024 · summary only", true),
                        ],
                        [
                            new("One episode of generalised anxiety, in 2015", ["GP p.1", "psychologist letter p.1"]),
                            new("Treatment finished in Feb 2016: no medication or therapy since", ["GP p.1"]),
                            new("No hospital admission, and no time off work for it since 2015", ["GP p.1", "alteration form p.2"]),
                            new("Works full time, full duties, as a teacher", ["GP p.1"]),
                            new("Caldova Life accepted income protection on standard terms in Mar 2024", [ipNo]),
                        ],
                        new ChainRule("NV-2012 · MH-04", DeskRules.Lookup("NV-2012 · MH-04")!.Text),
                        new ChainRule("CL-2023 · MH-02", "gives the same result"),
                        j.BookOutcome.StartsWith("Remove", StringComparison.Ordinal) ? "Remove exclusion" : "Keep exclusion", "high",
                        [
                            "Treatment or time off work for a mental health condition in the last 3 years",
                            "A second episode, or a hospital admission",
                            "Current treatment, including medication",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most mental health exclusion reviews after 3 or more treatment-free years removed the exclusion.",
                        "Mild to moderate anxiety or depression, one episode, treatment finished 3 or more years before, both books, 2021–26.",
                        [
                            new("UW-2025-1144", "Medication stopped 14 months before, so the exclusion stayed for now."),
                            new("UW-2023-0718", "Two episodes in 5 years: narrowed to depression."),
                        ]),
                },
            ],
        };
    }

    // ── 6. Arjun Pillai: the option's window missed, and an occupation change ─

    private static DeskScenario Arjun()
    {
        const string caseNo = "UW-2026-10334";
        const string policyNo = "NV-LT-2013-152290";
        const string groupNo = "GRP-NT-71402";
        const string claimNo = "SC-2021-00744";
        var received = new DateOnly(2026, 11, 27);
        var person = new DeskPerson("arjun-pillai", "Arjun Pillai", "AP", new DateOnly(1982, 6, 3), "Penrith", "NSW", "Electrical estimator",
            132_000m, 2013, 178, 84m, He: "he", His: "his");
        var lentini = new DeskAdviser("ADV-NV-3355", "Marco Lentini", "Nepean Advice Partners", "since 2013");
        var employer = new DeskEmployer("EMP-0958", "Blue Mountains Electrical Services", 2010);
        var anniversary = new DateOnly(2027, 1, 18);
        const string fullUw = "dataverse.create(task → full underwriting requirements to the adviser)";

        return new DeskScenario
        {
            Key = "arjun-pillai",
            Title = "Home purchase increase after the option's window, and an occupation change",
            RequestType = "alteration request",
            LinkFlag = "Group record · occupation updated",
            IntakeNote = "One request, two decisions with different rules: the increase is a contractual right under the insurability option, decided by its conditions; the occupation change is an underwriting judgement on his duties.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 27, 9, 5, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7754",
            VariationId = "NV-VAR-2026-0431",
            RecBase = 60100,
            Person = person,
            Adviser = lentini,
            Employer = employer,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2013)", "In force", new DateOnly(2013, 1, 18), lentini.Id, person.Id,
            [
                new("Life", 800_000m, []),
                new("TPD (own occupation)", 800_000m, [new("Class C rates · site electrician", "rates")]),
                new("Trauma", 150_000m, []),
            ], "Up to $500,000 per event", "Life events incl. a home purchase · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []),
            GroupCovers = [new(groupNo, Books.Caldova, "Nepean Trades Super", person.Id, 280_000m, "salary continuance · occupation on file: electrical estimator (updated Mar 2025)", 2010, employer.Id)],
            Claims = [new(claimNo, Books.Caldova, "Salary continuance claim", 2021, "Closed", "10 weeks", "shoulder surgery", "summary only",
                "Salary continuance through Nepean Trades Super (Caldova Life group policy): 10 weeks off work in 2021 after shoulder surgery; back to full duties. Closed Aug 2021. The medical file is restricted to the claims team.")],
            Gio = new GioFacts("Home purchase", "settled", new DateOnly(2026, 7, 14), "Contract of sale and loan approval · adviser upload", 400_000m),
            Occupation = new OccupationFacts("Site electrician", "C", "Electrical estimator (office-based)", new DateOnly(2025, 2, 3), 85, ManualWork: false, EmployerConfirms: true),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Marco Lentini", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2013-152290. Life insured and owner: Arjun Pillai. Adviser: Marco Lentini, Nepean Advice Partners (ADV-NV-3355). " +
                           "Requests: (1) increase life cover by $400,000 under the guaranteed insurability option — qualifying event: home purchase with a new mortgage, settled Tue 14 Jul 2026 (contract of sale and loan approval attached); " +
                           "(2) update my occupation on TPD — I've worked as an electrical estimator since February 2025 (employer letter attached). " +
                           "Declared annual income: $132,000 (Blue Mountains Electrical Services, full time). Signed Thu 26 Nov 2026; received Fri 27 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "Describe your current duties: estimating and quoting from plans at a desk, about 85% of my time; site inspections about one day a fortnight; no tools or manual work. " +
                           "Are you working full duties in your usual occupation? Yes. Since your policy started, have you had any condition you haven't told us about? Shoulder surgery in 2021 — fully recovered."),
                ], false, "The adviser's request: two changes, declared income and the disclosure answers", "alteration form"),
                new("DOC-SALE", "contract-of-sale.pdf", "Contract of sale and loan approval", "Contract of sale", "Request evidence", "Adviser upload", received,
                    [new(1, "Contract of sale for a house in Glenmore Park NSW, buyer Arjun Pillai; settlement Tue 14 Jul 2026. Loan approval for a new home loan secured over the property. Uploaded by the adviser on Fri 27 Nov 2026.")],
                    false, "Home purchase settled Tue 14 Jul 2026", "contract of sale"),
                new("DOC-EMP", "employer-letter.pdf", "Employer letter — Blue Mountains Electrical Services (18 Nov 2026)", "Employer letter", "Occupation evidence", "Adviser upload", received,
                    [new(1, "Arjun Pillai has worked for us since 2010: as a site electrician until January 2025, and as an electrical estimator since Mon 3 Feb 2025. He prepares estimates and quotes from plans and specifications in our Penrith office, about 85% of his time; he inspects sites about one day a fortnight and doesn't do electrical or other manual work. Full time, 38 hours a week.")],
                    false, "Role, start date and duties", "employer letter"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2013, 1, 18), "Duty of disclosure", 37, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 3, "variation after Oct 2021",
            [
                new("Describe your current duties", "Estimating at a desk about 85% of the time; site inspections about one day a fortnight; no manual work"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Since your policy started, have you had any condition you haven't told us about?", "Shoulder surgery in 2021 — fully recovered"),
            ]),
            LinkScript = "Confirm",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var group = sc.GroupCovers[0];
                var claim = sc.Claims[0];
                return new LinkPayload(
                [
                    new($"**His {group.Fund} group record already lists him as an electrical estimator**, updated in Mar 2025.", group.Id),
                    new("A **salary continuance claim closed in 2021** (shoulder surgery, 10 weeks): a closed claim doesn't stop the option.", claim.Id),
                    new($"Total life cover would be **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                    new("Every document was screened: **nothing withheld**.", null),
                ],
                $"His {group.Fund} group cover (Caldova Life) has recorded his occupation as electrical estimator since Mar 2025 — the same change he's asking Northvale to make.",
                "assess the occupation change on Northvale's rules, and decide the increase on the option's own conditions: the 2021 claim is closed.",
                [
                    "The group record supports the occupation change independently of the request.",
                    "Group cover counts towards total life cover across both books.",
                ],
                [
                    "The 2021 claim is closed: the option only looks at claims in progress (GIO-05).",
                    "Total cover is within the financial guideline: no exposure issue.",
                    "No sign of a disclosure issue: he told us about the shoulder surgery.",
                ],
                "");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Increase life cover +$400,000", Kind = ItemKind.Contractual, Basis = "Guaranteed insurability option · contractual right",
                    RuleSet = DeskRules.GioSet, Short = "Increase life cover +$400,000 (home purchase)",
                    Options =
                    [
                        new("Approve the increase",
                            "**1. Life cover increase — approved.** Arjun's home purchase is a qualifying event under the guaranteed insurability option, so we've increased his life cover by $400,000 without new medical evidence.",
                            ["Life cover $800,000 → $1,200,000 under the guaranteed insurability option (home purchase)"], IncreaseLife(400_000m),
                            Calls: [GioCall, "dataverse.update(UW item 1 → approved)"], Available: GioEligible),
                        new("Offer full underwriting",
                            "**1. Life cover increase — full underwriting needed.** Arjun's home purchase settled on Tue 14 Jul 2026. The guaranteed insurability option needs the request within 90 days of the event, and that window ended on Sun 11 Oct 2026, so we can't apply the increase under the option. We can still consider the $400,000 increase with full underwriting: we've sent you the requirements — a personal statement and any evidence it calls for.",
                            ["Life cover increase not applied under the option (the 90-day window ended 11 Oct 2026): full underwriting requirements sent to the adviser"],
                            Calls: [GioCall, fullUw, "dataverse.update(UW item 1 → full underwriting offered)"],
                            FollowUp: "Send Marco Lentini the full underwriting requirements for the $400,000 increase", Available: s => !GioEligible(s)),
                    ],
                    Script = new ScriptedReview("Offer full underwriting"),
                    OfflineAction = s =>
                    {
                        var sc = s.Sc;
                        var gio = DeskRules.EvaluateGio(sc, sc.Gio!.Requested);
                        var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                        if (gio.Eligible)
                            return new ActionPayload("Approve the increase.", [new("It's a contractual right and all five conditions pass.", ["GIO-01–05"])],
                                [GioCall, "dataverse.update(UW item 1 → approved)"], "high");
                        var days = gio.Checks.First(c => c.Id == "GIO-02").Detail;
                        return new ActionPayload("Offer full underwriting: the option's 90-day window has ended.",
                        [
                            new($"The home purchase settled on {DeskFmt.Short(sc.Gio.EventDate)} and the request came {days} later; the 90-day window ended on {DeskFmt.Short(gio.WindowEnds!.Value)} (GIO-02).", ["GIO-02"]),
                            new("The other conditions pass — a qualifying event, within the cap, under 55, and no claim in progress (the 2021 claim is closed).", ["GIO-01", "GIO-03", "GIO-04", "GIO-05", claimNo]),
                            new($"With full underwriting, total cover of {C(g.Exposure.Total)} would be within the {C(g.Limit)} guideline.", ["EXP-01", "FIN-NV-03"]),
                        ],
                        [GioCall, fullUw, "dataverse.update(UW item 1 → full underwriting offered)"], "high", "Offer full underwriting");
                    },
                },
                new ScenarioItem
                {
                    N = 2, Title = "Change the occupation class on TPD", Kind = ItemKind.Judgement, Basis = "Occupation review · employer letter and duties declaration",
                    RuleSet = "OCC", Short = "Change the occupation class on TPD (now an estimator)", Topic = "occupation",
                    Documents = ["DOC-EMP", "DOC-ALT"], Rules = ["NV-2012 · OCC-03", "CL-2023 · OCC-01"],
                    Options =
                    [
                        new("Reclassify to class A",
                            $"**2. Occupation — reclassified.** Arjun has worked as an electrical estimator, mostly at a desk, since February 2025, and his employer confirms the duties. From the next policy anniversary, {DeskFmt.Date(anniversary)}, his TPD cover moves to class A (office) rates — and from then, TPD own occupation is assessed on his work as an estimator.",
                            [$"TPD: occupation class C → A (electrical estimator, office-based) from the next anniversary, {DeskFmt.ShortYear(anniversary)}"],
                            ReplaceTerm("Class C rates", _ => new TermTag($"Class A rates from {DeskFmt.ShortYear(anniversary)} · estimator", "rates"))),
                        new("Reclassify to class B",
                            $"**2. Occupation — reclassified to class B.** From the next policy anniversary, {DeskFmt.Date(anniversary)}, his TPD cover moves to class B rates, assessed on his work as an estimator.",
                            [$"TPD: occupation class C → B from the next anniversary, {DeskFmt.ShortYear(anniversary)}"],
                            ReplaceTerm("Class C rates", _ => new TermTag($"Class B rates from {DeskFmt.ShortYear(anniversary)} · estimator", "rates"))),
                        new("Keep class C",
                            "**2. Occupation — unchanged for now.** We can review the class again with a letter from his employer confirming his duties.",
                            ["TPD: occupation class unchanged"]),
                    ],
                    Script = new ScriptedReview("Reclassify to class A"),
                    Facts =
                    [
                        new("Occupation", "Site electrician (2013)", "Electrical estimator"),
                        new("At a desk", "—", "About 85%"),
                        new("In the new role", "—", "21 months"),
                    ],
                    FactsNote = "Site inspections only — no manual work.",
                    FactsCite = "employer letter p.1",
                    Timeline =
                    [
                        new("2013 · issued as a site electrician (class C)", "Policy schedule"),
                        new("2021 · shoulder surgery, back to full duties", claimNo),
                        new("Feb 2025 · became an electrical estimator", "Employer letter p.1", "green"),
                        new("Mar 2025 · group record updated to estimator", groupNo, "green"),
                        new("Nov 2026 · employer confirms 85% at a desk", "Employer letter p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "OCC")!;
                        var months = DeskRules.MonthsBetween(s.Sc.Occupation!.StartedNewRole, s.Sc.Received);
                        return new ChainPayload(
                        [
                            new("DOC-EMP", "Employer letter p.1", "Role, start date and duties", false),
                            new("DOC-ALT", "Alteration form p.2", "His description of his duties", false),
                            new(groupNo, "Nepean Trades Super · group record", "Occupation on file: estimator since Mar 2025", true),
                        ],
                        [
                            new($"Electrical estimator since Feb 2025: {months} months in the role", ["employer letter p.1"]),
                            new("About 85% of his time at a desk; site inspections only, no manual work", ["employer letter p.1", "alteration form p.2"]),
                            new("His employer confirms the duties", ["employer letter p.1"]),
                            new("His group record has listed him as an estimator since Mar 2025", [groupNo]),
                        ],
                        new ChainRule("NV-2012 · OCC-03", DeskRules.Lookup("NV-2012 · OCC-03")!.Text),
                        new ChainRule("CL-2023 · OCC-01", "gives the same result"),
                        j.BookOutcome.Contains("class A", StringComparison.Ordinal) ? "Reclassify to class A"
                            : j.BookOutcome.Contains("class B", StringComparison.Ordinal) ? "Reclassify to class B" : "Keep class C", "high",
                        [
                            "Manual work, or regular site work beyond inspections",
                            "Less than 80% of his time at a desk",
                            "A return to work as a site electrician",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most occupation reviews with office duties confirmed by the employer moved to class A.",
                        "Trades moving to estimating, design or inspection roles held for 6 months or more, both books, 2022–26.",
                        [
                            new("UW-2025-0911", "Still on site 40% of the time: class B."),
                            new("UW-2024-1630", "3 months in the new role: reviewed again at 6 months."),
                        ]),
                },
            ],
        };
    }

    // ── 7. Lucy Henderson: reinstatement after 12 months, by exception ─────

    private static DeskScenario Lucy()
    {
        const string caseNo = "UW-2026-10338";
        const string policyNo = "NV-LT-2009-088415";
        const string groupNo = "GRP-HH-48210";
        var received = new DateOnly(2026, 11, 27);
        var person = new DeskPerson("lucy-henderson", "Lucy Henderson", "LH", new DateOnly(1974, 3, 9), "Sandy Bay", "TAS", "Nurse unit manager",
            128_000m, 2009, 168, 70m, He: "she", His: "her");
        var szabo = new DeskAdviser("ADV-NV-1874", "Peter Szabo", "Derwent Valley Planning", "since 2009");
        var employer = new DeskEmployer("EMP-0977", "Salamanca Health", 2011);
        const string rein = "rules.evaluate(NV-REIN, v2.0)";

        return new DeskScenario
        {
            Key = "lucy-henderson",
            Title = "Reinstatement after the 12-month window: lapse notices sent to an old address",
            RequestType = "reinstatement request",
            LinkFlag = "Current address held by Caldova Life",
            IntakeNote = "One request, one decision: reinstatement is a right under the policy terms (cl. 14), decided by its conditions. Her personal statement declares no new conditions, so there are no terms to underwrite.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 27, 10, 20, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7757",
            VariationId = "NV-VAR-2026-0434",
            RecBase = 61100,
            Person = person,
            Adviser = szabo,
            Employer = employer,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2009)", "Lapsed", new DateOnly(2009, 5, 27), szabo.Id, person.Id,
            [
                new("Life", 500_000m, []),
                new("TPD (any occupation)", 500_000m, []),
                new("Trauma", 150_000m, []),
            ], "Up to $500,000 per event", "Life events · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, [],
            StatusNote: "Lapsed 14 Oct 2025 · lapse notices returned undelivered"),
            GroupCovers = [new(groupNo, Books.Caldova, "Huon Health Super", person.Id, 240_000m, "salary continuance · contact details updated Mar 2025", 2011, employer.Id)],
            Reinstatement = new ReinstatementFacts(new DateOnly(2025, 10, 14), "unpaid premiums; lapse notices sent to a previous address", 7_017.60m, new DateOnly(2026, 11, 26), new DateOnly(2026, 11, 25), ClaimEventSinceLapse: false),
            ExtraAmounts = [7_017.60m, 412.80m],
            Documents =
            [
                new("DOC-REIN", "reinstatement-request.pdf", "Reinstatement request and personal statement", "Reinstatement request", "Request", "Adviser portal · Peter Szabo", received,
                [
                    new(1, "Reinstatement request for Northvale Protect policy NV-LT-2009-088415, which lapsed on Tue 14 Oct 2025 after unpaid premiums. Life insured and owner: Lucy Henderson. Adviser: Peter Szabo, Derwent Valley Planning (ADV-NV-1874). " +
                           "Lucy moved house in February 2025 and changed banks; the direct debit stopped, and Northvale's reminder letters and lapse notice went to her previous address in Lenah Valley and came back undelivered. She found out in November 2026 at her annual review. " +
                           "All premiums from July 2025 to November 2026 were paid on Thu 26 Nov 2026 (receipt attached). Declared annual income: $128,000 (nurse unit manager, Salamanca Health). Signed Wed 25 Nov 2026; received Fri 27 Nov 2026."),
                    new(2, "Personal statement — health since the lapse, answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "Since your policy lapsed, have you been diagnosed with, or treated for, any condition? No. Have you had any tests or investigations, or been referred to a specialist? Routine breast screening in March 2026 — clear. " +
                           "Are you working full duties in your usual occupation? Yes. Has anything happened since the lapse that could be a claim? No."),
                ], false, "The reinstatement request and the personal statement", "personal statement"),
                new("DOC-MAIL", "returned-mail-log.pdf", "Returned mail log — Northvale correspondence (2025)", "Returned mail log", "Correspondence", "Correspondence system", received,
                    [new(1, "Correspondence log for policy NV-LT-2009-088415: reminder letters dated Fri 15 Aug 2025 and Mon 15 Sep 2025, and the lapse notice dated Wed 15 Oct 2025, were sent to the address on file in Lenah Valley TAS. All three were returned to sender marked \"moved — not known at this address\". Northvale had no other address on file.")],
                    false, "Reminders and the lapse notice returned undelivered", "returned mail log"),
                new("DOC-PAY", "premium-receipt.pdf", "Premium receipt (26 Nov 2026)", "Premium receipt", "Request evidence", "Policy admin", received,
                    [new(1, "Northvale Life premium receipt: $7,017.60 received on Thu 26 Nov 2026 for policy NV-LT-2009-088415 — 17 monthly premiums of $412.80, July 2025 to November 2026.")],
                    false, "Premiums since July 2025 paid", "premium receipt"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2009, 5, 27), "Duty of disclosure", 36, "held as data", []),
            AlterationDisclosure = new("Reinstatement personal statement", received, "Reasonable care not to make a misrepresentation", 4, "reinstatement after Oct 2021",
            [
                new("Since your policy lapsed, have you been diagnosed with, or treated for, any condition?", "No"),
                new("Have you had any tests or investigations, or been referred to a specialist?", "Routine breast screening, Mar 2026 — clear"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Has anything happened since the lapse that could be a claim?", "No"),
            ]),
            NoteTo = new LinkTarget(groupNo, "Address update note", "the customer master team"),
            LinkScript = "Share",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var group = sc.GroupCovers[0];
                return new LinkPayload(
                [
                    new("**Northvale's reminders and lapse notice went to her previous address** and came back undelivered.", "returned mail log"),
                    new($"**Caldova Life has held her current address since Mar 2025**, on her {group.Fund} group record.", group.Id),
                    new($"The policy lapsed **more than 12 months ago**, on {DeskFmt.Short(sc.Reinstatement!.LapsedOn)}: the rules engine says REIN-01 isn't met.", "rules"),
                    new("Her personal statement declares **no new conditions** since the lapse.", "personal statement"),
                ],
                $"Her {group.Fund} group record (Caldova Life) has held her current Sandy Bay address since Mar 2025; Northvale still had the old one when it sent the lapse notices.",
                "consider reinstating by exception — the Chief Underwriter decides — and ask the customer master team to update Northvale's address from the Caldova Life record.",
                [
                    "The lapse followed notices she never received, not a choice to cancel.",
                    "The group already held her current address.",
                    $"Northvale is closed to new business: without reinstatement she'd need new cover from Caldova Life, at {sc.Age}, on today's health.",
                ],
                [
                    "Her group cover is separate and isn't affected.",
                    "No claim in either book.",
                    "No sign of a disclosure issue: her statement is consistent with the records.",
                ],
                $"Address update note for the customer master team. Lucy Henderson's Northvale Life policy {policyNo} still has her previous Lenah Valley address; her Caldova Life {group.Fund} record ({group.Id}) has held her current Sandy Bay address since Mar 2025. " +
                $"Northvale's reminders and lapse notice in 2025 were returned undelivered. Please update Northvale's contact details from the Caldova Life record. — {People.Sophie.Name}, {People.Sophie.Role}");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Reinstate the lapsed policy", Kind = ItemKind.Contractual, Basis = "Reinstatement · policy terms cl. 14",
                    RuleSet = DeskRules.ReinSet, Short = "Reinstate the policy (lapsed 14 Oct 2025)",
                    Options =
                    [
                        new("Reinstate the policy",
                            "**1. Reinstatement — approved.** Lucy has paid the premiums since the lapse and completed a personal statement, so we've reinstated the policy on its original terms.",
                            ["Policy reinstated on its original terms"],
                            p => p with { Status = "In force", StatusNote = "Reinstated 27 Nov 2026" },
                            Calls: [rein, "dataverse.update(UW item 1 → approved)"], Available: ReinEligible),
                        new("Reinstate by exception",
                            "**1. Reinstatement — approved by exception.** The policy lapsed on Tue 14 Oct 2025, more than 12 months ago, so it can't be reinstated under the policy terms alone. But our reminders and lapse notice went to Lucy's previous address and came back undelivered, while the Caldova Group already held her current address. Our Chief Underwriter has approved reinstating the policy by exception, on its original terms, as if it hadn't lapsed: Lucy has paid every premium since July 2025, and her personal statement declares no new conditions and nothing that could be a claim. We've also asked for her address to be updated.",
                            ["Policy reinstated by exception on its original terms, as if it hadn't lapsed (lapsed 14 Oct 2025; premiums since Jul 2025 paid) — approved by the Chief Underwriter"],
                            p => p with { Status = "In force", StatusNote = "Reinstated by exception 27 Nov 2026" },
                            "Chief Underwriter", "Reinstating outside the policy's 12-month window is an exception to the contract: only the Chief Underwriter can approve it.",
                            [rein, "dataverse.update(UW item 1 → reinstated by exception)"]),
                        new("Not reinstated — new cover with Caldova Life",
                            "**1. Reinstatement — not possible under the policy terms.** The policy lapsed on Tue 14 Oct 2025, more than 12 months ago, so it can't be reinstated, and we'll refund the premiums paid. Northvale Life is closed to new business; Lucy can apply for new cover with Caldova Life.",
                            ["Reinstatement not possible: lapsed more than 12 months ago; premiums paid to be refunded"],
                            Calls: [rein, "dataverse.update(UW item 1 → not reinstated)"], Available: s => !ReinEligible(s)),
                    ],
                    Script = new ScriptedReview("Reinstate by exception",
                        Reason: "Northvale's reminders and lapse notice went to an address the group knew was out of date — Caldova Life had her current address from Mar 2025. She has paid every premium since the lapse and declares no new conditions, so reinstating is the fair outcome.",
                        CoSign: true),
                    OfflineAction = s =>
                    {
                        var sc = s.Sc;
                        var r = DeskRules.EvaluateReinstatement(sc);
                        if (r.Eligible)
                            return new ActionPayload("Reinstate the policy.", [new("REIN-01–04 pass.", ["REIN-01–04"])], [rein, "dataverse.update(UW item 1 → approved)"], "high");
                        var days = r.Checks.First(c => c.Id == "REIN-01").Detail;
                        return new ActionPayload("Don't reinstate under the policy terms: the 12-month window has passed. Reinstating anyway would be an exception, which only the Chief Underwriter can approve.",
                        [
                            new($"The policy lapsed {days} ago, outside the 12-month window, which ended on {DeskFmt.Short(r.WindowEnds!.Value)} (REIN-01).", ["REIN-01"]),
                            new("Every other condition is met: the premiums since the lapse are paid, and the personal statement is signed and declares no new conditions or claim event.", ["REIN-02", "REIN-03", "REIN-04", "personal statement p.2"]),
                            new("The reminders and lapse notice were returned undelivered, and Caldova Life has held her current address since Mar 2025 — relevant if an exception is considered.", ["returned mail log p.1", groupNo]),
                        ],
                        [rein, "dataverse.update(UW item 1 → not reinstated)"], "medium", "Not reinstated — new cover with Caldova Life");
                    },
                },
            ],
        };
    }

    // ── 8. Tomás Alvarez: twins above the option's cap, and a flying exclusion ─

    private static DeskScenario Tomas()
    {
        const string caseNo = "UW-2026-10341";
        const string policyNo = "NV-LT-2017-268035";
        const string groupNo = "GRP-NB-80544";
        var received = new DateOnly(2026, 11, 27);
        var person = new DeskPerson("tomas-alvarez", "Tomás Alvarez", "TA", new DateOnly(1988, 9, 12), "Townsville", "QLD", "Mining engineer",
            185_000m, 2017, 181, 82m, He: "he", His: "his");
        var larkin = new DeskAdviser("ADV-NV-4870", "Simone Larkin", "Strand Financial Services", "since 2017");
        var employer = new DeskEmployer("EMP-1021", "Coral Basin Resources", 2014);
        const string capCall = "dataverse.update(UW item 1 → approved up to the cap)";

        return new DeskScenario
        {
            Key = "tomas-alvarez",
            Title = "Twins: an increase above the option's cap, and a private flying exclusion",
            RequestType = "alteration request",
            LinkFlag = "Group cover · Northern Basin Super",
            IntakeNote = "One request, two decisions with different rules: the increase is a contractual right under the insurability option, up to its $500,000 cap; the flying exclusion review is an underwriting judgement on evidence.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 27, 11, 15, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7760",
            VariationId = "NV-VAR-2026-0437",
            RecBase = 62100,
            Person = person,
            Adviser = larkin,
            Employer = employer,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2017)", "In force", new DateOnly(2017, 3, 30), larkin.Id, person.Id,
            [
                new("Life", 1_500_000m, [new("Exclusion · private flying", "exclusion")]),
                new("TPD (own occupation)", 1_000_000m, [new("Exclusion · private flying", "exclusion")]),
                new("Trauma", 200_000m, []),
            ], "Up to $500,000 per event", "Life events incl. the birth of a child · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []),
            GroupCovers = [new(groupNo, Books.Caldova, "Northern Basin Super", person.Id, 300_000m, "salary continuance", 2014, employer.Id)],
            Gio = new GioFacts("Birth of a child (twins)", "born", new DateOnly(2026, 10, 6), "Birth certificate extracts · adviser upload", 750_000m),
            Aviation = new AviationFacts("Private pilot licence", new DateOnly(2016, 9, 1), 70, 410, Aerobatics: false, Incidents: false),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Simone Larkin", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2017-268035. Life insured and owner: Tomás Alvarez. Adviser: Simone Larkin, Strand Financial Services (ADV-NV-4870). " +
                           "Requests: (1) increase life cover by $750,000 under the guaranteed insurability option — qualifying event: the birth of twins, Lucía and Mateo, on Tue 6 Oct 2026 (birth certificate extracts attached); " +
                           "(2) remove the private flying exclusion on life and TPD — I now have 410 hours as pilot in command (aviation questionnaire and logbook summary attached). " +
                           "Declared annual income: $185,000 (mining engineer, Coral Basin Resources, full time). Signed Thu 26 Nov 2026; received Fri 27 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "In the last 3 years, have you flown aerobatics, in air displays or races, or in experimental or amateur-built aircraft? No. " +
                           "Are you working full duties in your usual occupation? Yes. Since your policy started, have you had any condition you haven't told us about? No."),
                ], false, "The adviser's request: two changes, declared income and the disclosure answers", "alteration form"),
                new("DOC-BIRTH", "birth-certificates.pdf", "Birth certificate extracts (twins)", "Birth certificates", "Request evidence", "Adviser upload", received,
                    [new(1, "Birth certificate extracts, Queensland. Lucía Alvarez and Mateo Alvarez, born Tue 6 Oct 2026 in Townsville. Parents include Tomás Alvarez. Uploaded by the adviser on Fri 27 Nov 2026.")],
                    false, "Birth of twins, Tue 6 Oct 2026", "birth certificates"),
                new("DOC-AVQ", "aviation-questionnaire.pdf", "Aviation questionnaire (23 Nov 2026)", "Aviation questionnaire", "Pursuits evidence", "Adviser upload", received,
                    [new(1, "Aviation questionnaire. Licence: private pilot licence, issued September 2016; 70 hours when the policy was issued in 2017 (the reason for the exclusion). Now 410 hours as pilot in command, about 40 hours a year, private flights only in a certified four-seat single-engine aircraft, by day under visual flight rules. No aerobatic, display, racing or experimental flying, and no commercial flying. No accidents or incidents.")],
                    false, "Licence, hours and the flying he does", "aviation questionnaire"),
                new("DOC-LOG", "pilot-logbook-summary.pdf", "Pilot logbook summary — certified by his aero club (20 Nov 2026)", "Pilot logbook", "Pursuits evidence", "Adviser upload", received,
                    [new(1, "Logbook summary for Tomás Alvarez, certified by his aero club's chief flying instructor: 410.2 hours as pilot in command since September 2016; 38.5 hours in the last 12 months; flight review current (passed June 2026). No accidents or incidents recorded.")],
                    false, "410 hours as pilot in command, flight review current", "logbook"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2017, 3, 30), "Duty of disclosure", 40, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 3, "variation after Oct 2021",
            [
                new("In the last 3 years, have you flown aerobatics, in air displays or races, or in experimental or amateur-built aircraft?", "No"),
                new("Are you working full duties in your usual occupation?", "Yes"),
                new("Since your policy started, have you had any condition you haven't told us about?", "No"),
            ]),
            LinkScript = "Confirm",
            StartsAt = "link",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var group = sc.GroupCovers[0];
                return new LinkPayload(
                [
                    new($"**One linked record**: his {group.Fund} group cover through {sc.Employer!.Name}.", group.Id),
                    new($"Total life cover would be **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                    new($"Northvale cover would be **{C(g.Exposure.NorthvaleTotal)}**, inside Reinsurer A's {C(DeskSeed.TreatyNorthvale.AutoLimit)} automatic limit.", "rules"),
                    new("Every document was screened: **nothing withheld**.", null),
                ],
                $"The only linked record is his {group.Fund} group cover (Caldova Life): default death and TPD {M(group.DeathTpd)}.",
                "decide the increase on the option's rules — up to the $500,000 cap under the option, the rest with full underwriting — and review the flying exclusion on the logbook.",
                [
                    "Group cover counts towards total life cover across both books.",
                ],
                [
                    "Total cover is within the financial guideline, even with the full $750,000.",
                    "Northvale cover stays inside the treaty's automatic limit: no facultative referral.",
                    "No claim or other application in either book.",
                ],
                "");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Increase life cover +$750,000", Kind = ItemKind.Contractual, Basis = "Guaranteed insurability option · contractual right, up to the per-event cap",
                    RuleSet = DeskRules.GioSet, Short = "Increase life cover +$750,000 (birth of twins)",
                    Options =
                    [
                        new("Approve $500,000 under the option; underwrite the rest",
                            "**1. Life cover increase — $500,000 approved now; $250,000 needs full underwriting.** The birth of Lucía and Mateo on Tue 6 Oct 2026 is a qualifying event, and the request came within 90 days, so we've increased Tomás's life cover by $500,000 — the most the option allows for one event — without new medical evidence, on the same terms as his existing cover. For the other $250,000 we need full underwriting: we've sent you the requirements.",
                            ["Life cover $1,500,000 → $2,000,000 under the guaranteed insurability option (birth of twins)", "Further $250,000: full underwriting requirements sent to the adviser"],
                            IncreaseLife(500_000m),
                            Calls: [GioCall, "dataverse.create(task → full underwriting for the further $250,000)", capCall],
                            FollowUp: "Send Simone Larkin the full underwriting requirements for the further $250,000", Available: GioEligible),
                        new("Approve $500,000 under the option only",
                            "**1. Life cover increase — $500,000 approved.** The birth of Lucía and Mateo on Tue 6 Oct 2026 is a qualifying event, so we've increased Tomás's life cover by $500,000, the most the option allows for one event. If he'd like more cover, he can apply for it with full underwriting.",
                            ["Life cover $1,500,000 → $2,000,000 under the guaranteed insurability option (birth of twins)"],
                            IncreaseLife(500_000m),
                            Calls: [GioCall, capCall], Available: GioEligible),
                        new("Underwrite the increase in full",
                            "**1. Life cover increase — full underwriting needed.** The option's conditions aren't all met, so we can consider the increase with full underwriting instead.",
                            ["Life cover increase not applied under the option: offered with full underwriting"],
                            Calls: [GioCall, "dataverse.update(UW item 1 → full underwriting offered)"], Available: s => !GioEligible(s)),
                    ],
                    Script = new ScriptedReview("Approve $500,000 under the option; underwrite the rest"),
                    OfflineAction = s =>
                    {
                        var sc = s.Sc;
                        var gio = DeskRules.EvaluateGio(sc, sc.Gio!.Requested);
                        var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                        if (!gio.Eligible)
                            return new ActionPayload("Underwrite the increase in full: the option's conditions aren't met.", [new("At least one option condition fails.", ["GIO-01–05"])],
                                [GioCall, "dataverse.update(UW item 1 → full underwriting offered)"], "medium", "Underwrite the increase in full");
                        return new ActionPayload("Approve $500,000 under the option, and underwrite the other $250,000.",
                        [
                            new($"It's a contractual right and the conditions pass: the birth of twins, {gio.Checks.First(c => c.Id == "GIO-02").Detail} after the event, age {sc.Age}, no claim in progress.", ["GIO-01", "GIO-02", "GIO-04", "GIO-05"]),
                            new($"The option allows {C(gio.UnderOption)} for one event, so {C(gio.FullyUnderwritten)} of the {C(sc.Gio.Requested)} needs full underwriting.", ["GIO-03"]),
                            new($"Total cover of {C(g.Exposure.Total)} is within the {C(g.Limit)} guideline, and Northvale cover of {C(g.Exposure.NorthvaleTotal)} is inside Reinsurer A's automatic limit.", ["EXP-01", "FIN-NV-03", "TRT-NV-2012"]),
                        ],
                        [GioCall, "dataverse.create(task → full underwriting for the further $250,000)", capCall], "high",
                        "Approve $500,000 under the option; underwrite the rest");
                    },
                },
                new ScenarioItem
                {
                    N = 2, Title = "Remove the private flying exclusion", Kind = ItemKind.Judgement, Basis = "Pursuits review · aviation questionnaire and logbook",
                    RuleSet = "PUR", Short = "Remove the private flying exclusion (life and TPD)", Topic = "aviation",
                    Documents = ["DOC-AVQ", "DOC-LOG", "DOC-ALT"], Rules = ["NV-2012 · PUR-07", "CL-2023 · PUR-05"],
                    Options =
                    [
                        new("Remove exclusion",
                            "**2. Private flying exclusion — removed.** Tomás has held a private pilot licence since 2016 and now has more than 400 hours as pilot in command, flying a certified aircraft, with no aerobatic or display flying and no incidents. Under our manual that's standard terms, so we've removed the exclusion from his life and TPD cover.",
                            ["Life and TPD: private flying exclusion removed"], RemoveTerm("Exclusion · private flying")),
                        new("Keep exclusion",
                            "**2. Private flying exclusion — unchanged for now.** We can review it again with an updated logbook.",
                            ["Life and TPD: private flying exclusion unchanged"]),
                    ],
                    Script = new ScriptedReview("Remove exclusion"),
                    Facts =
                    [
                        new("Hours as pilot in command", "70 (2017)", "410"),
                        new("Flying", "Newly licensed", "Private, by day"),
                        new("Aerobatics or displays", "—", "None"),
                    ],
                    FactsNote = "Flight review current; no accidents or incidents.",
                    FactsCite = "logbook p.1",
                    Timeline =
                    [
                        new("Sep 2016 · private pilot licence", "Pilot logbook p.1"),
                        new("Mar 2017 · exclusion applied at issue (70 hours)", "Policy schedule"),
                        new("2017–2026 · 410 hours, private flying only", "Pilot logbook p.1", "green"),
                        new("Jun 2026 · flight review passed", "Pilot logbook p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "PUR")!;
                        return new ChainPayload(
                        [
                            new("DOC-AVQ", "Aviation questionnaire p.1", "Licence, hours and the flying he does", false),
                            new("DOC-LOG", "Pilot logbook p.1", "410 hours, flight review current", false),
                            new("DOC-ALT", "Alteration form p.2", "No aerobatic, display or experimental flying in 3 years", false),
                        ],
                        [
                            new("Private pilot licence since Sep 2016; 70 hours when the exclusion was applied", ["aviation questionnaire p.1"]),
                            new("410 hours as pilot in command now, about 40 a year", ["logbook p.1", "aviation questionnaire p.1"]),
                            new("Private flights only, in a certified aircraft, by day", ["aviation questionnaire p.1"]),
                            new("No aerobatic, display, racing or experimental flying, and no incidents", ["aviation questionnaire p.1", "logbook p.1", "alteration form p.2"]),
                        ],
                        new ChainRule("NV-2012 · PUR-07", DeskRules.Lookup("NV-2012 · PUR-07")!.Text),
                        new ChainRule("CL-2023 · PUR-05", "gives the same result"),
                        j.BookOutcome.StartsWith("Remove", StringComparison.Ordinal) ? "Remove exclusion" : "Keep exclusion", "high",
                        [
                            "Fewer than 100 hours as pilot in command",
                            "Aerobatic, display, racing or experimental flying",
                            "An accident or incident, or a lapsed flight review",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most private flying exclusion reviews with 100 or more hours removed the exclusion.",
                        "Licensed private pilots flying certified aircraft without aerobatics, both books, 2021–26.",
                        [
                            new("UW-2025-0477", "Aerobatic flying: the exclusion stayed."),
                            new("UW-2024-0815", "62 hours: reviewed again at 100 hours."),
                        ]),
                },
            ],
        };
    }

    // ── 9. Fatima Haddad: diabetes loading review, nothing linked ──────────

    private static DeskScenario Fatima()
    {
        const string caseNo = "UW-2026-10346";
        const string policyNo = "NV-LT-2015-197730";
        var received = new DateOnly(2026, 11, 27);
        var person = new DeskPerson("fatima-haddad", "Fatima Haddad", "FH", new DateOnly(1979, 1, 23), "Parramatta", "NSW", "Chartered accountant (partner)",
            240_000m, 2015, 163, 68m, He: "she", His: "her");
        var vukovic = new DeskAdviser("ADV-NV-2611", "Lena Vukovic", "Harris Park Wealth", "since 2015");
        var business = new DeskEmployer("EMP-1088", "Haddad & Partners Chartered Accountants", 2012, "Business (partner)");
        var load = new TermTag("+100% loading · type 2 diabetes", "loading");

        return new DeskScenario
        {
            Key = "fatima-haddad",
            Title = "Type 2 diabetes loading review",
            RequestType = "alteration request",
            LinkFlag = "Nothing linked in Caldova Life",
            IntakeNote = "One request, one decision: the loading review is an underwriting judgement on the medical evidence.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 27, 12, 30, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7763",
            VariationId = "NV-VAR-2026-0440",
            RecBase = 63100,
            Person = person,
            Adviser = vukovic,
            Employer = business,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2015)", "In force", new DateOnly(2015, 11, 2), vukovic.Id, person.Id,
            [
                new("Life", 1_200_000m, [load]),
                new("TPD (own occupation)", 800_000m, [load]),
                new("Trauma", 200_000m, [load]),
            ], "Up to $500,000 per event", "Life events · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []),
            Diabetes = new DiabetesFacts(new DateOnly(2014, 6, 1), 7.8m, 6.4m, 24, "Metformin only", Insulin: false, Complications: false),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Lena Vukovic", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2015-197730. Life insured and owner: Fatima Haddad. Adviser: Lena Vukovic, Harris Park Wealth (ADV-NV-2611). " +
                           "Request: review the +100% loading for type 2 diabetes — my diabetes has been well controlled on metformin for the last two years (GP report and pathology results attached). " +
                           "Declared annual income: $240,000 (partner, Haddad & Partners Chartered Accountants). Signed Thu 26 Nov 2026; received Fri 27 Nov 2026."),
                    new(2, "Questions answered under the duty to take reasonable care not to make a misrepresentation (explained on screen before the questions): " +
                           "In the last 2 years, have you needed insulin or any new medication for diabetes? No — metformin only. " +
                           "Have you had any complication of diabetes (eyes, kidneys, nerves or heart)? No. Since your policy started, have you had any condition you haven't told us about? No."),
                ], false, "The adviser's request, declared income and the disclosure answers", "alteration form"),
                new("DOC-GP", "gp-report.pdf", "GP report — Dr Hana Saleh, Church Street Family Medical (20 Nov 2026)", "GP report", "Medical evidence", "Email capture (AI/OCR)", received,
                [
                    new(1, "Patient: Fatima Haddad, a patient of this practice since 2010. Type 2 diabetes diagnosed in June 2014 (HbA1c 8.1% at diagnosis), treated with metformin 1 g twice a day, diet and exercise; never on insulin. HbA1c has been under 7.0% since November 2024 (results attached). " +
                           "Annual checks in October 2026: retinal screening normal, kidney function and urine albumin normal, foot examination normal. Blood pressure 122/76; cholesterol at target without treatment. Non-smoker. Height 163 cm, weight 68 kg (BMI 25.6). Works full time."),
                ], true, "Diabetes history, treatment and complication checks", "GP"),
                new("DOC-PATH", "pathology-hba1c.pdf", "Pathology results — HbA1c (Nov 2024 – Nov 2026)", "Pathology results", "Medical evidence", "Pathology upload", received,
                    [new(1, "HbA1c results for Fatima Haddad: Thu 14 Nov 2024 6.5%; Thu 15 May 2025 6.3%; Thu 13 Nov 2025 6.4%; Thu 14 May 2026 6.4%; Thu 12 Nov 2026 6.4%. Five results over 24 months, all under 7.0% (average 6.4%).")],
                    true, "Five HbA1c results, average 6.4%", "pathology"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2015, 11, 2), "Duty of disclosure", 42, "held as data", []),
            AlterationDisclosure = new("Alteration request", received, "Reasonable care not to make a misrepresentation", 3, "variation after Oct 2021",
            [
                new("In the last 2 years, have you needed insulin or any new medication for diabetes?", "No — metformin only"),
                new("Have you had any complication of diabetes (eyes, kidneys, nerves or heart)?", "No"),
                new("Since your policy started, have you had any condition you haven't told us about?", "No"),
            ]),
            LinkScript = "Confirm",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                return new LinkPayload(
                [
                    new("**Nothing linked in Caldova Life**: no policies, applications, group cover or claims on her life.", null),
                    new($"Total life cover is **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}.", "rules"),
                    new("Every document was screened: **nothing withheld**.", null),
                ],
                $"No records in the Caldova Life book are connected to {sc.Person.Name}.",
                "decide the loading review on Northvale's manual and her HbA1c results.",
                [
                    "A search of both books found nothing that bears on this decision.",
                ],
                [
                    "No other cover, applications or claims in either book.",
                    "Total cover is well within the financial guideline.",
                ],
                "");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Review the +100% diabetes loading", Kind = ItemKind.Judgement, Basis = "Medical underwriting · GP report and two years of HbA1c results",
                    RuleSet = "END", Short = "Review the +100% loading (type 2 diabetes)", Topic = "diabetes",
                    Documents = ["DOC-GP", "DOC-PATH", "DOC-ALT"], Rules = ["NV-2012 · END-02", "CL-2023 · END-01"],
                    Options =
                    [
                        new("Reduce to +50%",
                            "**1. Diabetes loading — reduced from +100% to +50%.** Fatima's HbA1c results have averaged 6.4% over the last two years on metformin alone, and her GP confirms no complications. Under our manual that's a +50% loading, so we've reduced it on her life, TPD and trauma cover.",
                            ["Life, TPD and trauma: type 2 diabetes loading reduced from +100% to +50%"],
                            ReplaceTerm("+100% loading", t => t with { Text = "+50% loading · type 2 diabetes" })),
                        new("Remove loading",
                            "**1. Diabetes loading — removed.** We've removed the loading from her life, TPD and trauma cover.",
                            ["Life, TPD and trauma: diabetes loading removed"], RemoveTerm("+100% loading")),
                        new("Keep +100%",
                            "**1. Diabetes loading — unchanged for now.** We can review it again with a further year of HbA1c results.",
                            ["Diabetes loading unchanged at +100%"]),
                    ],
                    Script = new ScriptedReview("Reduce to +50%", ReviewTask: true),
                    ReviewTask = "Create review task for Nov 2028 (HbA1c results) and tell the adviser",
                    ReviewTaskLine = "Review task created for Nov 2028: HbA1c results; adviser told",
                    ReviewTaskLetter = "We can review it again in Nov 2028 with two more years of results; if her diabetes goes into remission without medication, the loading can come off.",
                    Facts =
                    [
                        new("HbA1c", "7.8% (2015)", "6.4% average"),
                        new("Treatment", "Metformin", "Metformin only"),
                        new("Complications", "None", "None (eyes, kidneys, feet)"),
                    ],
                    FactsNote = "Five results over 24 months, all under 7.0%.",
                    FactsCite = "pathology p.1",
                    Timeline =
                    [
                        new("Jun 2014 · type 2 diabetes diagnosed (HbA1c 8.1%)", "GP report p.1"),
                        new("Nov 2015 · +100% loading at issue (HbA1c 7.8%)", "Policy schedule"),
                        new("Nov 2024 – Nov 2026 · five HbA1c results, 6.3–6.5%", "Pathology p.1", "green"),
                        new("Oct 2026 · eye, kidney and foot checks normal", "GP report p.1", "green"),
                    ],
                    OfflineChain = s =>
                    {
                        var j = DeskRules.Judgement(s.Sc, "END")!;
                        return new ChainPayload(
                        [
                            new("DOC-GP", "GP report p.1", "History, treatment and complication checks", false),
                            new("DOC-PATH", "Pathology p.1", "Five HbA1c results, Nov 2024 – Nov 2026", false),
                            new("DOC-ALT", "Alteration form p.2", "No insulin, no new medication, no complications", false),
                        ],
                        [
                            new("Type 2 diabetes since Jun 2014, on metformin alone; never on insulin", ["GP p.1"]),
                            new("HbA1c averaged 6.4% over 24 months, every result under 7.0%", ["pathology p.1"]),
                            new("No complications: eye, kidney and foot checks normal in Oct 2026", ["GP p.1"]),
                            new("Non-smoker; BMI 25.6; blood pressure 122/76", ["GP p.1"]),
                        ],
                        new ChainRule("NV-2012 · END-02", DeskRules.Lookup("NV-2012 · END-02")!.Text),
                        new ChainRule("CL-2023 · END-01", "gives the same result"),
                        j.BookOutcome.StartsWith("+50%", StringComparison.Ordinal) ? "Reduce to +50%"
                            : j.BookOutcome.StartsWith("Standard", StringComparison.Ordinal) ? "Remove loading" : "Keep +100%", "high",
                        [
                            "An HbA1c of 7.0% or more",
                            "Insulin, or a second diabetes medication",
                            "Any complication (eyes, kidneys, nerves or heart)",
                        ],
                        "None found in the evidence provided.");
                    },
                    Similar = new SimilarPayload(
                        "Most reviews with two years of HbA1c under 7.0% reduced the loading to +50%.",
                        "Type 2 diabetes on diet or metformin, without complications, both books, 2022–26.",
                        [
                            new("UW-2025-0262", "HbA1c 7.3%: +100% kept."),
                            new("UW-2024-1781", "Off medication with HbA1c under 6.0% for 2 years: loading removed (remission)."),
                        ]),
                },
            ],
        };
    }

    // ── 10. Oliver Grant: cancelling trauma while a replacement is underwritten ─

    private static DeskScenario Oliver()
    {
        const string caseNo = "UW-2026-10350";
        const string policyNo = "NV-LT-2008-061904";
        const string appNo = "CL-NB-88431";
        var received = new DateOnly(2026, 11, 27);
        var person = new DeskPerson("oliver-grant", "Oliver Grant", "OG", new DateOnly(1968, 7, 30), "Gympie", "QLD", "Beef cattle farmer (owner)",
            150_000m, 2008, 183, 92m, He: "he", His: "his");
        var prentice = new DeskAdviser("ADV-NV-1206", "Neil Prentice", "Mary Valley Financial", "since 2008");
        var moore = new DeskAdviser("ADV-CL-6630", "Bianca Moore", "Sunshine Coast Risk Advice", "first contact 2026", Books.Caldova);
        var business = new DeskEmployer("EMP-1103", "Grant Pastoral Co.", 1995, "Business (owner)");
        var nextDue = new DateOnly(2026, 12, 19);
        const string alt = "rules.evaluate(NV-ALT, v1.2)";

        return new DeskScenario
        {
            Key = "oliver-grant",
            Title = "Cancelling trauma cover while a replacement is being underwritten",
            RequestType = "alteration request",
            LinkFlag = "Caldova Life application · 20 Nov",
            IntakeNote = "One request, one decision: cancelling cover is the owner's right under the policy terms (cl. 11), decided by its conditions — with a replacement check across the group.",
            CaseNumber = caseNo,
            Received = received,
            ArrivedAt = new DateTimeOffset(2026, 11, 27, 13, 45, 0, TimeSpan.FromHours(11)),
            AuditId = "AUD-7766",
            VariationId = "NV-VAR-2026-0443",
            RecBase = 64100,
            Person = person,
            Adviser = prentice,
            OtherAdvisers = [moore],
            Employer = business,
            Policy = new DeskPolicy(policyNo, Books.Northvale, "Northvale Protect (2008)", "In force", new DateOnly(2008, 8, 19), prentice.Id, person.Id,
            [
                new("Life", 700_000m, []),
                new("TPD (any occupation)", 400_000m, []),
                new("Trauma", 200_000m, []),
            ], "Up to $500,000 per event", "Life events · within 90 days · before age 55", DeskSeed.TreatyNorthvale.Id, []),
            Applications = [new(appNo, Books.Caldova, person.Id, 0m, "Pending", "Referred — GP report requested", new DateOnly(2026, 11, 20), moore.Id, DeskSeed.TreatyCaldova.Id, "Trauma $200,000")],
            Alteration = new AlterationFacts("Cancel trauma cover", "Trauma", 200_000m, new DateOnly(2026, 11, 25), nextDue),
            Documents =
            [
                new("DOC-ALT", "alteration-form.pdf", "Alteration request form", "Alteration form", "Request", "Adviser portal · Neil Prentice", received,
                [
                    new(1, "Alteration request for Northvale Protect policy NV-LT-2008-061904. Life insured and owner: Oliver Grant. Adviser: Neil Prentice, Mary Valley Financial (ADV-NV-1206). " +
                           "Request: cancel the trauma cover of $200,000 — the premiums have become hard to justify. Life and TPD cover to continue unchanged. Signed by the owner on Wed 25 Nov 2026; received Fri 27 Nov 2026."),
                    new(2, "Owner's declaration: Do you want the change from the next premium due date? Yes. Does anyone else (a lender or an assignee) have an interest in this policy? No. " +
                           "I understand that cover I cancel can only be restored with a new application and full underwriting."),
                ], false, "The owner's request and declaration", "alteration form"),
                new("DOC-SCHED", "policy-schedule.pdf", "Policy schedule (anniversary 19 Aug 2026)", "Policy schedule", "Policy record", "Policy admin", received,
                    [new(1, "Northvale Protect NV-LT-2008-061904 — life insured and owner Oliver Grant. Life $700,000; TPD (any occupation) $400,000; trauma $200,000; all on standard terms. Premiums are paid monthly on the 19th; next due Sat 19 Dec 2026. No assignment or third-party interest noted.")],
                    false, "Benefits, premium dates and interests noted", "schedule"),
            ],
            OriginalDisclosure = new("Original application", new DateOnly(2008, 8, 19), "Duty of disclosure", 35, "held as data", []),
            AlterationDisclosure = new("Owner's declaration", received, "Owner's declaration (no health questions)", 2, "cancellation request",
            [
                new("Do you want the change from the next premium due date?", "Yes"),
                new("Does anyone else (a lender or an assignee) have an interest in this policy?", "No"),
            ]),
            NoteTo = new LinkTarget(appNo, "Replacement note", "the Caldova Life new business underwriter"),
            LinkScript = "Share",
            OfflineLink = s =>
            {
                var sc = s.Sc;
                var g = DeskRules.EvaluateGuidelines(sc, WhatIf.For(sc), s);
                var app = sc.Applications[0];
                var adv = sc.AdviserById(app.AdviserId)!;
                return new LinkPayload(
                [
                    new($"**A Caldova Life trauma application is pending**: lodged {DeskFmt.Short(app.Lodged)} by a different adviser, and referred for a GP report.", app.Number),
                    new("He's asked Northvale to **cancel the trauma cover it would replace**.", "alteration form"),
                    new($"Total life cover is **{C(g.Exposure.Total)}**, within the guideline of {C(g.Limit)}: life cover isn't changing.", "rules"),
                    new("Every document was screened: **nothing withheld**.", null),
                ],
                $"Caldova Life application {app.Number} ({app.CoverText.ToLowerInvariant()}) was lodged on {DeskFmt.Date(app.Lodged)} through {adv.Name} ({adv.Practice}) and has been referred for a GP report.",
                "don't cancel yet: confirm with the Northvale adviser, keep the trauma cover until the new cover is decided, and tell the Caldova Life underwriter.",
                [
                    "Cancelling first could leave him without trauma cover if the new cover is declined or comes with an exclusion.",
                    $"At {sc.Age}, new cover is underwritten on today's health; the Northvale cover was underwritten in 2008.",
                    "A replacement should be confirmed, not assumed — without telling one adviser about the other's application.",
                ],
                [
                    "Trauma cover doesn't count towards total life cover.",
                    "Life and TPD cover aren't changing.",
                    "No claim in either book.",
                ],
                $"Replacement note for {app.Number} (Caldova Life new business). Oliver Grant has asked Northvale Life to cancel his trauma cover of {M(sc.Alteration!.Amount)} on {sc.Policy.Number} ({sc.CaseNumber}). " +
                $"We're confirming with his Northvale adviser before cancelling, so that cover stays in force while your application is assessed. Please let the underwriting desk know when you decide. — {People.Sophie.Name}, {People.Sophie.Role}");
            },
            Items =
            [
                new ScenarioItem
                {
                    N = 1, Title = "Cancel trauma cover", Kind = ItemKind.Contractual, Basis = "Reducing or cancelling cover · policy terms cl. 11",
                    RuleSet = DeskRules.AltSet, Short = "Cancel trauma cover ($200,000)",
                    Options =
                    [
                        new("Confirm with the adviser first",
                            "**1. Trauma cover — we'd like to confirm before cancelling.** Before we cancel Oliver's trauma cover, please confirm with him that he still wants it cancelled now. If he's replacing it, we recommend keeping this cover until the new cover is in place, so he isn't left without cover in between. Once you confirm, we'll cancel it from the next premium due date after that.",
                            ["Trauma cancellation on hold: adviser asked to confirm before cancelling (replacement check)"],
                            Calls: [alt, "dataverse.create(task → confirm with the adviser before cancelling)", "dataverse.update(UW item 1 → on hold)"],
                            FollowUp: $"Confirm with Neil Prentice before cancelling the trauma cover; keep it until {appNo} is decided"),
                        new("Cancel trauma cover",
                            $"**1. Trauma cover — cancelled.** As Oliver asked, we've cancelled his trauma cover of $200,000 from the next premium due date, {DeskFmt.Date(nextDue)}. His life and TPD cover continue unchanged. Cover that's cancelled can only be restored with a new application and full underwriting.",
                            [$"Trauma $200,000 cancelled from {DeskFmt.ShortYear(nextDue)} (owner's request)"],
                            p => p with { Benefits = p.Benefits.Where(b => b.Name != "Trauma").ToList() },
                            Calls: [alt, "dataverse.update(UW item 1 → cancelled)"], Available: s => DeskRules.EvaluateAlteration(s.Sc).Eligible),
                    ],
                    Script = new ScriptedReview("Confirm with the adviser first"),
                    OfflineAction = s =>
                    {
                        var app = DeskRules.Replacements(s.Sc).FirstOrDefault();
                        if (app is null)
                            return new ActionPayload("Cancel the trauma cover from the next premium due date.", [new("The owner asked, and nothing stops the change.", ["ALT-01–04"])],
                                [alt, "dataverse.update(UW item 1 → cancelled)"], "high", "Cancel trauma cover");
                        return new ActionPayload("Hold the cancellation and confirm with the adviser first: the cover is being replaced by cover still being underwritten.",
                        [
                            new("He's the owner and nothing stops the cancellation itself: ALT-01–03 pass.", ["ALT-01–03"]),
                            new($"A Caldova Life trauma application ({app.Number}) is pending and has been referred for a GP report (ALT-04).", ["ALT-04", app.Number]),
                            new("If the new cover comes with an exclusion or isn't accepted, cancelling now would leave him without trauma cover. Ask the adviser to confirm, without mentioning the other adviser's application.", ["ALT-04"]),
                        ],
                        [alt, "dataverse.create(task → confirm with the adviser before cancelling)", "dataverse.update(UW item 1 → on hold)"], "high",
                        "Confirm with the adviser first");
                    },
                },
            ],
            LetterClose = s => s.Item(1)?.Decision?.Outcome == "Cancel trauma cover"
                ? "His premium from that date will reflect the change, and the policy schedule we send him confirms his cover. His answers to the owner's declaration are recorded with the exact wording."
                : "Nothing on the policy changes until you confirm: his life, TPD and trauma cover continue, and so do his premiums. His answers to the owner's declaration are recorded with the exact wording.",
        };
    }
}
