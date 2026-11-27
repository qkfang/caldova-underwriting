using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// Guardrails on agent output. AI never decides eligibility or produces a
/// figure: every dollar amount an agent writes must be one the rules engine or
/// the records produced, every rule it cites must exist, and it may cite only
/// screened pages (never a withheld one). Anything else is replaced with the
/// engine's own wording and the correction is stored with the recommendation.
/// </summary>
public static class DeskGuard
{
    internal static readonly Regex Money = new(@"\$\s?(\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)\s?(m|k|million|thousand)?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Multiple = new(@"\b(\d{1,2})\s?[×x]\s?(?:income|her income|his income|their income|your income)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The knowledge base's document titles (ai-search/uw_knowledge): agents may cite these exactly.</summary>
    public static readonly IReadOnlySet<string> GuideTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Caldova Group — Disclosure records and the duty that applied",
        "Caldova Group — Financial guidelines by book (FIN-NV, FIN-CL, EXP-01)",
        "Caldova Group — Genetic screen and redaction",
        "Caldova Group — Mental health, diabetes and occupation rules by book",
        "Caldova Group — Musculoskeletal and build rules by book",
        "Caldova Group — Smoker status, blood pressure and pursuits rules by book",
        "Caldova Group — Reinsurance treaties by book",
        "Caldova Group — Rules as data: versions, tests, simulation and approval",
        "Caldova Group — Underwriting across Northvale Life and Caldova Life",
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
        "Northvale Life — Guaranteed insurability option (NV-GIO-2012)",
        "Northvale Life — Reducing or cancelling cover (NV-ALT)",
        "Northvale Life — Reinstatement of a lapsed policy (NV-REIN)",
        "Rule — Anti-discrimination law in underwriting",
        "Rule — APRA income protection sustainability measures",
        "Rule — Duty to take reasonable care (Insurance Contracts Act)",
        "Rule — Genetic testing protections in life insurance",
        "Rule — Life Insurance Code of Practice: applications and underwriting",
        "Rule — Life Insurance Framework commission caps and clawback",
        "Rule — Privacy of health information",
        "Southern Cross Re — Treaty summary",
    };

    /// <summary>"Case file — UW-2026-10277 (Aisha Khan)" and so on, one per scenario.</summary>
    public static string CaseFileTitle(DeskScenario sc) => $"Case file — {sc.CaseNumber} ({sc.Person.Name})";

    private static readonly Lazy<HashSet<string>> CaseFiles = new(() =>
        new HashSet<string>(DeskScenarios.All.Select(CaseFileTitle), StringComparer.OrdinalIgnoreCase));

    private static readonly Regex TitleDash = new(@"\s+[-–—]\s+", RegexOptions.Compiled);

