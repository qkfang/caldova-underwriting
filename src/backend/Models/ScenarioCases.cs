namespace CaldovaUnderwriting.App.Models;

/// <summary>
/// The five underwriting cases the workbench runs end to end. Each one follows a
/// different path through Caldova Life's underwriting operation:
/// <list type="number">
/// <item>STP new business from the adviser portal (no person needed).</item>
/// <item>Medical referral with evidence follow-ups (GP report by email capture).</item>
/// <item>Cover increase for a business owner, outside the reinsurance treaty (facultative).</item>
/// <item>Paper application read by document capture (AI/OCR), self-employed income
/// protection and pursuits.</item>
/// <item>Postponement after the GP report shows an investigation still under way.</item>
/// </list>
/// People, businesses, policy numbers and premiums are fictional.
/// </summary>
public static class ScenarioCases
{
    public const string SeniorUnderwriter = "Sophie Turner, Senior Underwriter";
    public const string ChiefUnderwriter = "Helen Zhao, Chief Underwriter";

    private static readonly Adviser AmeliaPark = new(
        "ADV-20417", "Amelia Park", "Harbourside Risk Advisers", "amelia.park@harbourside-risk.example",
        true, "Registered relevant provider; authorised for life risk products",
        "Hybrid: 60% upfront and 20% ongoing of premium (+GST), within the LIF caps; client consent on file");

    private static readonly Adviser LiamOConnor = new(
        "ADV-31088", "Liam O'Connor", "Coastline Business Risk", "liam.oconnor@coastline-risk.example",
        true, "Registered relevant provider; authorised for life risk and business protection",
        "Level: 30% of premium (+GST) every year, within the LIF caps; client consent on file");

    private static readonly Adviser PriyaShah = new(
        "ADV-27703", "Priya Shah", "Westgate Advice Group", "priya.shah@westgate-advice.example",
        true, "Registered relevant provider; authorised for life risk products",
        "Hybrid: 60% upfront and 20% ongoing of premium (+GST), within the LIF caps; client consent on file");

    private static readonly Disclosure NoTests = new("Investigations",
        "Are you awaiting the results of any tests or investigations, or have you been advised to have any?", "No", "");

    public static readonly UwCase Josh = new(
        Key: "josh",
        CaseNumber: "UW-20261116-NB001",
        Title: "Straight-through new business",
        ShortTitle: "STP new business",
        Icon: "⚡",
        Accent: "#0ea5e9",
        RequestType: "New business",
        Channel: "Adviser portal e-application",
        Lodged: new DateTime(2026, 11, 16, 9, 12, 0),
        Signed: new DateOnly(2026, 11, 16),
        Adviser: AmeliaPark,
        Life: new LifeInsured("Josh Nguyen", "Male", new DateOnly(1995, 3, 8), 31, "NSW",
            "Software engineer", "Office-based software development, hybrid work", "Salaried",
            135_000m, 128_000m, "Base salary (payslip at claim)", 178, 74, "Non-smoker (never smoked or vaped)", false, 4,
            "None", "None planned"),
        PolicyOwner: "Josh Nguyen (self-owned, outside super)",
        ScvId: "SCV-1048211",
        MdmMatch: "No match — new single customer view record SCV-1048211 created",
        Business: null,
        Covers:
        [
            new("Life", 900_000m, "Stepped premiums", "Self-owned"),
            new("TPD (own occupation, linked to life)", 900_000m, "Stepped premiums", "Self-owned"),
            new("Income protection", 7_000m, "90-day waiting period, benefit to age 65", "Self-owned"),
        ],
        Disclosures:
        [
            new("Health", "In the last 5 years, have you had any illness, injury or condition, or seen a specialist?", "No", ""),
            new("Smoking", "In the last 12 months, have you smoked or vaped tobacco or nicotine?", "No", ""),
            new("Pursuits", "Do you take part in hazardous pursuits (motor sport, diving below 40 m, aviation, climbing)?", "No", ""),
            new("Family history", "Has a parent or sibling had heart disease, stroke, cancer or diabetes before age 60?", "No", ""),
            NoTests,
        ],
        Impairments: [],
        ExistingPolicies: [],
        Documents: [],
        Evidence: [],
        Reinsurance: null,
        StandardAnnualPremium: 1_642.10m,
        ProposedAnnualPremium: 1_642.10m,
        NewPolicyNumber: "CL-6104821",
        Story: "Josh, 31, a software engineer, applies through his adviser Amelia Park for life and TPD cover of $900,000 and income protection of $7,000 a month. Every health and lifestyle answer is clean and the cover is inside the automated underwriting mandate, so the rules engine accepts it at standard rates in minutes and the policy is issued without anyone touching it — then Quinn's agent checks it as part of the STP sample.",
        Flow: "Adviser portal → rules engine (STP) → policy admin → correspondence → CRM",
        Expected: new("Accepted — standard (STP)", "ok",
            "Life and TPD $900,000 and income protection $7,000 a month at standard rates, issued in 4 minutes",
            new DateOnly(2026, 11, 16), "STP mandate (automated)"),
        Clarifications: []);

