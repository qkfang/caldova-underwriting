using System.Globalization;
using System.Text.RegularExpressions;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// Guardrails on agent output. AI never decides eligibility or produces a
/// figure: every dollar amount an agent writes must be one the rules engine or
/// the records produced, every rule it cites must exist, and it may cite only
/// screened pages (never the withheld one). Anything else is replaced with the
/// engine's own wording and the correction is stored with the recommendation.
/// </summary>
public static class DeskGuard
{
    private static readonly Regex Money = new(@"\$\s?(\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)\s?(m|k|million|thousand)?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Multiple = new(@"\b(\d{1,2})\s?[×x]\s?(?:income|her income|your income)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Dollar amounts the engine and the records can produce for this case.</summary>
    public static IReadOnlyList<decimal> AllowedAmounts(DeskState s)
    {
        var set = new HashSet<decimal>
        {
            DeskSeed.Aisha.Income, DeskSeed.Group.DeathTpd, DeskSeed.Group.DeathTpd / 2, DeskSeed.Application.Life,
            DeskRules.GioCap, DeskRules.GioCap + 100_000m, 100_000m,
            DeskSeed.TreatyNorthvale.AutoLimit, DeskSeed.TreatyNorthvale.Retention, DeskSeed.TreatyCaldova.AutoLimit, DeskSeed.TreatyCaldova.Retention,
        };
        foreach (var b in DeskSeed.Policy.Benefits.Concat(s.CurrentPolicy.Benefits)) set.Add(b.SumInsured);
        foreach (var w in new[] { new WhatIf(), new WhatIf(CountPending: false), new WhatIf(GroupAt50: true), new WhatIf(Increase: DeskRules.GioCap + 100_000m) })
        {
            var g = DeskRules.EvaluateGuidelines(w, s);
            set.Add(g.Exposure.Total);
            set.Add(g.Limit);
            set.Add(g.Over);
            set.Add(g.Exposure.NorthvaleTotal);
        }
        foreach (var m in DeskRules.FinNorthvaleLive.Bands.Concat(DeskRules.FinCaldova.Bands).Concat(DeskRules.IntendedDraft.Bands))
            set.Add(m.Multiple * DeskSeed.Aisha.Income);
        set.Add(DeskRules.EvaluateGuidelines(new WhatIf(), s).Exposure.Total - DeskSeed.Application.Life);
        // $0 is a real engine figure too (nothing above the cap to underwrite).
        set.Add(0m);
        return set.Where(v => v >= 0).ToList();
    }

    public static IReadOnlyList<int> AllowedMultiples() =>
        DeskRules.FinNorthvaleLive.Bands.Concat(DeskRules.FinCaldova.Bands).Concat(DeskRules.IntendedDraft.Bands).Select(b => b.Multiple).Distinct().ToList();

    /// <summary>Figures in the text that aren't engine or record figures.</summary>
    public static List<string> UnknownFigures(string? text, IReadOnlyList<decimal> allowed)
    {
        var bad = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return bad;
        foreach (Match m in Money.Matches(text))
        {
            if (!decimal.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var v)) continue;
            var unit = m.Groups[2].Value.ToLowerInvariant();
            var decimals = m.Groups[1].Value.Contains('.') ? m.Groups[1].Value.Split('.')[1].Length : 0;
            bool ok = unit switch
            {
                "m" or "million" => allowed.Any(a => Math.Round(a / 1_000_000m, decimals, MidpointRounding.AwayFromZero) == v),
                "k" or "thousand" => allowed.Any(a => Math.Round(a / 1_000m, decimals, MidpointRounding.AwayFromZero) == v),
                _ => allowed.Contains(v),
            };
            if (!ok) bad.Add(m.Value.Trim());
        }
        var multiples = AllowedMultiples();
        foreach (Match m in Multiple.Matches(text))
            if (int.TryParse(m.Groups[1].Value, out var x) && !multiples.Contains(x)) bad.Add(m.Value.Trim());
        return bad;
    }

