using System.Text;
using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// Deterministic narratives for each agent on each case, built from the same
/// rules the MCP tools use. The workbench streams these when Foundry isn't
/// configured or can't be reached ("offline"), so every scenario still runs end
/// to end with the right numbers.
/// </summary>
public static class OfflineNarratives
{
    public static string For(string agentKey, UwCase c, CaseState? state = null) => agentKey switch
    {
        "intake" => Intake(c),
        "team-leader" => TeamLeaderPlan(c),
        "evidence" => Evidence(c),
        "medical" => Medical(c),
        "financial" => Financial(c),
        "reinsurance" => Reinsurance(c),
        "decision" => Decision(c),
        "issue" => Issue(c, state),
        "quality" => Quality(c, state),
        _ => $"No offline narrative for '{agentKey}'.",
    };

    public static string Intake(UwCase c)
    {
        var rules = UnderwritingManual.RunRulesEngine(c);
        var sb = new StringBuilder();
        sb.AppendLine("**1. Application received**");
        sb.AppendLine();
        sb.AppendLine($"{c.CaseNumber} · {c.RequestType} · {c.Channel} · lodged {Fmt.Date(c.Lodged)}  ");
        sb.AppendLine($"Life insured: **{c.Life.Name}**, {c.Life.Age}, {c.Life.Occupation.ToLowerInvariant()} ({c.Life.State}) · Owner: {c.PolicyOwner}");
        sb.AppendLine();
        sb.AppendLine("| Cover | Amount | Terms |");
        sb.AppendLine("|---|---|---|");
        foreach (var cv in c.Covers) sb.AppendLine($"| {cv.Cover} | {Fmt.Amount(cv)} | {cv.Terms} |");
        sb.AppendLine();
        sb.AppendLine("**2. In-good-order checklist**");
        sb.AppendLine();
        sb.AppendLine("| Item | Status | Note |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine($"| Declaration signed | ✅ | {Fmt.Date(c.Signed)} |");
        sb.AppendLine($"| Duty to take reasonable care explained and acknowledged | ✅ | {(c.IsPaper ? "Initialled on page 3 of the paper form" : "On screen, before the health questions")} |");
        sb.AppendLine("| Privacy and health-information consent | ✅ | Includes authority to obtain medical reports |");
        sb.AppendLine($"| Adviser registered and authorised | ✅ | {c.Adviser.Name} ({c.Adviser.Id}) |");
        sb.AppendLine("| Premium payment authority | ✅ | Direct debit on file |");
        sb.AppendLine($"| Ownership and nominations | ✅ | {c.PolicyOwner} |");
        sb.AppendLine($"| Replacement of cover | ✅ | {(c.IsIncrease ? "Increase on an existing policy" : "No cover being replaced")} |");
        if (c.IsPaper)
        {
            var form = c.Documents.First(d => d.Type == "Application form");
            sb.AppendLine($"| Paper form extraction | ⚠️→✅ | {form.ExtractionConfidence}; low-confidence handwriting checked by Nadia |");
        }
        sb.AppendLine();
        sb.AppendLine("**3. Customer match and existing cover**");
        sb.AppendLine();
        sb.AppendLine($"{c.MdmMatch}.");
        foreach (var p in c.ExistingPolicies)
            sb.AppendLine($"- {p.PolicyNumber} — {p.Product} ({p.Status}){(p.Covers.Count > 0 ? ": " + string.Join(", ", p.Covers.Select(cv => $"{cv.Cover} {Fmt.Money(cv.Amount)}")) : "")}{(p.AlteredByThisCase ? " — this request increases it" : "")}");
        var life = UnderwritingManual.TotalOnLife(c, "Life");
        var tpd = UnderwritingManual.TotalOnLife(c, "TPD");
        sb.AppendLine($"- Totals on the life after this application: life {Fmt.Money(life)}, TPD {Fmt.Money(tpd)}{(UnderwritingManual.TotalOnLife(c, "Trauma") > 0 ? $", trauma {Fmt.Money(UnderwritingManual.TotalOnLife(c, "Trauma"))}" : "")}.");
        sb.AppendLine();
        sb.AppendLine("**4. Automated underwriting**");
        sb.AppendLine();
        sb.AppendLine($"Result: **{rules.Result}**.");
        if (rules.Stp)
            sb.AppendLine("Every STP mandate check passed: " + string.Join("; ", rules.MandateChecks.Select(m => m.TrimStart('✅', ' '))) + ".");
        else
            foreach (var r in rules.ReferralReasons) sb.AppendLine($"- {r}");
        sb.AppendLine();
        sb.AppendLine("**5. Triage**");
        sb.AppendLine();
        if (rules.Stp)
            sb.AppendLine("Route: **STP** — accept at standard rates and issue now. Priority: standard. Service level: immediate. Specialists: none; Quinn's agent checks the case in the STP sample.");
        else
        {
            var specialists = new List<string> { "Evan (evidence)" };
            if (c.Impairments.Any(i => i.Code is not "smoker")) specialists.Add("Mira (medical)");
            if (c.Covers.Any(cv => cv.IsIncomeProtection || cv.Purpose != "Personal") || c.Life.SelfEmployed) specialists.Add("Fiona (financial and occupation)");
            if (UnderwritingManual.CheckTreaty(c).FacultativeRequired) specialists.Add("Rhys (reinsurance)");
            sb.AppendLine($"Route: **referral**. Priority: {(c.IsIncrease || c.Business is not null ? "high (business cover)" : "standard")}. Service level: decision within 5 business days of the last evidence. Specialists: {string.Join(", ", specialists)}. Workflow case opened.");
        }
        sb.AppendLine();
        sb.AppendLine($"**6. Human approval required** — {(rules.Stp ? "No: the case is inside the STP mandate." : "Yes: any non-standard terms, postponement or decline go to a person with authority.")}");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — In-good-order checklist; Caldova Life — Automated underwriting (STP) mandate; Caldova Life — Evidence requirements grid.*");
        return sb.ToString();
    }

    public static string TeamLeaderPlan(UwCase c)
    {
        var rules = UnderwritingManual.RunRulesEngine(c);
        var plan = WorkbenchPlan.Deterministic(c);
        var sb = new StringBuilder();
        sb.AppendLine("```json");
        sb.AppendLine(System.Text.Json.JsonSerializer.Serialize(new
        {
            route = plan.Route,
            specialists = plan.Specialists,
            priority = plan.Priority,
            approver = plan.Approver,
            reasons = plan.Reasons,
        }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        sb.AppendLine("```");
        sb.AppendLine();
        if (rules.Stp)
            sb.AppendLine($"Clean case inside the STP mandate. Isla's agent issues the policy straight away and Quinn's agent checks it as part of the 1-in-20 STP sample. No specialist time needed — exactly what STP is for.");
        else
        {
            sb.AppendLine($"Plan for {c.Life.Name}: {string.Join(" → ", plan.Specialists.Select(s => s switch { "evidence" => "Evan gets the evidence", "medical" => "Mira rates the medical evidence", "financial" => "Fiona checks income, occupation and business cover", "reinsurance" => "Rhys refers it to Southern Cross Re", _ => s }))} → Sophie's agent consolidates and routes to **{plan.Approver}** → Isla issues → Quinn reviews.");
            if (plan.Specialists.Contains("medical") && plan.Specialists.Contains("financial"))
                sb.AppendLine("Mira and Fiona work in parallel once the evidence is in.");
        }
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Underwriting operating model and guardrails; Caldova Life — Underwriting authority matrix.*");
        return sb.ToString();
    }

    public static string Evidence(UwCase c)
    {
        var sb = new StringBuilder();
        sb.AppendLine("**1. Requirements and why**");
        sb.AppendLine();
        if (c.Evidence.Count == 0)
            sb.AppendLine("None — the grid asks for no evidence at this age and sum insured, and there are no disclosures.");
        else
        {
            sb.AppendLine("| Requirement | Why | Provider |");
            sb.AppendLine("|---|---|---|");
            foreach (var e in c.Evidence) sb.AppendLine($"| {e.Requirement} | {e.Trigger} | {e.Provider} |");
        }
        sb.AppendLine();
        sb.AppendLine("**2. Status and follow-ups**");
        sb.AppendLine();
        foreach (var e in c.Evidence)
        {
            var days = e.Received is { } r ? CaldovaSystems.BusinessDays(e.Ordered, r) : 0;
            sb.AppendLine($"- {e.Id} {e.Requirement.Split(':')[0]}: ordered {Fmt.Short(e.Ordered)}, received {(e.Received is { } rr ? $"{Fmt.Short(rr)} ({days} business day{(days == 1 ? "" : "s")})" : "— outstanding")}" +
                (e.FollowUps.Count > 0 ? "; " + string.Join("; ", e.FollowUps.Select(f => $"{Fmt.Short(f.Date)}: {f.Note}")) : "; no chase needed"));
        }
        sb.AppendLine("- All inside the follow-up standard (provider reminder day 3, adviser day 7, team leader day 14).");
        sb.AppendLine();
        sb.AppendLine("**3. Evidence received**");
        sb.AppendLine();
        foreach (var d in c.Documents)
        {
            sb.AppendLine($"*{d.Title}* — {d.Channel}, {Fmt.Short(d.Received)}, extraction {d.ExtractionConfidence}");
            foreach (var f in d.Fields) sb.AppendLine($"- {f.Key}: {f.Value}");
            sb.AppendLine();
        }
        sb.AppendLine("**4. To clarify**");
        sb.AppendLine();
        if (c.Clarifications.Count == 0) sb.AppendLine("Nothing to clarify — the evidence matches the application.");
        else foreach (var q in c.Clarifications) sb.AppendLine($"- {q}");
        sb.AppendLine();
        sb.AppendLine("**5. Next actions**");
        sb.AppendLine();
        sb.AppendLine(c.Evidence.All(e => e.Received is not null)
            ? "Evidence complete. Over to Mira and Fiona for assessment; decision due within 5 business days."
            : "Keep chasing on the standard cadence.");
        if (c.Clarifications.Count > 0)
            sb.AppendLine($"Portal message to {c.Adviser.Name} asking her to confirm the point above with the client — worded neutrally, without health detail.");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Evidence requirements grid; Caldova Life — Requirements follow-up standards.*");
        return sb.ToString();
    }

    public static string Medical(UwCase c)
    {
        var m = UnderwritingManual.RateImpairments(c);
        var sb = new StringBuilder();
        sb.AppendLine("**1. Medical facts**");
        sb.AppendLine();
        if (m.Impairments.Count == 0) sb.AppendLine("No health disclosures and no medical evidence needing a rating.");
        foreach (var i in m.Impairments) sb.AppendLine($"- {i.Impairment}: {i.Facts} *({c.Impairments.First(x => x.Code == i.Code).Source})*");
        sb.AppendLine();
        sb.AppendLine("**2. Impairment assessment**");
        sb.AppendLine();
        sb.AppendLine("| Impairment | Manual band | Life | TPD | Trauma | IP |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var i in m.Impairments)
            sb.AppendLine($"| {i.Impairment} | {i.ManualBand.Split(':')[0]} | {Get(i, "Life")} | {Get(i, "TPD")} | {Get(i, "Trauma")} | {Get(i, "IP")} |");
        sb.AppendLine();
        sb.AppendLine("**3. Proposed medical terms**");
        sb.AppendLine();
        foreach (var b in m.Benefits.Where(b => UnderwritingManual.Requested(c, b.Benefit) > 0))
            sb.AppendLine($"- {UnderwritingManual.Label(b.Benefit)}: **{CaseBrief.Describe(b)}**");
        sb.AppendLine($"- Rate basis: {m.RateBasis.ToLowerInvariant()}.");
        foreach (var e in m.Benefits.SelectMany(b => b.Exclusions).Distinct())
            sb.AppendLine($"- Exclusion wording — {e}.");
        sb.AppendLine();
        sb.AppendLine("**4. Review options**");
        sb.AppendLine();
        if (m.ReviewOptions.Count == 0) sb.AppendLine("Not applicable — standard terms.");
        foreach (var r in m.ReviewOptions) sb.AppendLine($"- {r}.");
        sb.AppendLine();
        sb.AppendLine("**5. For the senior underwriter**");
        sb.AppendLine();
        if (m.Postpone)
            sb.AppendLine("Postpone rather than decline: there's no diagnosis yet, and we'll reassess as soon as results arrive. Keep medical detail out of the adviser's letter; offer to explain through the GP.");
        else if (m.Impairments.Any(i => i.Code is "hypertension" or "bmi"))
            sb.AppendLine("Ratings are additive under the manual. Control is good on one agent with no end-organ damage, so no case for a CMO referral; the review clause gives Sarah a clear path to standard rates.");
        else if (m.Impairments.Any(i => i.Code == "back-lumbar"))
            sb.AppendLine("Exclusions rather than loadings keep cover meaningful for an electrician; wording kept to the lumbar spine only. Smoker rates are a rate basis, not a loading.");
        else
            sb.AppendLine("Nothing that needs judgement — medical evidence is standard.");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Medical underwriting manual (summary); Caldova Life — Lifestyle, pursuits and smoking guide.*");
        return sb.ToString();

        static string Get(ImpairmentRating i, string b) => i.ByBenefit.TryGetValue(b, out var v) ? v : "—";
    }

    public static string Financial(UwCase c)
    {
        var f = UnderwritingManual.CheckFinancials(c);
        var sb = new StringBuilder();
        sb.AppendLine("**1. Occupation**");
        sb.AppendLine();
        sb.AppendLine($"{c.Life.Occupation} ({c.Life.Duties}) → **class {f.Occupation.Code}**, {f.Occupation.Description.ToLowerInvariant()}. Allows: {f.Occupation.Allows}.");
        sb.AppendLine();
        sb.AppendLine("**2. Financial justification**");
        sb.AppendLine();
        sb.AppendLine("| Cover | Requested | Limit | Basis | Result |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var l in f.Lines)
            sb.AppendLine($"| {l.Cover} | {Fmt.Amount(l.Cover, l.Requested)} | {Fmt.Amount(l.Cover, l.Limit)} | {l.Basis} | {l.Result} |");
        sb.AppendLine();
        sb.AppendLine("**3. Income protection**");
        sb.AppendLine();
        sb.AppendLine(f.IncomeProtectionNote);
        if (c.Life.SelfEmployed)
            sb.AppendLine($"Income verified from the tax returns: {Fmt.Money(c.Life.AnnualIncome)} (FY2025-26), up from {Fmt.Money(c.Life.PriorYearIncome ?? 0)} — the latest year is used because income rose.");
        sb.AppendLine();
        sb.AppendLine("**4. Business cover**");
        sb.AppendLine();
        sb.AppendLine(f.BusinessNote);
        sb.AppendLine();
        sb.AppendLine("**5. Pursuits, residency and travel**");
        sb.AppendLine();
        sb.AppendLine(f.PursuitsNote);
        sb.AppendLine();
        sb.AppendLine("**6. Proposed financial terms**");
        sb.AppendLine();
        if (f.Adjustments.Count == 0) sb.AppendLine("All sums insured justified — no financial changes.");
        foreach (var a in f.Adjustments) sb.AppendLine($"- {a}.");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Financial underwriting guide; Caldova Life — Occupation classes; Rule — APRA income protection sustainability measures.*");
        return sb.ToString();
    }

    public static string Reinsurance(UwCase c)
    {
        var t = UnderwritingManual.CheckTreaty(c);
        var sb = new StringBuilder();
        sb.AppendLine("**1. Sums insured on the life**");
        sb.AppendLine();
        sb.AppendLine("| Benefit | Existing (unchanged) | Applying for | Total |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var l in t.Lines)
            sb.AppendLine($"| {UnderwritingManual.Label(l.Benefit)} | {Fmt.Money(l.Existing)} | {Fmt.Money(l.Requested)} | **{Fmt.Money(l.Total)}** |");
        sb.AppendLine();
        sb.AppendLine("**2. Treaty check**");
        sb.AppendLine();
        foreach (var l in t.Lines)
            sb.AppendLine($"- {UnderwritingManual.Label(l.Benefit)}: retention {Fmt.Money(l.Retention)}, ceded {Fmt.Money(l.Ceded)}, automatic limit {Fmt.Money(l.AutomaticLimit)} → {(l.Inside ? "inside ✅" : "**outside** ⚠️")}");
        sb.AppendLine();
        sb.AppendLine("**3. Facultative referral**");
        sb.AppendLine();
        if (!t.FacultativeRequired)
            sb.AppendLine("Not needed — inside the Southern Cross Re treaty.");
        else
        {
            sb.AppendLine("Pack sent through the reinsurer portal: sums insured and purpose (buy-sell revalued to $14.0m; key person 5 × package), evidence held (examination, blood profile and resting ECG all normal; cholesterol controlled on treatment), valuation and financial statements, and Caldova Life's proposed terms (standard). No personal detail beyond what the reinsurer needs.");
            sb.AppendLine("Reasons: " + string.Join("; ", t.Reasons) + ".");
        }
        sb.AppendLine();
        sb.AppendLine("**4. Reinsurer response**");
        sb.AppendLine();
        sb.AppendLine(t.FacultativeRequired && c.Reinsurance is { } r
            ? $"{r.Reference}: **{r.Decision}** by {r.Underwriter} on {Fmt.Date(r.Responded)} ({CaldovaSystems.BusinessDays(r.Submitted, r.Responded)} business days). {r.Conditions}."
            : "Not applicable.");
        sb.AppendLine();
        sb.AppendLine("**5. Effect on the decision**");
        sb.AppendLine();
        sb.AppendLine(t.FacultativeRequired
            ? "Standard terms can go ahead. Because the case is facultative, the Chief Underwriter co-signs (authority matrix)."
            : "None — Caldova Life can decide under the treaty.");
        sb.AppendLine();
        sb.AppendLine("*Sources: Southern Cross Re — Treaty summary; Caldova Life — Underwriting authority matrix.*");
        return sb.ToString();
    }

    public static string Decision(UwCase c)
    {
        var r = UnderwritingManual.Recommend(c);
        var sb = new StringBuilder();
        sb.AppendLine($"**1. Recommended decision — {r.Outcome}**");
        sb.AppendLine();
        sb.AppendLine("| Cover | Applied for | Offered | Terms |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var cv in r.Covers)
            sb.AppendLine($"| {cv.Cover} | {Fmt.Amount(cv.Cover, cv.Requested)} | {(cv.Postponed ? "—" : Fmt.Amount(cv.Cover, cv.Approved))} | {cv.Terms}{(cv.Postponed ? "" : $" · {cv.RateBasis.ToLowerInvariant()}")} |");
        sb.AppendLine();
        if (!r.Postponed)
            sb.AppendLine($"Premium effect: {Fmt.Money2(r.StandardPremium)} at standard → **{Fmt.Money2(r.ProposedPremium)}** a year (illustrative, stepped).");
        sb.AppendLine();
        sb.AppendLine("**2. Reasons for the file**");
        sb.AppendLine();
        foreach (var x in r.ReasonsForFile) sb.AppendLine($"- {x}");
        sb.AppendLine();
        sb.AppendLine("**3. Reasons in plain English**");
        sb.AppendLine();
        foreach (var x in r.ReasonsPlain) sb.AppendLine($"- {x}");
        if (!r.Stp)
            sb.AppendLine("- You can ask us to review the decision, give us more information, or ask for the information we relied on (within 10 business days, to you or your doctor). If you're unhappy, you can complain to us and then to AFCA.");
        sb.AppendLine();
        sb.AppendLine("**4. Authority and approver**");
        sb.AppendLine();
        sb.AppendLine($"{r.Authority.RequiredLevel} → **{r.Authority.Approver}**. {r.Authority.Reason}.");
        sb.AppendLine();
        sb.AppendLine("**5. Conditions and review dates**");
        sb.AppendLine();
        if (r.ReviewOptions.Count == 0) sb.AppendLine("None.");
        foreach (var x in r.ReviewOptions) sb.AppendLine($"- {x}.");
        if (r.RequiresClientAcceptance) sb.AppendLine("- Counter-offer: the client must accept the terms; offer open 30 days.");
        if (r.Postponed) sb.AppendLine("- Postponement letter within 5 business days of the decision (Life Code).");
        sb.AppendLine();
        sb.AppendLine("Guardrails checked: no genetic test results requested or used; every factor is in the manual; health detail kept out of adviser messages.");
        sb.AppendLine();
        sb.AppendLine($"**6. Human approval required** — {(r.Stp ? "No: inside the STP mandate." : $"Yes, by {r.Authority.Approver}. Nothing is issued until they approve.")}");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Underwriting authority matrix; Caldova Life — Decision letters and the Life Code; Rule — Life Insurance Code of Practice: applications and underwriting.*");
        return sb.ToString();
    }

    public static string Issue(UwCase c, CaseState? state)
    {
        var r = UnderwritingManual.Recommend(c);
        var sb = new StringBuilder();
        sb.AppendLine("**1. Approval check**");
        sb.AppendLine();
        sb.AppendLine(r.Stp
            ? "Inside the STP mandate — accepted by the rules engine at standard rates."
            : state?.Approval is { } a
                ? $"Approved by **{a.Approver}** in the workbench{(string.IsNullOrWhiteSpace(a.Note) ? "" : $" — \"{a.Note}\"")}."
                : $"Waiting for {r.Authority.Approver}. Nothing issued.");
        sb.AppendLine();
        sb.AppendLine("**2. Policy administration**");
        sb.AppendLine();
        sb.AppendLine(state?.Issue is { } i ? $"{i.Summary}. Effective {Fmt.Date(i.Effective)}." : "Not actioned.");
        sb.AppendLine();
        sb.AppendLine("**3. Letters**");
        sb.AppendLine();
        if (state is null || state.Letters.Count == 0) sb.AppendLine("None yet.");
        else foreach (var l in state.Letters) sb.AppendLine($"- [{l.Title}]({l.Url}) → {l.Recipient}");
        sb.AppendLine();
        sb.AppendLine("**4. Message to the adviser**");
        sb.AppendLine();
        sb.AppendLine(AdviserMessage(c, r));
        sb.AppendLine();
        sb.AppendLine("**5. Next steps and dates**");
        sb.AppendLine();
        if (r.Postponed)
            sb.AppendLine("- Postponement letter sent within the Life Code's 5 business days. Application held open 90 days; reassess within 5 business days of the results.");
        else if (r.RequiresClientAcceptance)
            sb.AppendLine("- Counter-offer open for 30 days. When the client accepts through the adviser, the policy issues and cooling-off (14 days) starts.");
        else
            sb.AppendLine("- Cooling-off: 14 days, from the earlier of the client receiving confirmation and the end of the fifth business day after issue (Corporations Act s1019B).");
        sb.AppendLine($"- Commission: {c.Adviser.CommissionBasis}.");
        sb.AppendLine("- CRM updated and event published for downstream systems.");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Decision letters and the Life Code; Rule — Life Insurance Framework commission caps and clawback.*");
        return sb.ToString();
    }

    public static string AdviserMessage(UwCase c, Recommendation r)
    {
        var first = c.Adviser.Name.Split(' ')[0];
        var client = c.Life.Name.Split(' ')[0];
        if (r.Postponed)
            return $"\"Hi {first}, we've had to postpone {client}'s application because her GP report shows tests still under way — it isn't a decline. We'll reassess within 5 business days of the results. The letter keeps medical detail out; we're happy to explain through her GP. Could you also check one point with {client} about the 'awaiting tests' question? There's no suggestion of anything deliberate. Her group cover in super is unaffected.\"";
        if (r.RequiresClientAcceptance)
            return $"\"Hi {first}, we can offer {client} cover with some changes — the letter sets out each term, the reasons in plain English and when they can be reviewed. The offer is open for 30 days; once {client} accepts, we'll issue straight away.\"";
        if (c.IsIncrease)
            return $"\"Hi {first}, good news — {client}'s increase is accepted at standard rates after our reinsurer agreed, and the key person policy is issued to {c.Business?.Company}. Schedules are in the portal.\"";
        return $"\"Hi {first}, {client}'s cover is accepted at standard rates and the policy is issued — schedule and welcome pack are in the portal.\"";
    }

    public static string Quality(UwCase c, CaseState? state)
    {
        var r = UnderwritingManual.Recommend(c);
        var rows = new List<(string Check, string Result, string Evidence)>
        {
            ("In good order", "✅", "Declaration, duty to take reasonable care and consents on file"),
            ("Evidence matched grid and disclosures", "✅", c.Evidence.Count == 0 ? "None required" : $"{c.Evidence.Count} requirements, all received"),
            ("Follow-ups on standard", "✅", c.Evidence.Any(e => e.FollowUps.Count > 0) ? "Reminder at business day 3 recorded" : "No chase needed"),
            ("Manual applied consistently", "✅", r.Stp ? "STP mandate checks all passed" : "Ratings match the manual bands; loadings add up"),
            ("Authority respected", "✅", $"{r.Authority.RequiredLevel}: {r.Authority.Approver}"),
            ("Approved before issue", state?.Approval is not null || r.Stp ? "✅" : "❌", r.Stp ? "STP mandate" : state?.Approval is { } a ? $"Approved by {a.Approver} before policy admin was updated" : "No approval recorded"),
            ("Genetic information", "✅", "Not requested or used"),
            ("Anti-discrimination", "✅", "Every factor supported by the manual (actuarial and statistical data)"),
            ("Privacy", "✅", "Letters and adviser messages carry no unnecessary health detail"),
            ("Life Code", "✅", r.Postponed ? "Postponement communicated within 5 business days with reasons, access to information and complaints" : r.RequiresClientAcceptance ? "Reasons, review options, access to information and complaints in the letter" : "Acceptance letter with cooling-off"),
            ("Reinsurance treaty", "✅", UnderwritingManual.CheckTreaty(c).FacultativeRequired ? $"Facultative {c.Reinsurance?.Reference} accepted; Chief Underwriter co-signed" : "Inside the treaty"),
            ("Audit trail", "✅", "Every agent step and system action recorded"),
        };
        var findings = new List<string>();
        if (c.Clarifications.Count > 0)
            rows.Insert(2, ("Inconsistency handled neutrally", "⚠️", "Clarification sent to the adviser; decision doesn't depend on it"));
        if (c.Clarifications.Count > 0)
            findings.Add("Follow up the adviser's answer on the 'awaiting tests' question before reassessment (Evan, within 5 business days). Not a misrepresentation finding.");
        if (c.IsPaper)
            findings.Add("Two low-confidence handwritten fields were checked by a person — feed the examples to document capture retraining (Nadia).");
        var score = rows.Count(x => x.Result == "❌") > 0 ? 70 : findings.Count > 0 ? 94 : 100;

        var sb = new StringBuilder();
        sb.AppendLine("**1. QA scorecard**");
        sb.AppendLine();
        sb.AppendLine("| Check | Result | Evidence |");
        sb.AppendLine("|---|---|---|");
        foreach (var row in rows) sb.AppendLine($"| {row.Check} | {row.Result} | {row.Evidence} |");
        sb.AppendLine();
        sb.AppendLine($"**2. Score** — **{score}/100 · {(score >= 90 ? "Meets" : score >= 75 ? "Minor findings" : "Major findings")}**{(r.Stp ? " (STP sample, 1 in 20)" : "")}");
        sb.AppendLine();
        sb.AppendLine("**3. Findings**");
        sb.AppendLine();
        if (findings.Count == 0) sb.AppendLine("None.");
        foreach (var f in findings) sb.AppendLine($"- {f}");
        sb.AppendLine();
        sb.AppendLine("**4. Coaching notes**");
        sb.AppendLine();
        sb.AppendLine(r.Stp
            ? "- Clean STP case, issued in minutes with nobody touching it. Keep sampling 1 in 20."
            : r.Postponed
                ? "- Good example of postponing rather than declining, and of raising an inconsistency without accusation. Use it in team training."
                : "- Reasons are specific and plain; review options give the client a path back to standard. Good use of the authority matrix.");
        sb.AppendLine();
        sb.AppendLine("*Sources: Caldova Life — Underwriting quality assurance framework; Rule — Genetic testing protections in life insurance; Rule — Anti-discrimination law in underwriting; Rule — Privacy of health information.*");
        return sb.ToString();
    }
}