    public static readonly UwCase Sarah = new(
        Key: "sarah",
        CaseNumber: "UW-20261117-NB002",
        Title: "Medical referral with evidence follow-ups",
        ShortTitle: "Medical referral",
        Icon: "🩺",
        Accent: "#10b981",
        RequestType: "New business",
        Channel: "Adviser portal e-application",
        Lodged: new DateTime(2026, 11, 17, 10, 40, 0),
        Signed: new DateOnly(2026, 11, 17),
        Adviser: AmeliaPark,
        Life: new LifeInsured("Sarah Mitchell", "Female", new DateOnly(1980, 6, 21), 46, "NSW",
            "Secondary school teacher", "Classroom teaching, Years 9–12 science", "Salaried",
            124_000m, 119_500m, "Base salary (payslip at claim)", 165, 90, "Non-smoker (quit smoking in 2019)", false, 6,
            "None", "UK holiday, Jul 2027"),
        PolicyOwner: "Sarah Mitchell (self-owned, outside super)",
        ScvId: "SCV-1031944",
        MdmMatch: "Matched SCV-1031944 (existing group life member through Teachers First Super)",
        Business: null,
        Covers:
        [
            new("Life", 1_500_000m, "Stepped premiums", "Self-owned"),
            new("TPD (any occupation, linked to life)", 1_000_000m, "Stepped premiums", "Self-owned"),
            new("Trauma", 250_000m, "Stepped premiums", "Self-owned"),
            new("Income protection", 7_000m, "90-day waiting period, benefit to age 65", "Self-owned"),
        ],
        Disclosures:
        [
            new("Blood pressure", "Have you ever had high blood pressure?", "Yes",
                "Diagnosed Mar 2023; perindopril 5 mg daily; reviewed by GP every 6 months; last reading \"about 135/85\""),
            new("Build", "Height and weight", "165 cm, 90 kg", "BMI 33.1"),
            new("Family history", "Has a parent or sibling had heart disease, stroke, cancer or diabetes before age 60?", "Yes",
                "Father — heart attack at 58, alive and well"),
            new("Smoking", "In the last 12 months, have you smoked or vaped tobacco or nicotine?", "No", "Quit smoking in 2019"),
            new("Alcohol", "How many standard drinks a week?", "6", ""),
            NoTests,
        ],
        Impairments:
        [
            new("hypertension", "High blood pressure (treated)",
                "Essential hypertension since Mar 2023 on one medication (perindopril 5 mg); GP readings 138/86, 142/88, 136/84 (average 139/86); no end-organ damage; ECG Sep 2025 normal",
                "Application and GP report (Dr Ruth Alvarez, received Tue 24 Nov 2026)",
                new Dictionary<string, double> { ["systolic"] = 138.7, ["diastolic"] = 86, ["medications"] = 1 }),
            new("bmi", "Build (BMI 33.1)", "165 cm, 90 kg — BMI 33.1, confirmed in the GP report", "Application and GP report",
                new Dictionary<string, double> { ["bmi"] = 33.1 }),
            new("family-history-cv", "Family history of heart disease",
                "Father had a heart attack at 58; Sarah has her own cardiovascular risk factor (treated hypertension)",
                "Application", new Dictionary<string, double> { ["relativeAge"] = 58, ["ownRiskFactor"] = 1 }),
        ],
        ExistingPolicies:
        [
            new("GL-TFS-0441876", "Caldova Group Life — Teachers First Super (default cover)", "Teachers First Super (trustee)",
                "In force", new DateOnly(2014, 2, 3), [new("Life", 210_000m), new("TPD", 210_000m)]),
        ],
        Documents:
        [
            new("DOC-NB002-PATH", "Pathology", "Blood profile — Medilink Pathology", "Pathology provider upload",
                "Medilink Pathology", new DateOnly(2026, 11, 20),
                [
                    new("HbA1c", "5.6% (normal)"), new("Total cholesterol", "5.9 mmol/L"), new("HDL", "1.3 mmol/L"),
                    new("LDL", "3.9 mmol/L"), new("Triglycerides", "1.6 mmol/L"), new("Liver function (ALT, GGT)", "Normal"),
                    new("Urine microalbumin", "Normal"),
                ],
                "Blood profile within normal limits apart from mildly raised total and LDL cholesterol; no sign of diabetes or liver or kidney disease."),
            new("DOC-NB002-PMAR", "GP report", "GP report (PMAR) — Dr Ruth Alvarez, Northbridge Family Practice", "Email capture (AI/OCR)",
                "Dr Ruth Alvarez, Northbridge Family Practice", new DateOnly(2026, 11, 24),
                [
                    new("Diagnosis", "Essential hypertension, diagnosed Mar 2023"),
                    new("Treatment", "Perindopril 5 mg daily since Mar 2023; no changes"),
                    new("Blood pressure readings", "12 Aug 2026 138/86 · 3 Jun 2026 142/88 · 4 Feb 2026 136/84"),
                    new("End-organ damage", "None; ECG Sep 2025 normal; eGFR 88"),
                    new("Weight", "90 kg, BMI 33; weight management advised"),
                    new("Other conditions", "Nil; no diabetes"),
                    new("Family history", "Father — myocardial infarction at 58"),
                    new("Compliance", "Attends six-monthly reviews"),
                ],
                "Treated hypertension on a single agent with average readings of 139/86 over the last three visits, no complications, and BMI 33.",
                "96% (BP readings confirmed by Evan)"),
        ],
        Evidence:
        [
            new("REQ-1", "Blood profile (HbA1c, lipids, liver and kidney function)", "Grid: age 41–50, life and TPD $1m–$2m",
                "Medilink Pathology", new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 20), "DOC-NB002-PATH", []),
            new("REQ-2", "GP report (PMAR): blood pressure history, last three readings, treatment and complications",
                "Disclosed high blood pressure", "Dr Ruth Alvarez, Northbridge Family Practice",
                new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 24), "DOC-NB002-PMAR",
                [
                    new(new DateOnly(2026, 11, 20), "Evan's agent", "Business day 3: reminder emailed to the practice manager with the authority attached"),
                    new(new DateOnly(2026, 11, 23), "Evan's agent", "Practice confirmed the report is with Dr Alvarez to complete"),
                ]),
        ],
        Reinsurance: null,
        StandardAnnualPremium: 4_870.40m,
        ProposedAnnualPremium: 7_402.60m,
        NewPolicyNumber: "CL-6104866",
        Story: "Sarah, 46, a teacher, discloses treated high blood pressure, a BMI of 33 and her father's heart attack at 58. The rules engine refers the case; Evan's agent orders a blood profile and a GP report and chases the GP on day 3, document capture reads the report the day it arrives by email, Mira's agent rates the evidence against the manual, and Sophie approves a counter-offer with loadings the agents have explained in plain English.",
        Flow: "Adviser portal → rules engine (refer) → workflow → GP report by email → document capture (AI/OCR) → archive → underwriting → approval → correspondence → CRM",
        Expected: new("Counter-offer — loadings", "warn",
            "Life and TPD +50%, trauma +75% and income protection +50%, reviewable after 2 years",
            new DateOnly(2026, 11, 25), SeniorUnderwriter),
        Clarifications: []);

    public static readonly UwCase David = new(
        Key: "david",
        CaseNumber: "UW-20261118-ALT003",
        Title: "Business cover increase with facultative reinsurance",
        ShortTitle: "Increase + facultative",
        Icon: "🏗️",
        Accent: "#6366f1",
        RequestType: "Increase (alteration) and new key person cover",
        Channel: "Adviser portal alteration request",
        Lodged: new DateTime(2026, 11, 18, 14, 5, 0),
        Signed: new DateOnly(2026, 11, 18),
        Adviser: LiamOConnor,
        Life: new LifeInsured("David Okafor", "Male", new DateOnly(1974, 2, 14), 52, "NSW",
            "Managing director, civil engineering firm", "80% office and management; 20% site visits, no manual work", "Company director",
            280_000m, 265_000m, "Total remuneration package from Okafor Civil Pty Ltd", 182, 90, "Non-smoker", false, 8,
            "None", "Business travel to New Zealand and Singapore"),
        PolicyOwner: "Buy-sell: David Okafor (self-owned under the shareholders' buy-sell agreement); key person: Okafor Civil Pty Ltd",
        ScvId: "SCV-1007315",
        MdmMatch: "Matched SCV-1007315 (Caldova Life policyholder since 2019, and a group life member through Westpoint Super)",
        Business: new BusinessFacts("Okafor Civil Pty Ltd", 14_000_000m, new DateOnly(2026, 9, 30), "Harbour Valuations",
            25m, 280_000m, "Leads client relationships and tendering; generates most new contracts"),
        Covers:
        [
            new("Life (buy-sell)", 3_500_000m, "Stepped premiums — increase from $2,000,000", "Self-owned (buy-sell agreement)", "Buy-sell", 2_000_000m),
            new("TPD (buy-sell, linked to life)", 3_000_000m, "Stepped premiums — increase from $1,500,000", "Self-owned (buy-sell agreement)", "Buy-sell", 1_500_000m),
            new("Key person life", 1_000_000m, "Stepped premiums — new policy", "Okafor Civil Pty Ltd", "Key person"),
            new("Key person TPD (linked)", 1_000_000m, "Stepped premiums — new policy", "Okafor Civil Pty Ltd", "Key person"),
        ],
        Disclosures:
        [
            new("Cholesterol", "Have you ever had raised cholesterol?", "Yes",
                "Rosuvastatin 10 mg daily since 2021; last test normal"),
            new("Health", "Any other illness, injury or condition in the last 5 years?", "No", ""),
            new("Smoking", "In the last 12 months, have you smoked or vaped tobacco or nicotine?", "No", ""),
            new("Pursuits", "Do you take part in hazardous pursuits?", "No", ""),
            new("Business", "Purpose of the increase", "Buy-sell revalued",
                "Business valued at $14.0m on 30 Sep 2026 (was $8.0m); four shareholders at 25%"),
            NoTests,
        ],
        Impairments:
        [
            new("cholesterol-treated", "Raised cholesterol (treated)",
                "Rosuvastatin since 2021; total cholesterol 4.6 mmol/L, LDL 2.6 on treatment", "Application and blood profile",
                new Dictionary<string, double> { ["totalCholesterol"] = 4.6 }),
        ],
        ExistingPolicies:
        [
            new("CL-4471902", "Caldova Business Protection — buy-sell", "David Okafor", "In force", new DateOnly(2019, 7, 1),
                [new("Life", 2_000_000m), new("TPD", 1_500_000m)], AlteredByThisCase: true),
            new("GL-WPS-0218803", "Caldova Group Life — Westpoint Super", "Westpoint Super (trustee)", "In force",
                new DateOnly(2016, 8, 15), [new("Life", 400_000m), new("TPD", 400_000m)]),
        ],
        Documents:
        [
            new("DOC-ALT003-VAL", "Business valuation", "Valuation letter and buy-sell agreement — Harbour Valuations", "Adviser portal upload",
                "Harbour Valuations (for Okafor Civil Pty Ltd)", new DateOnly(2026, 11, 19),
                [
                    new("Enterprise value", "$14,000,000 at 30 Sep 2026"), new("Shareholders", "4 × 25%"),
                    new("David's share", "$3,500,000"), new("Buy-sell agreement", "Dated 1 Oct 2026; funded by insurance; life and TPD triggers"),
                ],
                "Independent valuation less than 12 months old; David's 25% is worth $3.5m and the agreement is funded by insurance."),
            new("DOC-ALT003-FIN", "Financial statements", "Okafor Civil Pty Ltd financial statements FY2025-26", "Adviser portal upload",
                "Okafor Civil Pty Ltd (accountant-prepared)", new DateOnly(2026, 11, 19),
                [
                    new("Revenue", "$22.4m"), new("Gross profit", "$6.1m"), new("Net profit before tax", "$2.3m"),
                    new("David's total package", "$280,000"), new("Key person role", "Client relationships and tendering"),
                ],
                "Profitable business; David's package of $280,000 supports key person cover of up to $1.4m on the 5 × package basis."),
            new("DOC-ALT003-EXAM", "Medical examination", "Paramedical examination — Nurse-on-Call Paramedical", "Provider upload",
                "Nurse-on-Call Paramedical", new DateOnly(2026, 11, 20),
                [
                    new("Blood pressure", "128/82"), new("Pulse", "68, regular"), new("Height and weight", "182 cm, 90 kg (BMI 27.2)"),
                    new("Urinalysis", "Normal"), new("Examination", "No abnormalities found"),
                ],
                "Normal examination."),
            new("DOC-ALT003-PATH", "Pathology", "Blood profile — Medilink Pathology", "Pathology provider upload",
                "Medilink Pathology", new DateOnly(2026, 11, 20),
                [
                    new("Total cholesterol", "4.6 mmol/L (on rosuvastatin)"), new("LDL", "2.6 mmol/L"), new("HDL", "1.2 mmol/L"),
                    new("HbA1c", "5.4%"), new("Liver function", "Normal"), new("PSA", "1.1 µg/L"),
                ],
                "Normal results; cholesterol well controlled on treatment."),
            new("DOC-ALT003-ECG", "ECG", "Resting ECG — Nurse-on-Call Paramedical", "Provider upload",
                "Nurse-on-Call Paramedical (reported by cardiologist)", new DateOnly(2026, 11, 20),
                [new("Rhythm", "Sinus rhythm, 66 bpm"), new("Report", "Normal ECG")],
                "Normal resting ECG."),
        ],
        Evidence:
        [
            new("REQ-1", "Medical examination", "Grid: age 51–60, life and TPD over $3m (total on the life)",
                "Nurse-on-Call Paramedical", new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 20), "DOC-ALT003-EXAM", []),
            new("REQ-2", "Blood profile", "Grid: age 51–60, life and TPD over $3m", "Medilink Pathology",
                new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 20), "DOC-ALT003-PATH", []),
            new("REQ-3", "Resting ECG", "Grid: age 51–60, life and TPD over $3m", "Nurse-on-Call Paramedical",
                new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 20), "DOC-ALT003-ECG", []),
            new("REQ-4", "Business valuation and buy-sell agreement", "Buy-sell cover", "Liam O'Connor (adviser)",
                new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 19), "DOC-ALT003-VAL", []),
            new("REQ-5", "Company financial statements and key person questionnaire", "Key person cover; business cover over $2m",
                "Liam O'Connor (adviser)", new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 19), "DOC-ALT003-FIN", []),
        ],
        Reinsurance: new("SCR-F-26-1187", new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 24),
            "Hannah Mills, Southern Cross Re", "Accepted at standard rates",
            "No conditions beyond Caldova Life's evidence; offer open for 60 days"),
        StandardAnnualPremium: 17_880.00m,
        ProposedAnnualPremium: 17_880.00m,
        NewPolicyNumber: "CL-6105033",
        Story: "David, 52, owns a quarter of a civil engineering firm that has just been revalued at $14m. His adviser asks to lift his buy-sell cover to $3.5m and add $1m of key person cover. With his existing retail and group cover, the totals on his life go past the reinsurance treaty's automatic limits, so Rhys's agent prepares a facultative referral. Southern Cross Re accepts at standard rates and Helen, the Chief Underwriter, signs off.",
        Flow: "Adviser portal (alteration) → customer master (existing cover) → workflow → evidence → financial and medical underwriting → reinsurer portal (facultative) → Chief Underwriter approval → policy admin (alteration + new policy) → correspondence → CRM",
        Expected: new("Increase accepted — standard (facultative)", "ok",
            "Buy-sell life $3.5m and TPD $3.0m, key person life and TPD $1.0m, at standard rates after Southern Cross Re accepted",
            new DateOnly(2026, 11, 24), ChiefUnderwriter),
        Clarifications: []);

    public static readonly UwCase Ryan = new(
        Key: "ryan",
        CaseNumber: "UW-20261119-NB004",
        Title: "Paper application — self-employed income protection",
        ShortTitle: "Paper application",
        Icon: "🧾",
        Accent: "#f59e0b",
        RequestType: "New business",
        Channel: "Paper application by mail (document capture, AI/OCR)",
        Lodged: new DateTime(2026, 11, 19, 8, 55, 0),
        Signed: new DateOnly(2026, 11, 14),
        Adviser: PriyaShah,
        Life: new LifeInsured("Ryan Walsh", "Male", new DateOnly(1988, 7, 30), 38, "QLD",
            "Electrician (sole trader)", "Residential and light commercial electrical work; ladders and roof spaces; 10 years self-employed",
            "Self-employed (sole trader)", 118_000m, 104_000m, "Net business income FY2025-26 (tax return)", 180, 86,
            "Smoker (vapes nicotine daily since 2024)", true, 10,
            "Amateur motocross racing — about 8 club events a year", "None planned"),
        PolicyOwner: "Ryan Walsh (self-owned)",
        ScvId: "SCV-1052708",
        MdmMatch: "Matched SCV-1052708 (former policyholder — CL-3388120 lapsed in 2021; no cover in force)",
        Business: null,
        Covers:
        [
            new("Life", 800_000m, "Stepped premiums", "Self-owned"),
            new("TPD (own occupation, linked to life)", 800_000m, "Stepped premiums", "Self-owned"),
            new("Income protection", 9_000m, "30-day waiting period, benefit to age 65", "Self-owned"),
        ],
        Disclosures:
        [
            new("Back or neck", "Have you ever had back or neck pain, injury or condition?", "Yes",
                "L4/L5 disc bulge after lifting at work, Mar 2024; 8 physiotherapy sessions; 2 weeks off work; no symptoms since Jun 2024"),
            new("Smoking", "In the last 12 months, have you smoked or vaped tobacco or nicotine?", "Yes", "Vapes nicotine daily"),
            new("Pursuits", "Do you take part in hazardous pursuits?", "Yes", "Amateur motocross — about 8 club race meetings a year"),
            new("Health", "Any other illness, injury or condition in the last 5 years?", "No", ""),
            NoTests,
        ],
        Impairments:
        [
            new("back-lumbar", "Lumbar disc bulge (recovered)",
                "L4/L5 disc bulge Mar 2024; physiotherapy only; 2 weeks off work; symptom-free since Jun 2024 (29 months)",
                "Application and back questionnaire", new Dictionary<string, double> { ["monthsSymptomFree"] = 29 }),
            new("motor-sport", "Motocross racing (amateur club competition)",
                "About 8 club race meetings a year; club licence; no racing injuries", "Application and pursuits questionnaire",
                new Dictionary<string, double> { ["eventsPerYear"] = 8 }),
            new("smoker", "Nicotine vaping", "Vapes nicotine daily since 2024", "Application",
                new Dictionary<string, double> { ["smoker"] = 1 }),
        ],
        ExistingPolicies:
        [
            new("CL-3388120", "Caldova Life Protection (lapsed)", "Ryan Walsh", "Lapsed 2021 — no cover in force",
                new DateOnly(2017, 5, 2), []),
        ],
        Documents:
        [
            new("DOC-NB004-APP", "Application form", "Paper application form (14 pages) — scanned and extracted", "Mail capture (AI/OCR)",
                "Westgate Advice Group (posted)", new DateOnly(2026, 11, 19),
                [
                    new("Form", "Caldova Life Protection application (paper, v2026.1)"), new("Pages", "14"),
                    new("Signed", "Sat 14 Nov 2026"), new("Duty to take reasonable care", "Acknowledged — initialled on page 3"),
                    new("Fields checked by a person", "Signature date and income protection waiting period (low-confidence handwriting)"),
                ],
                "Paper application captured from the mailroom and extracted; two low-confidence handwritten fields were checked by Nadia.",
                "97% (2 fields checked by Nadia)"),
            new("DOC-NB004-TAX", "Financial evidence", "Tax returns and notices of assessment FY2024-25 and FY2025-26", "Mail capture (AI/OCR)",
                "Ryan Walsh (via adviser)", new DateOnly(2026, 11, 19),
                [
                    new("Net business income FY2025-26", "$118,000"), new("Net business income FY2024-25", "$104,000"),
                    new("Notice of assessment FY2024-25", "Taxable income $101,350"), new("ABN", "Active since 2016"),
                ],
                "Self-employed income has grown; the latest year's net business income is $118,000."),
            new("DOC-NB004-BACK", "Questionnaire", "Back and neck questionnaire", "Mail capture (AI/OCR)",
                "Ryan Walsh", new DateOnly(2026, 11, 19),
                [
                    new("Condition", "L4/L5 disc bulge (lifting injury)"), new("Date", "Mar 2024"),
                    new("Treatment", "8 physiotherapy sessions; no surgery, injections or imaging since"),
                    new("Time off work", "2 weeks"), new("Current symptoms", "None since Jun 2024"), new("Restrictions", "None"),
                ],
                "Single episode of lumbar disc bulge, fully recovered with physiotherapy, symptom-free for 29 months."),
            new("DOC-NB004-PURS", "Questionnaire", "Motor sport questionnaire", "Mail capture (AI/OCR)",
                "Ryan Walsh", new DateOnly(2026, 11, 19),
                [
                    new("Activity", "Motocross — amateur club racing"), new("Events a year", "About 8"),
                    new("Licence", "Club competition licence"), new("Injuries from racing", "None"),
                ],
                "Amateur competitive motocross at club level."),
        ],
        Evidence:
        [
            new("REQ-1", "Financial evidence: last two years' tax returns and notices of assessment", "Self-employed, income protection",
                "Ryan Walsh (via adviser)", new DateOnly(2026, 11, 19), new DateOnly(2026, 11, 19), "DOC-NB004-TAX", []),
            new("REQ-2", "Back and neck questionnaire", "Disclosed back injury", "Ryan Walsh (via adviser)",
                new DateOnly(2026, 11, 19), new DateOnly(2026, 11, 19), "DOC-NB004-BACK", []),
            new("REQ-3", "Motor sport questionnaire", "Disclosed motocross racing", "Ryan Walsh (via adviser)",
                new DateOnly(2026, 11, 19), new DateOnly(2026, 11, 19), "DOC-NB004-PURS", []),
        ],
        Reinsurance: null,
        StandardAnnualPremium: 4_960.00m,
        ProposedAnnualPremium: 5_310.80m,
        NewPolicyNumber: "CL-6104927",
        Story: "Ryan, 38, a self-employed electrician, posts a paper application with his tax returns and questionnaires. Document capture reads all 14 pages; Fiona's agent caps his income protection at 70% of his $118,000 net business income ($6,850 a month, not the $9,000 asked for), Mira's agent applies a lumbar spine exclusion and a motor sport exclusion, and his vaping means smoker rates. Sophie approves a counter-offer that explains every change.",
        Flow: "Mailroom → document capture (AI/OCR) → archive → workflow → financial and medical underwriting → approval → correspondence → CRM",
        Expected: new("Counter-offer — modified terms", "warn",
            "Income protection $6,850 a month (not $9,000), lumbar spine and motor sport exclusions on TPD and income protection, life +$2.00 per mille, smoker rates",
            new DateOnly(2026, 11, 23), SeniorUnderwriter),
        Clarifications: []);

    public static readonly UwCase Emma = new(
        Key: "emma",
        CaseNumber: "UW-20261120-NB005",
        Title: "Postponed — investigation under way",
        ShortTitle: "Postponement",
        Icon: "⏸️",
        Accent: "#ec4899",
        RequestType: "New business",
        Channel: "Adviser portal e-application",
        Lodged: new DateTime(2026, 11, 20, 11, 30, 0),
        Signed: new DateOnly(2026, 11, 20),
        Adviser: PriyaShah,
        Life: new LifeInsured("Emma Lawson", "Female", new DateOnly(1985, 4, 12), 41, "VIC",
            "Marketing manager", "Office-based; manages a team of six", "Salaried",
            145_000m, 139_000m, "Base salary (payslip at claim)", 168, 68, "Non-smoker", false, 5,
            "None", "None planned"),
        PolicyOwner: "Emma Lawson (self-owned, outside super)",
        ScvId: "SCV-1040022",
        MdmMatch: "Matched SCV-1040022 (group life member through Southbank Super)",
        Business: null,
        Covers:
        [
            new("Life", 1_200_000m, "Stepped premiums", "Self-owned"),
            new("TPD (own occupation, linked to life)", 1_200_000m, "Stepped premiums", "Self-owned"),
            new("Trauma", 400_000m, "Stepped premiums", "Self-owned"),
        ],
        Disclosures:
        [
            new("Health", "In the last 5 years, have you had any illness, injury or condition, or seen a specialist?", "No", ""),
            new("Doctor", "Have you seen a doctor in the last 5 years?", "Yes", "Routine check-ups and flu vaccinations"),
            new("Smoking", "In the last 12 months, have you smoked or vaped tobacco or nicotine?", "No", ""),
            new("Family history", "Has a parent or sibling had heart disease, stroke, cancer or diabetes before age 60?", "No", ""),
            NoTests,
        ],
        Impairments:
        [
            new("under-investigation", "Investigation under way (no diagnosis yet)",
                "GP report: finding on examination on 2 Nov 2026, referred for imaging (booked 27 Nov 2026) and a specialist clinic appointment (3 Dec 2026); no diagnosis yet",
                "GP report (Dr Amir Haddad, received Wed 25 Nov 2026)", new Dictionary<string, double> { ["pending"] = 1 }),
        ],
        ExistingPolicies:
        [
            new("GL-SBS-0377129", "Caldova Group Life — Southbank Super (default cover)", "Southbank Super (trustee)", "In force",
                new DateOnly(2012, 9, 1), [new("Life", 150_000m), new("TPD", 150_000m)]),
        ],
        Documents:
        [
            new("DOC-NB005-PATH", "Pathology", "Blood profile — Medilink Pathology", "Pathology provider upload",
                "Medilink Pathology", new DateOnly(2026, 11, 24),
                [new("HbA1c", "5.2%"), new("Total cholesterol", "4.8 mmol/L"), new("Liver and kidney function", "Normal"), new("Full blood count", "Normal")],
                "All results within normal limits."),
            new("DOC-NB005-PMAR", "GP report", "GP report (PMAR) — Dr Amir Haddad, Carlton Medical Centre", "Email capture (AI/OCR)",
                "Dr Amir Haddad, Carlton Medical Centre", new DateOnly(2026, 11, 25),
                [
                    new("Consultations (5 years)", "Routine check-ups 2022–2026; influenza vaccinations"),
                    new("Mon 2 Nov 2026", "Finding on breast examination; referred for diagnostic imaging and a specialist breast clinic"),
                    new("Investigation status", "Imaging booked Fri 27 Nov 2026; clinic appointment Thu 3 Dec 2026"),
                    new("Diagnosis", "Not yet established"),
                    new("GP comment", "Patient understandably anxious; results to follow"),
                ],
                "Routine history, but an investigation was arranged on 2 Nov 2026 and results are not yet available.",
                "95% (dates confirmed by Evan)"),
        ],
        Evidence:
        [
            new("REQ-1", "Blood profile", "Grid: age 41–50, life and TPD $1m–$2m", "Medilink Pathology",
                new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 24), "DOC-NB005-PATH", []),
            new("REQ-2", "GP report (PMAR): full history for the last 5 years", "Grid: trauma $300,000 or more at age 41 or over",
                "Dr Amir Haddad, Carlton Medical Centre", new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 25), "DOC-NB005-PMAR",
                [new(new DateOnly(2026, 11, 25), "Evan's agent", "Business day 3: reminder scheduled; report arrived by email the same afternoon")]),
        ],
        Reinsurance: null,
        StandardAnnualPremium: 3_115.50m,
        ProposedAnnualPremium: 0m,
        NewPolicyNumber: "",
        Story: "Emma, 41, applies for life, TPD and trauma cover with clean answers. Because of her trauma sum insured the grid asks for a GP report, and it shows an investigation arranged on 2 Nov that hasn't produced a diagnosis yet. Evan's agent flags the difference from the application neutrally, Mira's agent recommends postponing rather than declining, and Isla's agent sends a careful postponement within the Life Code's 5 business days, with Emma's group cover in super unaffected.",
        Flow: "Adviser portal → rules engine (refer: evidence) → workflow → GP report by email → document capture (AI/OCR) → medical underwriting → approval → correspondence (postponement) → CRM",
        Expected: new("Postponed — awaiting results", "info",
            "All covers postponed until the investigation results are known; reassessed within 5 business days of receiving them",
            new DateOnly(2026, 11, 26), SeniorUnderwriter),
        Clarifications:
        [
            "The GP report shows investigations arranged on Mon 2 Nov 2026, before the application was signed on Fri 20 Nov 2026, while the application answered 'No' to awaiting tests or investigations. This may have been a misunderstanding (for example, if the referral seemed routine). Please confirm with Emma; the postponement doesn't depend on it.",
        ]);

    public static IReadOnlyList<UwCase> All { get; } = [Josh, Sarah, David, Ryan, Emma];

    public static UwCase? Find(string? caseNumberOrKey) =>
        All.FirstOrDefault(c =>
            string.Equals(c.CaseNumber, caseNumberOrKey?.Trim(), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Key, caseNumberOrKey?.Trim(), StringComparison.OrdinalIgnoreCase));
}