    /// <summary>Returns the agent's text if its figures check out, otherwise the engine's wording (and records why).</summary>
    public static string Check(string? text, string fallback, string field, IReadOnlyList<decimal> allowed, List<string> notes)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var bad = UnknownFigures(text, allowed);
        if (bad.Count == 0) return Tidy(text);
        notes.Add($"{field}: replaced — the agent wrote {string.Join(", ", bad)}, which isn't a figure from the rules engine or the records.");
        return fallback;
    }

    private static readonly Regex TrailingSources = new(@"\s*\(?\b(?:Cites?|Sources?)\s*:\s*[^\n]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Removes a "Cite: …" or "Sources: …" tail: sources belong in the cites, not the sentence.</summary>
    public static string Tidy(string text)
    {
        var t = TrailingSources.Replace(text.Trim(), "").Trim();
        return t.Length == 0 ? text.Trim() : t;
    }

    private static readonly string[] DocumentCites =
    [
        "gp p.1", "gp p.2", "gp p.1–2", "gp p.1-2", "gp", "gp report", "gp report p.1", "gp report p.2", "physio", "physio p.1", "physio discharge", "physio discharge p.1",
        "claim", "claim summary", "2019 claim summary", "specialist", "specialist p.1", "specialist letter", "specialist letter p.1", "alteration form", "alteration form p.1",
        "alteration form p.2", "contract of sale", "contract of sale p.1", "rules", "rules engine", "policy schedule", "manual",
    ];

    /// <summary>The knowledge base's document titles (ai-search/uw_knowledge): agents may cite these exactly.</summary>
    private static readonly HashSet<string> GuideTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Caldova Group — Disclosure records and the duty that applied",
        "Caldova Group — Financial guidelines by book (FIN-NV, FIN-CL, EXP-01)",
        "Caldova Group — Genetic screen and redaction",
        "Caldova Group — Musculoskeletal and build rules by book",
        "Caldova Group — Reinsurance treaties by book",
        "Caldova Group — Rules as data: versions, tests, simulation and approval",
        "Caldova Group — Underwriting desk for two books",
        "Caldova Life — Automated underwriting (STP) mandate",
        "Caldova Life — Decision letters and the Life Code",
        "Caldova Life — Evidence requirements grid",
        "Caldova Life — Financial underwriting guide",
        "Caldova Life — In-good-order checklist",
        "Caldova Life — Lifestyle, pursuits and smoking guide",
        "Caldova Life — Medical underwriting manual (summary)",
        "Caldova Life — Occupation classes",
        "Caldova Life — Requirements follow-up standards",
        "Caldova Life — Underwriting authority matrix",
        "Caldova Life — Underwriting operating model and guardrails",
        "Caldova Life — Underwriting quality assurance framework",
        "Caldova Life — Underwriting systems landscape",
        "Case file — UW-2026-10277 (Aisha Khan)",
        "Northvale Life — Guaranteed insurability option (NV-GIO-2012)",
        "Rule — Anti-discrimination law in underwriting",
        "Rule — APRA income protection sustainability measures",
        "Rule — Duty to take reasonable care (Insurance Contracts Act)",
        "Rule — Genetic testing protections in life insurance",
        "Rule — Life Insurance Code of Practice: applications and underwriting",
        "Rule — Life Insurance Framework commission caps and clawback",
        "Rule — Privacy of health information",
        "Southern Cross Re — Treaty summary",
    };

    /// <summary>A citation the desk can resolve: a screened document page, a record or a rule. Never the withheld page.</summary>
    public static bool KnownCite(string? cite) => Resolve(cite) is not null;

    private static readonly Regex RecordId = new(@"^(UW-\d{4}-\d{4,5}|NV-LT-2012-118843|CL-NB-88120|SC-2019-00417|GRP-KS-30718|AUD-7731|NV-VAR-\d{4}-\d{4})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DocumentId = new(@"^(DOC-[A-Z]+)\b(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PageRef = new(@"p\.?\s?(\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// The citation as the desk shows it, or null if it can't be resolved (or
    /// points at the withheld page). Agents sometimes cite a record or document
    /// id with a word after it, a rule set with its version, or the tool call
    /// that produced a fact; those resolve to the record, page, rule or tool.
    /// </summary>
    public static string? Resolve(string? cite)
    {
        if (string.IsNullOrWhiteSpace(cite)) return null;
        var raw = cite.Trim().Trim('[', ']', '(', ')', '"', '“', '”').Trim();
        if (GuideTitles.Contains(raw)) return raw;
        var c = raw.ToLowerInvariant().Replace("page ", "p.").Replace("p. ", "p.");
        if ((c.Contains("specialist") || c.Contains("doc-spec") || c.Contains("specialist.pdf")) && c.Contains("p.2")) return null;
        if (DocumentCites.Contains(c)) return raw;

        // A tool call cited as the source of a fact.
        if (c.StartsWith("dataverse_searchdecisions", StringComparison.Ordinal) || c.Contains("similar decision")) return "similar decisions";
        if (c.StartsWith("screen_genetic", StringComparison.Ordinal) || c.Contains("genetic screen")) return "genetic screen";
        if (c.StartsWith("rules_evaluate", StringComparison.Ordinal) || c.Contains("rule engine") || c.Contains("rules engine")) return "rules engine";
        if (c.StartsWith("manual_lookup", StringComparison.Ordinal)) return DeskRules.Lookup(raw["manual_lookup".Length..].Trim()) is { } r ? r.Id : "manual";
        if (c.StartsWith("dataverse_query", StringComparison.Ordinal) || c.StartsWith("dataverse_search", StringComparison.Ordinal))
            return c.Contains("claim") ? "claim" : c.Contains("application") ? DeskSeed.ApplicationNumber : c.Contains("group") ? DeskSeed.Group.Id : "records";
        if (c.StartsWith("documents_", StringComparison.Ordinal) || c.EndsWith(".pdf", StringComparison.Ordinal))
        {
            var doc = DeskSeed.Documents.FirstOrDefault(d => c.Contains(d.FileName, StringComparison.OrdinalIgnoreCase) || c.Contains(d.Id, StringComparison.OrdinalIgnoreCase));
            return doc is null ? "documents" : WithPage(doc, c);
        }

        // A document id, with or without a page ("DOC-GP p.1", "DOC-SPEC screen").
        if (DocumentId.Match(raw) is { Success: true } dm)
        {
            var doc = DeskSeed.Documents.FirstOrDefault(d => d.Id.Equals(dm.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
            if (doc is null) return null;
            return dm.Groups[2].Value.Contains("screen", StringComparison.OrdinalIgnoreCase) ? "genetic screen" : WithPage(doc, c);
        }

        // A record id, possibly followed by a word ("SC-2019-00417 claim").
        if (RecordId.Match(raw) is { Success: true } rm) return rm.Groups[1].Value.ToUpperInvariant();

        // A rule, rule range or rule set, possibly with its version ("NV-GIO-2012 v4.1").
        var stripped = Regex.Replace(raw, @"[\s,·]*\(?v\d+(\.\d+)?\)?$", "", RegexOptions.IgnoreCase).Trim();
        return DeskRules.IsKnownRule(stripped) ? raw : null;
    }

    private static string WithPage(DeskDocument doc, string lowerCite)
    {
        var page = PageRef.Match(lowerCite);
        var name = doc.Id switch { "DOC-GP" => "GP", "DOC-PHYSIO" => "physio", "DOC-SPEC" => "specialist", _ => doc.ShortName };
        return page.Success && int.TryParse(page.Groups[1].Value, out var n) && n <= doc.Pages.Count ? $"{name} p.{n}" : name;
    }

    /// <summary>Keeps the citations the desk can resolve (as it shows them); records any it drops.</summary>
    public static List<string> Cites(IEnumerable<string>? cites, string field, List<string> notes)
    {
        var kept = new List<string>();
        foreach (var c in cites ?? [])
        {
            if (string.IsNullOrWhiteSpace(c)) continue;
            if (Resolve(c) is { } shown)
            {
                if (!kept.Contains(shown, StringComparer.OrdinalIgnoreCase)) kept.Add(shown);
            }
            else notes.Add($"{field}: dropped the citation \"{c}\" — it isn't a screened page, a record or a rule on this case.");
        }
        return kept;
    }
}

/// <summary>
/// Deterministic agent results for offline runs, built from the same records
/// and rules engine the live agents use through their MCP tools. They're also
/// the guardrail fallback when a live result fails a check.
/// </summary>
public static class DeskOffline
{
    public static ScreenPayload Screen(DeskState s)
    {
        var docs = DeskSeed.Documents.Select(d =>
        {
            var r = s.Redactions().Where(x => x.DocumentId == d.Id).ToList();
            return new ScreenedDoc(d.Id, d.Title, r.Sum(x => x.Passages), r.Select(x => x.Page).ToList(), r.FirstOrDefault()?.Category ?? "clear");
        }).ToList();
        return new ScreenPayload(Banner(s), docs);
    }

    public static string Banner(DeskState s)
    {
        var r = s.Redactions();
        if (r.Count == 0) return "Every document was screened for genetic test content before review: nothing to withhold.";
        var first = r[0];
        var doc = DeskSeed.Document(first.DocumentId);
        var n = r.Sum(x => x.Passages);
        return $"{n} passage{(n == 1 ? "" : "s")} withheld: {first.Category} ({doc.ShortName.ToLowerInvariant()}, p.{first.Page}). Removed from the working copy before any person or AI read it. Original kept in the secured store · Audit {first.AuditId}.";
    }

    public static IntakePayload Intake() =>
        new(DeskSeed.RequestLines.Select(l => new IntakeItem(l.N, l.Title, l.Kind, l.Basis, l.RuleSet)).ToList(),
            "One request, three decisions with different rules: the increase is a contractual right under the insurability option; the exclusion and loading reviews are underwriting judgements on evidence.");

    public static LinkPayload Link(DeskState s)
    {
        var g = DeskRules.EvaluateGuidelines(new WhatIf(), s);
        var days = DeskSeed.Received.DayNumber - DeskSeed.ApplicationLodged.DayNumber;
        var screened = s.Redactions().Count > 0;
        var needToKnow = new List<TaggedLine>
        {
            new("**Two requests for more cover in one week**, across both books: this alteration and a new Caldova Life application.", DeskSeed.ApplicationNumber),
            new(g.Over > 0
                ? $"Together they take life cover on Aisha to **{DeskFmt.Compact(g.Exposure.Total)}**, above the financial guideline for her income."
                : $"Together they take life cover on Aisha to **{DeskFmt.Compact(g.Exposure.Total)}**, within the financial guideline for her income.", "rules"),
            new("Both line up with her home purchase. **No sign of a disclosure issue.** Treat it as a coordination question.", null),
            new(screened
                ? "One document contained content that **had to be screened** before review: the genetic screen withheld it."
                : "One document contains content that **must be screened** before review.", "specialist"),
        };
        return new LinkPayload(
            needToKnow,
            $"A new Caldova Life application for Aisha was lodged {Words(days)} days before this request, by a different adviser. Both requests follow her home purchase on {DeskFmt.Short(DeskSeed.HomeSettled)}.",
            "decide this case on its own rules, and share the exposure with the Caldova Life underwriter so the new application is assessed with the full picture.",
            [
                $"Total life cover on her life would be {DeskFmt.Compact(g.Exposure.Total)} against the Northvale guideline of {DeskFmt.Compact(g.Limit)} ({g.Multiple} × income).",
                "The new application is discretionary and not yet decided, and its underwriter can't see the Northvale book.",
                "A different adviser lodged it, so neither adviser may know about the other request.",
            ],
            [
                "The insurability increase is a contractual right: the exposure doesn't change whether it must be granted.",
                "The 2019 claim is closed and summary-only; it doesn't block the option.",
                "Her husband's records are restricted and play no part here.",
            ],
            ExposureNote(s));
    }

    public static string ExposureNote(DeskState s)
    {
        var g = DeskRules.EvaluateGuidelines(new WhatIf(), s);
        return $"Exposure note for {DeskSeed.ApplicationNumber} (Caldova Life). Aisha Khan also holds Northvale Life policy {DeskSeed.PolicyNumber} with life cover of {DeskFmt.Money(DeskSeed.Policy.Benefits[0].SumInsured)}, " +
               $"and has asked for a {DeskFmt.Money(DeskRules.GioCap)} increase under its guaranteed insurability option (a contractual right; home purchase settled {DeskFmt.Date(DeskSeed.HomeSettled)}) on {DeskSeed.CaseNumber}. " +
               $"She also has default group cover of {DeskFmt.Money(DeskSeed.Group.DeathTpd)} through {DeskSeed.Group.Fund}. With your application, total life cover on her life would be {DeskFmt.Money(g.Exposure.Total)}, " +
               $"against the Northvale financial guideline of {DeskFmt.Money(g.Limit)} ({g.Multiple} × income, FIN-NV-03). No disclosure concern: both requests follow her home purchase. " +
               $"Please assess the new application with the full picture. — {DeskSeed.Underwriter}, {DeskSeed.UnderwriterRole}";
    }

    public static ActionPayload Item1(DeskState s)
    {
        var gio = DeskRules.EvaluateGio(DeskRules.GioCap);
        var g = DeskRules.EvaluateGuidelines(new WhatIf(), s);
        var reasons = new List<CitedLine>
        {
            gio.Eligible
                ? new("It's a contractual right and all five conditions pass.", ["GIO-01–05"])
                : new("The option's conditions aren't all met, so the increase needs full underwriting.", ["GIO-01–05"]),
        };
        if (g.Over > 0)
            reasons.Add(new("The exposure issue belongs with the new Caldova Life application, which is discretionary and not yet decided.", ["FIN-NV-03"]));
        var calls = new List<string> { $"rules.evaluate({DeskRules.GioSet}, {DeskRules.GioVersion})" };
        if (g.Over > 0) calls.Add($"dataverse.create(note → {DeskSeed.ApplicationNumber})");
        calls.Add("dataverse.update(UW item 1 → approved)");
        return new ActionPayload(gio.Eligible ? "Approve the increase." : "Underwrite the increase in full.", reasons, calls, gio.Eligible ? "high" : "medium");
    }

    public static ChainPayload Item2(DeskState s)
    {
        var msk = DeskRules.MskRules;
        return new ChainPayload(
            [
                new("DOC-GP", "GP report p.1–2", "History, current status, BMI", false),
                new("DOC-PHYSIO", "Physio discharge 2019 p.1", "Full function on discharge", false),
                new("DOC-SPEC", "Specialist letter p.1", s.Redactions().Any(r => r.DocumentId == "DOC-SPEC") ? "p.2 withheld (genetic)" : "screening pending", false),
                new(DeskSeed.Claim.Id, "2019 claim summary · Caldova Life", "Dates only · medical file restricted", true),
            ],
            [
                new("Mechanical lumbar strain, 2011", ["GP p.1"]),
                new("One flare-up in 2019: 6 weeks off work, physio, full recovery", ["claim", "physio"]),
                new("No back consultations or imaging since 2019", ["GP p.2"]),
                new("Works full duties, standing role", ["GP p.2"]),
            ],
            new ChainRule(msk[0].Id, msk[0].Text),
            new ChainRule(msk[2].Id, "gives the same result"),
            "Remove exclusion", "high",
            [
                "Any back consultation or treatment in the last 5 years",
                "Imaging showing disc degeneration or nerve involvement",
                "Restricted duties or time off work since 2019",
            ],
            "None found in the evidence provided.");
    }

    public static LoadingPayload Item3(DeskState s)
    {
        var b = DeskRules.EvaluateBuild();
        var similar = DeskSeed.PastBuildDecisions;
        var reduced = similar.Count(d => d.Outcome.StartsWith("Reduced", StringComparison.Ordinal));
        return new LoadingPayload(
            "Remove loading",
            [
                new($"BMI is now {b.BmiNow}, GP-measured on {DeskFmt.ShortYear(DeskSeed.GpMeasured)}: inside the standard band.", ["BUILD-NV-02", "GP p.1"]),
                new($"The loading was applied at issue in 2012 for BMI {b.Bmi2012}.", ["policy schedule"]),
                new("She lost the weight over the last 9 months through a supervised program.", ["GP p.1", "specialist p.1"]),
            ],
            [
                "Weight regained before a review: the loss is 9 months old",
                $"Judgement on recency: {reduced} of {similar.Count} similar reviews reduced the loading and set a 12-month review when the loss was under 12 months",
            ],
            "medium",
            new ChainRule("CL-2023 · BUILD-01", "gives the same result"));
    }

    public static SimilarPayload Similar2()
    {
        var list = DeskSeed.PastDecisions;
        var kept = list.First(d => d.Outcome == "Kept");
        var narrowed = list.Where(d => d.Outcome == "Narrowed").ToList();
        return new SimilarPayload(
            "Most comparable reviews removed the exclusion.",
            "Mechanical back pain with no recurrence for years and full duties, in both books, 2021–26.",
            [
                new(kept.Case, "The one \"kept\" case had imaging showing degeneration."),
                new(narrowed[0].Case, $"The {narrowed.Count} narrowed cases involved surgery, so the exclusion was narrowed to it."),
            ]);
    }

    public static LetterPayload Letter(DeskState s)
    {
        var items = s.Items();
        string Decision(int n) => items.FirstOrDefault(i => i.N == n)?.Decision?.Outcome ?? "not yet decided";
        var loading = items.FirstOrDefault(i => i.N == 3)?.Decision;
        var exclusion = Decision(2);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"**To:** {DeskSeed.Moretti.Name}, {DeskSeed.Moretti.Practice}  ");
        sb.AppendLine($"**Re:** {DeskSeed.Aisha.Name} — Northvale Protect policy {DeskSeed.PolicyNumber} (case {DeskSeed.CaseNumber})");
        sb.AppendLine();
        sb.AppendLine($"Dear {DeskSeed.Moretti.Name.Split(' ')[0]},");
        sb.AppendLine();
        sb.AppendLine($"Thank you for {DeskSeed.Aisha.Name.Split(' ')[0]}'s request of {DeskFmt.Date(DeskSeed.Received)}. Here is what we've decided on each part of it.");
        sb.AppendLine();
        sb.AppendLine($"**1. Life cover increase — {(Decision(1).StartsWith("Approve") ? "approved" : Decision(1).ToLowerInvariant())}.** " +
                      $"Her home purchase settled on {DeskFmt.Date(DeskSeed.HomeSettled)} is a qualifying event under the policy's guaranteed insurability option, and the request came within 90 days, " +
                      $"so we've increased her life cover by {DeskFmt.Money(DeskRules.GioCap)} without new medical evidence. As the option provides, the increase takes the same terms as her existing cover.");
        sb.AppendLine();
        sb.AppendLine(exclusion.StartsWith("Remove")
            ? "**2. Lumbar spine exclusion — removed.** Her GP report and physiotherapy discharge summary show a mechanical back strain in 2011 and one episode in 2019 with a full recovery, and no back consultations, imaging or treatment since. Under our manual that supports removing the exclusion, so her TPD cover now covers the lower back."
            : $"**2. Lumbar spine exclusion — {exclusion.ToLowerInvariant()}.** We've reviewed her GP report and physiotherapy discharge summary; the reasons are set out in the enclosed schedule.");
        sb.AppendLine();
        sb.AppendLine(loading?.Outcome switch
        {
            var o when o?.Contains("+25") == true => $"**3. Build loading — reduced from +50% to +25%.** Her GP-measured weight shows an excellent result. Because the weight loss is recent (over the last 9 months), we've reduced the loading now and will review it again in {DeskSeed.ReviewMonth} with a new GP measurement; if her weight holds, we expect to remove it then.",
            var o when o?.StartsWith("Remove") == true => "**3. Build loading — removed.** Her GP-measured height and weight are now within our standard range, so the loading no longer applies.",
            var o when o?.StartsWith("Keep") == true => "**3. Build loading — unchanged for now.** We'll review it again with a new GP measurement.",
            _ => "**3. Build loading — not yet decided.**",
        });
        sb.AppendLine();
        sb.AppendLine("Her premium from the next anniversary will reflect these changes; the policy schedule we send her confirms the new terms. Her answers to this request's health questions are recorded with the exact wording and the duty that applied (the duty to take reasonable care not to make a misrepresentation).");
        sb.AppendLine();
        sb.AppendLine("If she would like the information we relied on, we'll provide it within 10 business days, and medical detail can be shared through her GP. She can ask us to review any decision, and if she's unhappy with our response she can contact our complaints team and then the Australian Financial Complaints Authority (AFCA).");
        sb.AppendLine();
        sb.AppendLine("Kind regards,");
        sb.AppendLine();
        sb.AppendLine($"{DeskSeed.Underwriter}  ");
        sb.AppendLine($"{DeskSeed.UnderwriterRole}, Northvale Life (part of the Caldova Group)");
        return new LetterPayload(sb.ToString(), s.Variation?.Id);
    }

    public static ChangeNotePayload ChangeNote(DeskState s)
    {
        var draft = s.Draft ?? DeskRules.IntendedDraft;
        var changed = draft.Bands.Where(b => b.Multiple != DeskRules.Multiple(DeskRules.FinNorthvaleLive, b.MinAge)).ToList();
        var ages = changed.Count == 0 ? "no ages" : $"aged {changed.First().Band.Split('–')[0]}–{changed.Last().Band.Split('–').Last()}";
        var matches = changed.All(b => b.Multiple == DeskRules.Multiple(DeskRules.FinCaldova, b.MinAge));
        var sim = s.Simulation;
        return new ChangeNotePayload(
            $"\"From {DeskFmt.ShortYear(DeskSeed.ProposedEffective).Replace(" Feb ", " February ")}, the maximum life cover we'll consider for Northvale Life customers {ages} increases{(matches ? " to match Caldova Life" : "")}. Existing policies don't change. Applications under way on that date use the new limits.\"",
            $"From {DeskFmt.ShortYear(DeskSeed.ProposedEffective).Replace(" Feb ", " February ")}, Northvale Life will consider higher life cover for clients {ages}{(matches ? ", in line with Caldova Life" : "")}. Nothing changes for existing policies, and requests in progress on that date are assessed under the new limits.",
            DeskSeed.TestCases.Where(t => !t.Origin.StartsWith("Existing", StringComparison.Ordinal)).Select(t => t.Name).ToList(),
            sim is null
                ? "Run the simulation to see which open cases would change."
                : $"{sim.Changes.Count} open cases would change from Over to Within, including {DeskSeed.CaseNumber}; {sim.DecisionsRerun} decisions from the last 12 months were re-run.");
    }

    private static string Words(int n) => n switch { 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", _ => n.ToString(CultureInfo.InvariantCulture) };
}