    /// <summary>The knowledge title as stored, for a citation that names one (dashes normalised), or null.</summary>
    private static string? GuideTitle(string title)
    {
        var t = TitleDash.Replace(title.Trim(), " — ");
        return GuideTitles.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase))
            ?? CaseFiles.Value.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The guardrails for one scenario's case: the figures its engine and records produce, and what its agents may cite.</summary>
    public static GuardScope For(DeskState s) => new(s, AllowedAmounts(s), AllowedMultiples(s));

    /// <summary>Dollar amounts the engine and the records can produce for this case.</summary>
    public static IReadOnlyList<decimal> AllowedAmounts(DeskState s)
    {
        var sc = s.Sc;
        var set = new HashSet<decimal>
        {
            sc.Person.Income, DeskRules.GioCap, DeskRules.GioCap + 100_000m, 100_000m, 0m,
            DeskSeed.TreatyNorthvale.AutoLimit, DeskSeed.TreatyNorthvale.Retention, DeskSeed.TreatyCaldova.AutoLimit, DeskSeed.TreatyCaldova.Retention,
        };
        foreach (var b in sc.Policy.Benefits.Concat(s.CurrentPolicy.Benefits)) set.Add(b.SumInsured);
        if (sc.Gio is { } gio)
        {
            set.Add(gio.Requested);
            set.Add(sc.Policy.Life + gio.Requested);
            set.Add(Math.Min(gio.Requested, DeskRules.GioCap));
            set.Add(Math.Max(0, gio.Requested - DeskRules.GioCap));
            set.Add(sc.Policy.Life + Math.Min(gio.Requested, DeskRules.GioCap));
        }
        if (sc.Alteration is { } alt) set.Add(alt.Amount);
        foreach (var a in sc.Applications) set.Add(a.Life);
        foreach (var g in sc.GroupCovers)
        {
            set.Add(g.DeathTpd);
            set.Add(g.DeathTpd / 2);
        }
        foreach (var x in sc.ExtraAmounts) set.Add(x);
        var w = WhatIf.For(sc);
        foreach (var what in new[] { w, w with { CountPending = false }, w with { GroupAt50 = true }, w with { Increase = DeskRules.GioCap + 100_000m }, w with { Increase = 0m } })
        {
            var r = DeskRules.EvaluateGuidelines(sc, what, s);
            set.Add(r.Exposure.Total);
            set.Add(r.Limit);
            set.Add(r.Over);
            set.Add(r.Exposure.NorthvaleTotal);
            set.Add(r.AboveTreaty);
            var pending = r.Exposure.Sources.Where(x => x.Kind == "pending").Sum(x => x.Amount);
            if (pending > 0) set.Add(r.Exposure.Total - pending);
        }
        foreach (var band in Tables(s).SelectMany(t => t.Bands)) set.Add(band.Multiple * sc.Person.Income);
        return set.Where(v => v >= 0).ToList();
    }

    private static IEnumerable<FinTable> Tables(DeskState s)
    {
        yield return DeskRules.FinNorthvaleLive;
        yield return DeskRules.FinCaldova;
        yield return DeskRules.IntendedDraft;
        if (s.Studio.Draft is { } d) yield return d;
    }

    public static IReadOnlyCollection<int> AllowedMultiples(DeskState s) => Tables(s).SelectMany(t => t.Bands).Select(b => b.Multiple).ToHashSet();

    /// <summary>Figures in the text that aren't engine or record figures.</summary>
    public static List<string> UnknownFigures(string? text, IReadOnlyList<decimal> allowed, IReadOnlyCollection<int> multiples)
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
        foreach (Match m in Multiple.Matches(text))
            if (int.TryParse(m.Groups[1].Value, out var x) && !multiples.Contains(x)) bad.Add(m.Value.Trim());
        return bad;
    }

    private static readonly Regex TrailingSources = new(@"\s*\(?\b(?:Cites?|Sources?)\s*:\s*[^\n]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Removes a "Cite: …" or "Sources: …" tail: sources belong in the cites, not the sentence.</summary>
    public static string Tidy(string text)
    {
        var t = TrailingSources.Replace(text.Trim(), "").Trim();
        return t.Length == 0 ? text.Trim() : t;
    }

    private static readonly Regex DocumentId = new(@"^(DOC-[A-Z]+)\b(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PageRef = new(@"p\.?\s?(\d)(?:\s*[–-]\s*(?:p\.?\s?)?(\d))?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AliasAndPage = new(@"^(?<alias>.+?)(?:\s*,?\s+p\.?\s?(?<p1>\d)(?:\s*[–-]\s*(?:p\.?\s?)?(?<p2>\d))?)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly HashSet<string> PlainCites = new(StringComparer.OrdinalIgnoreCase)
    {
        "rules", "rules engine", "policy schedule", "manual", "records", "genetic screen", "similar decisions", "customer record", "policy admin",
    };

    private static IEnumerable<string> Aliases(DeskDocument d) =>
        new[] { d.Cite, d.ShortName, d.Id, d.FileName, d.FileName.Replace(".pdf", "", StringComparison.OrdinalIgnoreCase), d.Cite + " report", d.Cite + " letter", d.ShortName + " summary" }
            .Select(a => a.ToLowerInvariant()).Distinct();

    private static bool MentionsPage(string lowerCite, int page)
    {
        foreach (Match m in PageRef.Matches(lowerCite))
        {
            var from = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var to = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : from;
            if (page >= Math.Min(from, to) && page <= Math.Max(from, to)) return true;
        }
        return false;
    }

    /// <summary>
    /// The citation as the desk shows it, or null if it can't be resolved (or
    /// points at a withheld page). Agents sometimes cite a record or document
    /// id with a word after it, a rule set with its version, or the tool call
    /// that produced a fact; those resolve to the record, page, rule or tool.
    /// </summary>
    public static string? Resolve(string? cite, DeskState s)
    {
        if (string.IsNullOrWhiteSpace(cite)) return null;
        var sc = s.Sc;
        // Titles can end in a bracket ("Case file — UW-2026-10277 (Aisha Khan)"), so match them before trimming brackets.
        var quoted = cite.Trim().Trim('[', ']', '"', '“', '”').Trim();
        if (GuideTitle(quoted) is { } title) return title;
        var raw = quoted.Trim('(', ')').Trim();
        if (GuideTitle(raw) is { } title2) return title2;
        var c = raw.ToLowerInvariant().Replace("page ", "p.").Replace("p. ", "p.");

        // A withheld page is never a source.
        foreach (var (docId, page) in DeskTools.GeneticPages(sc))
        {
            var doc = sc.Document(docId);
            if (Aliases(doc).Any(a => c.Contains(a, StringComparison.Ordinal)) && MentionsPage(c, page)) return null;
        }

        if (PlainCites.Contains(c)) return raw;
        if (sc.Claims.Count > 0 && Regex.IsMatch(c, @"^(\d{4}\s+)?claims?(\s+summary)?$")) return "claim";

        // A document, by its cite name, short name, id or file name, with or without a page ("GP p.1", "physio discharge p.1").
        if (AliasAndPage.Match(c) is { Success: true } am)
        {
            var alias = am.Groups["alias"].Value.Trim().TrimEnd(',');
            var doc = sc.Documents.FirstOrDefault(d => Aliases(d).Contains(alias));
            if (doc is not null) return WithPage(doc, c);
        }

        // A tool call cited as the source of a fact.
        if (c.StartsWith("dataverse_searchdecisions", StringComparison.Ordinal) || c.Contains("similar decision")) return "similar decisions";
        if (c.StartsWith("screen_genetic", StringComparison.Ordinal) || c.Contains("genetic screen")) return "genetic screen";
        if (c.StartsWith("rules_evaluate", StringComparison.Ordinal) || c.Contains("rule engine") || c.Contains("rules engine")) return "rules engine";
        if (c.StartsWith("manual_lookup", StringComparison.Ordinal)) return DeskRules.Lookup(raw["manual_lookup".Length..].Trim()) is { } r ? r.Id : "manual";
        if (c.StartsWith("admin_getpolicy", StringComparison.Ordinal)) return "policy admin";
        if (c.StartsWith("dataverse_query", StringComparison.Ordinal) || c.StartsWith("dataverse_search", StringComparison.Ordinal))
            return c.Contains("claim") && sc.Claims.Count > 0 ? "claim"
                : c.Contains("application") && sc.Applications.Count > 0 ? sc.Applications[0].Number
                : c.Contains("other_policy") && sc.OtherPolicies.Count > 0 ? sc.OtherPolicies[0].Number
                : c.Contains("group") && sc.GroupCovers.Count > 0 ? sc.GroupCovers[0].Id : "records";
        if (c.StartsWith("documents_", StringComparison.Ordinal) || c.EndsWith(".pdf", StringComparison.Ordinal))
        {
            var doc = sc.Documents.FirstOrDefault(d => c.Contains(d.FileName, StringComparison.OrdinalIgnoreCase) || c.Contains(d.Id, StringComparison.OrdinalIgnoreCase));
            return doc is null ? "documents" : WithPage(doc, c);
        }

        // A document id with a word after it ("DOC-GP p.1", "DOC-SPEC screen").
        if (DocumentId.Match(raw) is { Success: true } dm)
        {
            var doc = sc.Documents.FirstOrDefault(d => d.Id.Equals(dm.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
            if (doc is null) return null;
            return dm.Groups[2].Value.Contains("screen", StringComparison.OrdinalIgnoreCase) ? "genetic screen" : WithPage(doc, c);
        }

        // A record id, possibly followed by a word ("SC-2019-00417 claim").
        var ids = string.Join("|", sc.RecordIds.Distinct().Select(Regex.Escape));
        if (Regex.Match(raw, $@"^(UW-\d{{4}}-\d{{4,5}}|NV-VAR-\d{{4}}-\d{{4}}|{ids})\b", RegexOptions.IgnoreCase) is { Success: true } rm)
            return rm.Groups[1].Value.ToUpperInvariant();

        // A rule, rule range or rule set, possibly with its version ("NV-GIO-2012 v4.1").
        var stripped = Regex.Replace(raw, @"[\s,·]*\(?v\d+(\.\d+)?\)?$", "", RegexOptions.IgnoreCase).Trim();
        return DeskRules.IsKnownRule(stripped) ? raw : null;
    }

    private static string WithPage(DeskDocument doc, string lowerCite)
    {
        var page = PageRef.Match(lowerCite);
        if (!page.Success) return doc.Cite;
        var from = int.Parse(page.Groups[1].Value, CultureInfo.InvariantCulture);
        var to = page.Groups[2].Success ? int.Parse(page.Groups[2].Value, CultureInfo.InvariantCulture) : from;
        if (from < 1 || to > doc.Pages.Count || from > to) return doc.Cite;
        return from == to ? $"{doc.Cite} p.{from}" : $"{doc.Cite} p.{from}–{to}";
    }

    /// <summary>What the guardrails checked on a result: its figures, citations and planned calls.</summary>
    public static GuardReport Audit(object payload)
    {
        var text = payload is LetterPayload l ? l.Markdown : JsonSerializer.Serialize(payload, payload.GetType(), DeskPrompts.Json);
        var figures = Money.Matches(text).Select(m => m.Value.Trim().TrimEnd('.', ',')).Distinct().ToList();
        var cites = (payload switch
        {
            ChainPayload c => c.Findings.SelectMany(f => f.Cites).Append(c.Manual.Rule).Concat(c.AlsoChecked is null ? [] : [c.AlsoChecked.Rule]),
            ActionPayload a => a.Reasons.SelectMany(r => r.Cites),
            LinkPayload lp => lp.NeedToKnow.Select(n => n.Tag).OfType<string>(),
            SimilarPayload sp => sp.Outliers.Select(o => o.Case),
            _ => [],
        }).Distinct().ToList();
        var calls = payload is ActionPayload ap ? ap.PlannedCalls : [];
        return new GuardReport(figures, cites, calls);
    }
}

/// <summary>The guardrails for one scenario's case (see <see cref="DeskGuard"/>).</summary>
public sealed class GuardScope(DeskState state, IReadOnlyList<decimal> amounts, IReadOnlyCollection<int> multiples)
{
    public DeskState State { get; } = state;
    public IReadOnlyList<decimal> Amounts { get; } = amounts;

    public List<string> UnknownFigures(string? text) => DeskGuard.UnknownFigures(text, Amounts, multiples);

    /// <summary>Returns the agent's text if its figures check out, otherwise the engine's wording (and records why).</summary>
    public string Check(string? text, string fallback, string field, List<string> notes)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var bad = UnknownFigures(text);
        if (bad.Count == 0) return DeskGuard.Tidy(text);
        notes.Add($"{field}: replaced — the agent wrote {string.Join(", ", bad)}, which isn't a figure from the rules engine or the records.");
        return fallback;
    }

    public IReadOnlyList<string> CheckList(IReadOnlyList<string>? items, IReadOnlyList<string> fallback, string field, List<string> notes)
    {
        var kept = (items ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => (x, bad: UnknownFigures(x))).ToList();
        foreach (var (_, bad) in kept.Where(k => k.bad.Count > 0))
            notes.Add($"{field}: dropped a line with {string.Join(", ", bad)} — not a figure from the rules engine or the records.");
        var ok = kept.Where(k => k.bad.Count == 0).Select(k => DeskGuard.Tidy(k.x)).Take(6).ToList();
        return ok.Count > 0 ? ok : fallback;
    }

    public string? Resolve(string? cite) => DeskGuard.Resolve(cite, State);

    /// <summary>Keeps the citations the desk can resolve (as it shows them); records any it drops.</summary>
    public List<string> Cites(IEnumerable<string>? cites, string field, List<string> notes)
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

/// <summary>Maps what an agent or a person wrote to one of a decision item's options.</summary>
public static class DeskOutcomes
{
    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase) { "the", "with", "until", "from", "into", "for", "and", "this", "that", "item" };

    private static string Norm(string s) => Regex.Replace(s.Trim().TrimEnd('.', '!', ';', ':').ToLowerInvariant(), @"\s+", " ");

    /// <summary>The option a recommendation means: an exact or leading match, else the best keyword match (a "don't…" or "decline…" leans to the declining option).</summary>
    public static ItemOption? Match(ScenarioItem item, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = Norm(text);
        foreach (var o in item.Options)
            if (t == Norm(o.Outcome) || t.StartsWith(Norm(o.Outcome), StringComparison.Ordinal)) return o;

        var negative = Regex.IsMatch(t, @"^(don'?t|do not|decline|not\b|refuse|can'?t)");
        ItemOption? best = null;
        var bestScore = 0;
        foreach (var o in item.Options)
        {
            var words = Regex.Split(Norm(o.Outcome), @"[^a-z0-9+%]+").Where(w => w.Length >= 4 && !Stop.Contains(w));
            var score = words.Count(w => t.Contains(w[..Math.Min(w.Length, 6)], StringComparison.Ordinal));
            if (negative && Regex.IsMatch(o.Outcome, @"^(Decline|Keep|Hold)", RegexOptions.IgnoreCase)) score += 2;
            if (score > bestScore)
            {
                best = o;
                bestScore = score;
            }
        }
        return best;
    }

    /// <summary>The option the AI recommended on an item, from its latest recommendation.</summary>
    public static string? AiSuggestion(DeskState s, int n)
    {
        var item = s.Sc.ItemOrNull(n);
        if (item is null) return null;
        return s.Rec($"item{n}")?.Payload switch
        {
            ChainPayload c => Match(item, c.Outcome)?.Outcome ?? c.Outcome,
            ActionPayload a => Match(item, a.Outcome ?? a.Recommendation)?.Outcome ?? Match(item, a.Recommendation)?.Outcome ?? a.Recommendation,
            _ => null,
        };
    }
}

/// <summary>
/// Deterministic agent results for offline runs, built from the same records
/// and rules engine the live agents use through their MCP tools. They're also
/// the guardrail fallback when a live result fails a check.
/// </summary>
public static class DeskOffline
{
    public static object Payload(DeskState s, string task)
    {
        switch (task)
        {
            case "screen": return Screen(s);
            case "intake": return Intake(s);
            case "link": return Link(s);
            case "letter" or "close": return Letter(s);
            case "changenote": return ChangeNote(s);
        }
        var n = DeskTasks.ItemOf(task) ?? throw new ArgumentException($"Unknown desk task '{task}'.");
        var item = s.Sc.Item(n);
        if (task.StartsWith("similar", StringComparison.Ordinal)) return Similar(item);
        return item.Contractual ? Action(s, item) : Chain(s, item);
    }

    public static ScreenPayload Screen(DeskState s)
    {
        var docs = s.Sc.Documents.Select(d =>
        {
            var r = s.Redactions().Where(x => x.DocumentId == d.Id).ToList();
            return new ScreenedDoc(d.Id, d.Title, r.Sum(x => x.Passages), r.Select(x => x.Page).ToList(), r.FirstOrDefault()?.Category ?? "clear");
        }).ToList();
        return new ScreenPayload(Banner(s), docs);
    }

    public static string Banner(DeskState s)
    {
        var r = s.Redactions();
        if (r.Count == 0)
            return s.AllScreened()
                ? "Every document was screened for genetic test content before review: nothing to withhold."
                : "Every document is screened for genetic test content before anyone reads it.";
        var first = r[0];
        var doc = s.Sc.Document(first.DocumentId);
        var n = r.Sum(x => x.Passages);
        return $"{DeskFmt.Plural(n, "passage")} withheld: {first.Category} ({doc.ShortName.ToLowerInvariant()}, p.{first.Page}). Removed from the working copy before any person or agent read it. Original kept in the secured store · Audit {first.AuditId}.";
    }

    public static IntakePayload Intake(DeskState s) =>
        new(s.Sc.Items.Select(i => new IntakeItem(i.N, i.Title, i.Contractual ? "contractual" : "judgement", i.Basis, i.RuleSet)).ToList(), s.Sc.IntakeNote);

    public static LinkPayload Link(DeskState s) => s.Sc.OfflineLink(s);

    public static ActionPayload Action(DeskState s, ScenarioItem item)
    {
        var p = item.OfflineAction?.Invoke(s)
            ?? new ActionPayload(item.Options[0].Outcome + ".", [new("The rules engine's checks decide this item.", [item.RuleSet])], item.Options[0].Calls ?? [], "medium");
        return p.Outcome is null ? p with { Outcome = DeskOutcomes.Match(item, p.Recommendation)?.Outcome } : p;
    }

    public static ChainPayload Chain(DeskState s, ScenarioItem item) =>
        item.OfflineChain?.Invoke(s) ?? throw new InvalidOperationException($"Item {item.N} on {s.Sc.CaseNumber} has no evidence chain.");

    public static SimilarPayload Similar(ScenarioItem item) =>
        item.Similar ?? new SimilarPayload("Comparable decisions across both books.", item.Basis, []);

    public static LetterPayload Letter(DeskState s)
    {
        var sc = s.Sc;
        var p = sc.Person;
        static string Cap(string x) => x.Length == 0 ? x : char.ToUpperInvariant(x[0]) + x[1..];
        var sb = new StringBuilder();
        sb.AppendLine($"**To:** {sc.Adviser.Name}, {sc.Adviser.Practice}  ");
        sb.AppendLine($"**Re:** {p.Name} — {sc.Policy.Product.Split(" (")[0]} policy {sc.Policy.Number} (case {sc.CaseNumber})");
        sb.AppendLine();
        sb.AppendLine($"Dear {sc.Adviser.Name.Split(' ')[0]},");
        sb.AppendLine();
        sb.AppendLine($"Thank you for {p.First}'s request of {DeskFmt.Date(sc.Received)}. Here is what we've decided on each part of it.");
        sb.AppendLine();
        foreach (var item in sc.Items)
        {
            var d = s.Item(item.N)?.Decision;
            var option = d is { AwaitingCoSign: false } ? item.Option(d.Outcome) : null;
            var para = option?.Letter ?? $"**{item.N}. {item.Title} — not yet decided.**";
            if (option is not null && d!.ReviewTask && item.ReviewTaskLetter is { } review) para += " " + review;
            sb.AppendLine(para);
            sb.AppendLine();
        }
        sb.AppendLine(sc.LetterClose?.Invoke(s) ?? (sc.Reinstatement is not null
            ? $"{Cap(p.His)} premium from the reinstatement date reflects these terms; the policy schedule we send {p.Him} confirms them. {Cap(p.His)} answers to the personal statement's health questions are recorded with the exact wording and the duty that applied (the duty to take reasonable care not to make a misrepresentation)."
            : $"{Cap(p.His)} premium from the next anniversary will reflect these changes; the policy schedule we send {p.Him} confirms the new terms. {Cap(p.His)} answers to this request's health questions are recorded with the exact wording and the duty that applied (the duty to take reasonable care not to make a misrepresentation)."));
        sb.AppendLine();
        sb.AppendLine($"If {p.He} would like the information we relied on, we'll provide it within 10 business days, and medical detail can be shared through {p.His} GP. {Cap(p.He)} can ask us to review any decision, and if {p.He}'s unhappy with our response {p.He} can contact our complaints team and then the Australian Financial Complaints Authority (AFCA).");
        sb.AppendLine();
        sb.AppendLine("Kind regards,");
        sb.AppendLine();
        sb.AppendLine($"{People.Sophie.Name}  ");
        sb.AppendLine($"{People.Sophie.Role}, Northvale Life (part of the Caldova Group)");
        return new LetterPayload(sb.ToString(), s.Variation?.Id);
    }

    public static ChangeNotePayload ChangeNote(DeskState s)
    {
        var studio = s.Studio;
        var draft = studio.Draft ?? DeskRules.IntendedDraft;
        var changed = draft.Bands.Where(b => b.Multiple != DeskRules.Multiple(DeskRules.FinNorthvaleLive, b.MinAge)).ToList();
        var ages = changed.Count == 0 ? "no ages" : $"aged {changed.First().Band.Split('–')[0]}–{changed.Last().Band.Split('–').Last()}";
        var matches = changed.All(b => b.Multiple == DeskRules.Multiple(DeskRules.FinCaldova, b.MinAge));
        var sim = studio.Simulation;
        var effective = DeskFmt.ShortYear(DeskSeed.ProposedEffective).Replace(" Feb ", " February ");
        return new ChangeNotePayload(
            $"\"From {effective}, the maximum life cover we'll consider for Northvale Life customers {ages} increases{(matches ? " to match Caldova Life" : "")}. Existing policies don't change. Applications under way on that date use the new limits.\"",
            $"From {effective}, Northvale Life will consider higher life cover for clients {ages}{(matches ? ", in line with Caldova Life" : "")}. Nothing changes for existing policies, and requests in progress on that date are assessed under the new limits.",
            DeskSeed.TestCases.Where(t => !t.Origin.StartsWith("Existing", StringComparison.Ordinal)).Select(t => t.Name).ToList(),
            sim is null
                ? "Run the simulation to see which open cases would change."
                : $"{sim.Changes.Count} open cases would change from Over to Within, including {s.Hub.RulesState.Sc.CaseNumber}; {sim.DecisionsRerun} decisions from the last 12 months were re-run.");
    }
}
