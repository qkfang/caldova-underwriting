using System.Text.RegularExpressions;
using CaldovaUnderwriting.Agents;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>Who is calling a tool and how: an agent through MCP, an offline replay, a prompt prefetch, or a person's approval.</summary>
public record ToolCtx(string Mode, string Actor, string? AgentKey = null, string? RunId = null)
{
    public static ToolCtx Mcp(string? runId) => new("live", "Foundry agent (MCP)", null, runId);
    public static ToolCtx Agent(string agentKey, string runId, string mode) => new(mode, AgentProfiles.Find(agentKey)?.Name ?? agentKey, agentKey, runId);
    public static ToolCtx Person(string who) => new("approval", who);
}

/// <summary>
/// The operations behind the desk's MCP tools: a simulated Dataverse (search,
/// query, create), the document store (screened working copies only), the
/// genetic screen, the underwriting manuals, the rules engine and rules studio,
/// and the Northvale policy admin system. Each call works on one scenario's
/// case, is security-trimmed to its underwriter (or the rules owner) and is
/// logged, so the screens can show each agent's tool calls.
/// </summary>
public class DeskTools
{
    public const string SophieRole = "Senior Underwriter · Northvale book · group-wide linked view (summaries)";
    public const string GraceRole = "Rules Owner · rules data and open-case summaries";

    internal static readonly Regex GeneticPattern = new(@"\b(predictive\s+genetic|genetic\s+test|genetic\s+testing|cascade[-\s]+testing|gene\s+variant|BRCA\d?|genomic)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly DeskHub _hub;

    public DeskTools(DeskHub hub) => _hub = hub;

    public DeskHub Hub => _hub;

    private static void Log(DeskState s, string tool, string display, string result, ToolCtx ctx, bool ok = true) =>
        s.LogTool(tool, display, result, ctx.RunId, ctx.AgentKey, ctx.Mode, ctx.Actor, ok);

    private static string Brief(string? s, int max = 40) =>
        string.IsNullOrWhiteSpace(s) ? "" : s.Length <= max ? s.Trim() : s[..max].Trim() + "…";

    private static string[] Sentences(string text) => Regex.Split(text, @"(?<=[.!?])\s+");

    /// <summary>Pages that hold predictive genetic test content: withheld from every working copy, and never citable.</summary>
    public static IReadOnlyList<(string DocumentId, int Page)> GeneticPages(DeskScenario sc) =>
        sc.Documents.SelectMany(d => d.Pages.Where(p => Sentences(p.Text).Any(x => GeneticPattern.IsMatch(x))).Select(p => (d.Id, p.Number))).ToList();

    private static IEnumerable<string> RuleSetsOnCase(DeskScenario sc) => sc.Items.Select(i => i.RuleSet).Distinct().Append("guidelines");

    // ── Dataverse (simulated) ───────────────────────────────────────────────

    public object Search(DeskState s, string? query, ToolCtx ctx)
    {
        var sc = s.Sc;
        var q = (query ?? "").Trim();
        var key = q.ToLowerInvariant();
        var names = sc.Person.Name.ToLowerInvariant().Split(' ', '\'').Where(w => w.Length > 2);
        var ids = new[] { sc.CaseNumber, sc.Policy.Number, sc.Person.Id }.Concat(sc.Applications.Select(a => a.Number)).Select(i => i.ToLowerInvariant());
        var hit = key.Length == 0 || names.Any(key.Contains) || ids.Any(key.Contains) || key.Contains(sc.CaseNumber[^5..]) ||
                  key.Contains("same life") || key.Contains("linked");
        if (!hit)
        {
            Log(s, "dataverse_search", $"dataverse.search({Brief(q)})", "0 records", ctx);
            return new { query = q, records = Array.Empty<object>(), runsAs = SophieRole };
        }

        var p = s.CurrentPolicy;
        var records = new List<object>
        {
            new { table = "contact", id = sc.Person.Id, name = sc.Person.Name, dateOfBirth = DeskFmt.Date(sc.Person.DateOfBirth), place = $"{sc.Person.Suburb} {sc.Person.State}", book = "Both books", relationship = "life insured", match = "name and date of birth" },
            new { table = "policy", id = p.Number, book = p.Book, relationship = "insured · owner", summary = PolicySummary(sc, p) },
        };
        foreach (var a in sc.Applications)
        {
            var adv = sc.AdviserById(a.AdviserId);
            records.Add(new { table = "application", id = a.Number, book = a.Book, relationship = $"life insured · {a.Status.ToLowerInvariant()}", created = DeskFmt.Date(a.Lodged),
                summary = $"{a.CoverText} · {a.Route} · lodged {DeskFmt.Date(a.Lodged)}{(adv is null ? "" : $" by {adv.Name} ({adv.Practice}, {adv.Relationship})")}" });
        }
        foreach (var g in sc.GroupCovers)
            records.Add(new { table = "group_cover", id = g.Id, book = g.Book, relationship = "member", summary = $"{g.Fund} · default death and TPD {DeskFmt.Money(g.DeathTpd)} · {g.Extra} · member since {g.MemberSince}" });
        foreach (var c in sc.Claims)
            records.Add(new { table = "claim", id = c.Id, book = c.Book, relationship = "claimant", status = c.Status, summary = $"{c.Type} {c.Year} · {c.Status} · {c.Duration} · {c.Cause} · summary only (medical file restricted)" });
        foreach (var o in sc.OtherPolicies)
            records.Add(new { table = "policy", id = o.Number, book = o.Book, relationship = "insured · owner", summary = $"{o.Product} · {o.Cover} · {o.Status} since {DeskFmt.Date(o.Issued)} · terms: {o.Terms}", decision = o.DecisionCase });
        foreach (var r in sc.Related)
            records.Add(new { table = "contact", id = r.Id, book = "Both books",
                relationship = $"{r.Relationship?.ToLowerInvariant() ?? "related"}{(sc.Policy.BeneficiaryIds.Contains(r.Id) ? $" · beneficiary on the {Books.Northvale} policy" : "")}",
                restricted = true, details = "Hidden — your security role doesn't include this record" });
        foreach (var m in sc.PossibleMatches)
            records.Add(new { table = "contact", id = m.Id, name = m.Name, born = m.Born, place = m.Place, book = m.Book, relationship = "possible match (name only)", record = m.Record, verdict = m.Verdict });
        foreach (var a in new[] { sc.Adviser }.Concat(sc.OtherAdvisers))
            records.Add(new { table = "adviser", id = a.Id, name = a.Name, practice = a.Practice, book = a.Book, relationship = a == sc.Adviser ? $"adviser {a.Relationship}" : $"adviser · {a.Relationship}" });
        if (sc.Employer is { } e)
            records.Add(new { table = "account", id = e.Id, name = e.Name, relationship = e.Kind == "Employer" ? $"employer since {e.Since}" : $"{e.Kind.ToLowerInvariant()} since {e.Since}" });

        var extra = new List<string>();
        if (sc.Related.Count > 0) extra.Add($"{sc.Related.Count} restricted");
        if (sc.PossibleMatches.Count > 0) extra.Add($"{sc.PossibleMatches.Count} possible match");
        Log(s, "dataverse_search", $"dataverse.search({(q.Length == 0 ? sc.Person.Name : Brief(q))} · both books)",
            $"{records.Count} records{(extra.Count > 0 ? " · " + string.Join(" · ", extra) : "")}", ctx);
        return new
        {
            query = q, searchedBooks = new[] { Books.Northvale, Books.Caldova }, runsAs = SophieRole, records,
            note = "Restricted records show that they exist, not what's in them. A possible match agrees on name only — check the date of birth and address before treating it as the same person. Dataverse security applies to search, the map and agents alike.",
        };
    }

    private static string PolicySummary(DeskScenario sc, DeskPolicy p)
    {
        var adv = sc.AdviserById(p.AdviserId) ?? sc.Adviser;
        var benefits = string.Join(" · ", p.Benefits.Select(b => b.Name == "Life" ? $"life {DeskFmt.Money(b.SumInsured)}" : b.Name.Split(' ')[0]));
        return $"{p.Status}{(p.StatusNote is { } n ? $" ({n})" : "")} · since {DeskFmt.ShortYear(p.Issued)} · {benefits} · adviser {adv.Name}";
    }

    public object Query(DeskState s, string? table, string? filter, ToolCtx ctx)
    {
        var sc = s.Sc;
        var t = (table ?? "").Trim().ToLowerInvariant().Replace(" ", "_");
        object result;
        string summary;
        string label;
        switch (t)
        {
            case "uw_case" or "case" or "alteration_request" or "reinstatement_request" or "request":
                label = "UW case";
                result = new
                {
                    caseNumber = sc.CaseNumber, type = char.ToUpperInvariant(sc.RequestType[0]) + sc.RequestType[1..], policy = sc.Policy.Number, book = Books.Northvale,
                    policyStatus = sc.Policy.StatusNote is { } sn ? $"{sc.Policy.Status} ({sn})" : sc.Policy.Status,
                    received = DeskFmt.Date(sc.Received), from = $"{sc.Adviser.Name}, {sc.Adviser.Practice}",
                    lifeInsured = sc.Person.Name, age = sc.Age, declaredIncome = DeskFmt.Money(sc.Person.Income),
                    requestLines = sc.Items.Select(l => new { l.N, request = l.Short }),
                    qualifyingEvent = sc.Gio is { } g ? $"{g.Event}, {g.Verb} {DeskFmt.Date(g.EventDate)} ({g.Evidence.Split(" · ")[0].ToLowerInvariant()})" : null,
                    reinstatement = sc.Reinstatement is { } r ? $"Lapsed {DeskFmt.Date(r.LapsedOn)} ({r.LapseReason}); unpaid premiums of {DeskFmt.Money(r.ArrearsPaid)} paid {DeskFmt.Date(r.ArrearsPaidOn)}; personal statement signed {DeskFmt.Date(r.StatementSigned)}" : null,
                    documents = sc.Documents.Select(d => new { d.Id, d.FileName, d.ShortName, pages = d.Pages.Count }),
                    linkedRecords = sc.Applications.Select(a => a.Number).Concat(sc.GroupCovers.Select(x => x.Id)).Concat(sc.Claims.Select(c => c.Id)).Concat(sc.OtherPolicies.Select(o => o.Number)),
                    items = s.Items().Select(i => new { i.N, i.Title, i.Kind, status = i.Decided ? $"Decided: {i.Decision!.Outcome}" : i.AwaitingCoSign ? "Awaiting co-signature" : "Open" }),
                };
                summary = "1 case";
                break;
            case "uw_request_item" or "item" or "items" or "decision_item":
                label = "UW items";
                var items = s.Items();
                result = new { caseNumber = sc.CaseNumber, items = items.Select(i => new { i.N, i.Title, i.Kind, i.Basis, i.RuleSet, decision = i.Decision?.Outcome, options = sc.ItemOrNull(i.N)?.Options.Select(o => o.Outcome) }) };
                summary = $"{items.Count} items";
                break;
            case "policy" or "policies":
                label = "policy";
                result = PolicyView(s);
                summary = "1 policy";
                break;
            case "other_policy" or "other_policies" or "other_book" or "caldova_policy":
                label = "other policies · same life";
                result = new
                {
                    policies = sc.OtherPolicies.Select(o => new { o.Number, o.Book, o.Product, o.Cover, o.Status, issued = DeskFmt.Date(o.Issued), o.Terms, decision = o.Summary, decisionCase = o.DecisionCase }),
                    note = sc.OtherPolicies.Count == 0 ? "No other policies on this life in either book." : "Decision summaries only — the medical evidence stays with the other book's underwriter.",
                    runsAs = SophieRole,
                };
                summary = DeskFmt.Plural(sc.OtherPolicies.Count, "policy", "policies");
                break;
            case "application" or "applications":
                label = "applications · same life";
                result = new
                {
                    applications = sc.Applications.Select(a => new
                    {
                        a.Number, a.Book, cover = a.CoverText, lifeCover = a.Life > 0 ? DeskFmt.Money(a.Life) : "none (not life cover)", a.Status, a.Route, lodged = DeskFmt.Date(a.Lodged),
                        adviser = sc.AdviserById(a.AdviserId) is { } adv ? $"{adv.Name}, {adv.Practice}" : null,
                        decision = a.Status == "Pending" ? $"Not yet decided (discretionary new business, with a {a.Book} underwriter)" : a.Status,
                        noteShared = sc.NoteTo?.Record == a.Number ? s.NoteShared : (bool?)null,
                    }),
                    note = sc.Applications.Count == 0 ? "No other applications on this life in either book." : null,
                };
                summary = sc.Applications.Count == 0 ? "none" : $"{sc.Applications.Count(a => a.Status == "Pending")} pending";
                break;
            case "group_cover" or "group":
                label = "group cover";
                result = new
                {
                    groupCover = sc.GroupCovers.Select(g => new { g.Id, g.Fund, insurer = g.Book, defaultDeathAndTpd = DeskFmt.Money(g.DeathTpd), g.Extra, g.MemberSince, employer = sc.Employer?.Name }),
                    note = sc.GroupCovers.Count == 0 ? "No group cover on this life." : null,
                };
                summary = DeskFmt.Plural(sc.GroupCovers.Count, "policy", "policies");
                break;
            case "claim" or "claims":
                label = "claims · same life";
                result = new
                {
                    claims = sc.Claims.Select(c => new { c.Id, c.Book, c.Type, c.Year, c.Status, c.Duration, c.Cause, c.Summary, medicalFile = "restricted — not available to this role" }),
                    openClaims = sc.Claims.Count(c => c.Open),
                    note = sc.Claims.Count == 0 ? "No claims on this life in either book." : null,
                    runsAs = SophieRole,
                };
                summary = sc.Claims.Count == 0 ? "none" : $"{DeskFmt.Plural(sc.Claims.Count, "summary", "summaries")}{(sc.Claims.Any(c => c.Open) ? " · 1 open" : "")}";
                break;
            case "disclosure" or "disclosure_answer" or "disclosures":
                label = "disclosure answers";
                result = new
                {
                    sets = new[] { sc.OriginalDisclosure, sc.AlterationDisclosure }.Select(d => new
                    {
                        d.Title, date = DeskFmt.Date(d.Date), duty = d.Duty, questions = d.Questions, d.Note,
                        answers = d.Answers.Select(x => new { question = x.Question, answer = x.Answer }),
                    }),
                };
                summary = "2 sets";
                break;
            case "decision" or "decisions":
                label = "decisions";
                var decided = s.Items().Where(i => i.Decision is not null).ToList();
                result = new
                {
                    decisions = decided.Select(i => new
                    {
                        item = i.N, i.Title, i.Decision!.Outcome, aiSuggestion = i.Decision.AiSuggestion, agrees = i.Decision.AgreesWithAi, reason = i.Decision.Reason,
                        decidedBy = i.Decision.By, reviewTask = i.Decision.ReviewTask, coSignedBy = i.Decision.CoSignedBy, awaitingCoSign = i.Decision.AwaitingCoSign,
                    }),
                    tasks = s.Tasks().Select(x => new { x.Kind, x.Text }),
                };
                summary = $"{decided.Count(i => i.Decided)} of {sc.Items.Count} decided";
                break;
            case "ai_recommendation" or "recommendation" or "recommendations":
                label = "AI recommendations";
                var recs = s.Recs();
                result = new { recommendations = recs.Select(r => new { r.Id, r.Task, r.Item, agent = r.AgentName, r.Status, r.DecidedBy }) };
                summary = $"{recs.Count} recommendations";
                break;
            case "note" or "notes":
                label = "notes";
                var notes = s.Notes();
                result = new { notes = notes.Select(n => new { n.Id, n.To, n.Text, n.By }) };
                summary = $"{notes.Count} notes";
                break;
            case "task" or "tasks":
                label = "tasks";
                var tasks = s.Tasks();
                result = new { tasks = tasks.Select(x => new { x.Id, x.Kind, x.Text, x.By, item = x.Item }) };
                summary = $"{tasks.Count} tasks";
                break;
            case "treaty" or "treaties":
                label = "treaties";
                result = new[] { DeskSeed.TreatyNorthvale, DeskSeed.TreatyCaldova }.Select(x => new { x.Id, x.Name, x.Book, x.Reinsurer, retention = DeskFmt.Money(x.Retention), automaticLimit = DeskFmt.Money(x.AutoLimit), x.Version });
                summary = "2 treaties";
                break;
            case "contact" or "contacts" or "person":
                label = "contacts";
                var a = sc.Person;
                var contacts = new List<object>
                {
                    new { a.Id, a.Name, dateOfBirth = DeskFmt.Date(a.DateOfBirth), age = sc.Age, suburb = $"{a.Suburb} {a.State}", a.Occupation, declaredIncome = DeskFmt.Money(a.Income), customerSince = a.CustomerSince },
                };
                contacts.AddRange(sc.Related.Select(r => (object)new { r.Id, name = r.Name, relationship = r.Relationship?.ToLowerInvariant(), restricted = true, details = "Hidden — your security role doesn't include this record" }));
                contacts.AddRange(sc.PossibleMatches.Select(m => (object)new { m.Id, name = m.Name, born = m.Born, place = m.Place, relationship = "possible match (name only)", m.Verdict }));
                result = new { contacts };
                summary = $"{contacts.Count} contacts{(sc.Related.Count > 0 ? $" · {sc.Related.Count} restricted" : "")}";
                break;
            default:
                Log(s, "dataverse_query", $"dataverse.query({Brief(table)})", "unknown table", ctx, ok: false);
                return new { error = $"Unknown table '{table}'.", tables = new[] { "uw_case", "uw_request_item", "policy", "other_policy", "application", "group_cover", "claims", "disclosure", "decision", "ai_recommendation", "note", "task", "treaty", "contact" } };
        }
        var shown = string.IsNullOrWhiteSpace(filter) || label.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase) ? "" : " · " + Brief(filter, 24);
        Log(s, "dataverse_query", $"dataverse.query({label}{shown})", summary, ctx);
        return result;
    }

    public object Create(DeskState s, string? table, int? n, string? title, string? kind, string? basis, string? summary, ToolCtx ctx)
    {
        var sc = s.Sc;
        var t = (table ?? "").Trim().ToLowerInvariant().Replace(" ", "_");
        switch (t)
        {
            case "ai_recommendation" or "recommendation":
            {
                var id = s.ReserveRecId(ctx.RunId);
                Log(s, "dataverse_create", $"dataverse.create(recommendation {id})", "created", ctx);
                return new { created = true, table = "ai_recommendation", id, note = "Stored with the model, prompt version, sources and tool calls; a person accepts or changes it." };
            }
            case "uw_request_item" or "item" or "decision_item":
            {
                if (n is null)
                {
                    Log(s, "dataverse_create", "dataverse.create(UW item)", "refused: no item number", ctx, ok: false);
                    return new { created = false, error = $"Give the item number n (1–{sc.Items.Count}) matching the request line." };
                }
                try
                {
                    var item = s.UpsertItem(n.Value, title, kind, basis, fromAgent: ctx.AgentKey is not null || ctx.Mode == "live");
                    Log(s, "dataverse_create", $"dataverse.create(UW item {item.N} · {Brief(item.Title, 34)})", "created", ctx);
                    return new { created = true, table = "uw_request_item", item.N, item.Title, item.Kind, item.Basis, item.RuleSet };
                }
                catch (ArgumentException ex)
                {
                    Log(s, "dataverse_create", $"dataverse.create(UW item {n})", "refused", ctx, ok: false);
                    return new { created = false, error = ex.Message };
                }
            }
            case "note" or "notes":
                Log(s, "dataverse_create", $"dataverse.create(note{(sc.NoteTo is { } to ? $" → {to.Record}" : "")})", "refused: needs the underwriter's approval", ctx, ok: false);
                return new { created = false, error = "Notes to another record are created when the underwriter approves them. Put the note in your recommendation instead." };
            case "task" or "tasks":
                Log(s, "dataverse_create", "dataverse.create(task)", "refused: needs a person's decision", ctx, ok: false);
                return new { created = false, error = "Tasks are created when a person decides the item. Put the follow-up in your recommendation instead." };
            default:
                Log(s, "dataverse_create", $"dataverse.create({Brief(table)})", "refused", ctx, ok: false);
                return new { created = false, error = $"Agents can create 'ai_recommendation' and 'uw_request_item' rows only (not '{table}')." };
        }
    }

    public object SearchDecisions(DeskState s, string? topic, ToolCtx ctx)
    {
        var t = DeskSeed.TopicFor(topic)
            ?? (s.Sc.Items.FirstOrDefault(i => i.Topic.Length > 0) is { } it ? DeskSeed.Topic(it.Topic) : DeskSeed.Topics[0]);
        var list = DeskSeed.Decisions(t.Key);
        var counts = list.GroupBy(d => d.Outcome).Select(g => new { outcome = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToList();
        Log(s, "dataverse_search", $"dataverse.search(similar decisions · {t.Query})", $"{list.Count}", ctx);
        return new
        {
            topic = t.Title, books = new[] { Books.Northvale, Books.Caldova }, years = t.Years, total = list.Count, counts,
            decisions = list.Select(d => new { d.Case, d.Year, d.Book, d.Outcome, d.Summary }),
        };
    }

    // ── Document store (screened working copies) ────────────────────────────

    public object ListDocuments(DeskState s, string? caseNumber, ToolCtx ctx)
    {
        var sc = s.Sc;
        var docs = sc.Documents.Select(d =>
        {
            var screened = s.IsScreened(d.Id);
            var withheld = s.Redactions().Where(r => r.DocumentId == d.Id).Sum(r => r.Passages);
            return new { d.Id, d.FileName, d.Title, d.Type, pages = d.Pages.Count, received = DeskFmt.Date(d.Received), d.Source, screened, passagesWithheld = screened ? withheld : (int?)null };
        }).ToList();
        Log(s, "documents_list", $"documents.list({sc.CaseNumber})", $"{docs.Count} files", ctx);
        return new { caseNumber = sc.CaseNumber, documents = docs, rule = "Every document is screened for genetic test content before any person or AI reads it." };
    }

    public object ReadDocument(DeskState s, string? documentId, ToolCtx ctx)
    {
        var sc = s.Sc;
        var doc = sc.DocumentOrNull(documentId);
        if (doc is null)
        {
            Log(s, "documents_read", $"documents.read({Brief(documentId)})", "not found", ctx, ok: false);
            return new { error = $"No document '{documentId}' on {sc.CaseNumber}.", documents = sc.Documents.Select(d => new { d.Id, d.FileName }) };
        }
        if (!s.IsScreened(doc.Id))
        {
            Log(s, "documents_read", $"documents.read({doc.FileName})", "refused: not screened yet", ctx, ok: false);
            return new { error = $"{doc.FileName} hasn't been through the genetic screen yet. Run screen_genetic first — no person or AI reads a file before it's screened." };
        }
        var redactions = s.Redactions().Where(r => r.DocumentId == doc.Id).ToList();
        var pages = doc.Pages.Select(p => new { page = p.Number, text = WorkingCopy(p.Text, redactions.FirstOrDefault(r => r.Page == p.Number)) }).ToList();
        Log(s, "documents_read", $"documents.read({doc.FileName}, {(redactions.Count > 0 ? "redacted copy" : "working copy")})", DeskFmt.Plural(doc.Pages.Count, "page"), ctx);
        return new { doc.Id, doc.FileName, doc.Title, doc.Type, received = DeskFmt.Date(doc.Received), copy = redactions.Count > 0 ? "redacted working copy" : "working copy", pages, cite = $"Cite as \"{doc.Cite} p.N\"" };
    }

    /// <summary>The screened working copy of a page: genetic test passages replaced by a marker.</summary>
    public static string WorkingCopy(string text, Redaction? r) =>
        r is null ? text : string.Join(" ", Sentences(text).Select(x => GeneticPattern.IsMatch(x) ? $"[Passage withheld — {r.Category} · Audit {r.AuditId}]" : x));

    public object ScreenGenetic(DeskState s, string? documentId, ToolCtx ctx)
    {
        var sc = s.Sc;
        var doc = sc.DocumentOrNull(documentId);
        if (doc is null)
        {
            Log(s, "screen_genetic", $"screen.genetic({Brief(documentId)})", "not found", ctx, ok: false);
            return new { error = $"No document '{documentId}' on {sc.CaseNumber}.", documents = sc.Documents.Select(d => new { d.Id, d.FileName }) };
        }
        if (s.IsScreened(doc.Id))
        {
            var prior = s.Redactions().Where(r => r.DocumentId == doc.Id).ToList();
            Log(s, "screen_genetic", $"screen.genetic({doc.FileName})", prior.Count == 0 ? "already screened · clear" : $"already screened · {prior.Sum(p => p.Passages)} redaction", ctx);
            return new { doc.Id, doc.FileName, alreadyScreened = true, redactions = prior.Select(p => new { p.Page, p.Category, p.Passages, p.AuditId }) };
        }

        Redaction? redaction = null;
        foreach (var page in doc.Pages)
        {
            var hits = Sentences(page.Text).Count(x => GeneticPattern.IsMatch(x));
            if (hits == 0) continue;
            redaction = new Redaction(sc.AuditId, doc.Id, doc.Title, doc.FileName, page.Number, "predictive genetic test content", hits, s.Now(), ctx.Actor);
            break;
        }
        s.MarkScreened(doc.Id, redaction);
        Log(s, "screen_genetic", $"screen.genetic({doc.FileName})", redaction is null ? "clear" : $"{redaction.Passages} redaction", ctx);
        return redaction is null
            ? new { doc.Id, doc.FileName, screened = true, redactions = Array.Empty<object>(), workingCopy = "same as the original" }
            : (object)new
            {
                doc.Id, doc.FileName, screened = true,
                redactions = new[] { new { redaction.Page, redaction.Category, redaction.Passages, redaction.AuditId } },
                workingCopy = "redacted — the passage is removed before any person or AI reads the file",
                original = "kept unchanged in the secured store (no tool returns it)",
            };
    }

    // ── Manuals and the rules engine ────────────────────────────────────────

    public object LookupRule(DeskState s, string? ruleId, ToolCtx ctx)
    {
        var rule = DeskRules.Lookup(ruleId);
        if (rule is null)
        {
            Log(s, "manual_lookup", $"manual.lookup({Brief(ruleId)})", "not found", ctx, ok: false);
            return new { error = $"No rule '{ruleId}'.", rules = DeskRules.AllRules.Select(r => r.Id) };
        }
        var parts = rule.Id.Split(" · ");
        Log(s, "manual_lookup", parts.Length == 2 ? $"manual.lookup({parts[0]}, {parts[1]})" : $"manual.lookup({rule.Id})", "1 rule", ctx);
        return new { rule.Id, source = rule.Clause, rule.Text, rule.Book, rule.Version };
    }

    private static object ContractView(ContractResult c, string kind) => new
    {
        ruleSet = c.RuleSet, version = c.Version, effective = DeskFmt.Date(c.Effective), kind,
        checks = c.Checks.Select(x => new { x.Id, x.Clause, x.Question, x.Result, x.Detail, x.Sub }),
        eligible = c.Eligible, outcome = c.Outcome, detail = c.OutcomeSub,
        underOption = c.RuleSet == DeskRules.GioSet ? DeskFmt.Money(c.UnderOption) : null,
        fullyUnderwritten = c.RuleSet == DeskRules.GioSet ? DeskFmt.Money(c.FullyUnderwritten) : null,
        windowEnds = c.WindowEnds is { } w ? DeskFmt.Date(w) : null,
    };

    public object Evaluate(DeskState s, string? ruleSet, bool? countPending, bool? groupAt50, decimal? increase, ToolCtx ctx)
    {
        var sc = s.Sc;
        var set = (ruleSet ?? "").Trim().ToUpperInvariant();
        var w = new WhatIf(countPending ?? true, groupAt50 ?? false, increase ?? sc.Gio?.Requested ?? 0m);
        if (set.Contains("GIO") || set.Contains("INSURABILITY"))
        {
            if (sc.Gio is null)
            {
                Log(s, "rules_evaluate", $"rules.evaluate({DeskRules.GioSet})", "no option request on this case", ctx, ok: false);
                return new { error = $"{sc.CaseNumber} has no insurability option request.", ruleSets = RuleSetsOnCase(sc) };
            }
            var gio = DeskRules.EvaluateGio(sc, w.Increase);
            s.LogEngineRun(DeskRules.GioSet, DeskRules.GioVersion, $"{gio.Outcome}: {gio.OutcomeSub}", ctx.Actor);
            Log(s, "rules_evaluate", $"rules.evaluate({DeskRules.GioSet}, {DeskRules.GioVersion}){(gio.Eligible ? " ✓" : "")}", gio.Outcome, ctx);
            return ContractView(gio, "contractual — if all pass, the increase must be granted");
        }
        if (set.Contains("REIN"))
        {
            if (sc.Reinstatement is null)
            {
                Log(s, "rules_evaluate", $"rules.evaluate({DeskRules.ReinSet})", "no reinstatement on this case", ctx, ok: false);
                return new { error = $"{sc.CaseNumber} isn't a reinstatement.", ruleSets = RuleSetsOnCase(sc) };
            }
            var rein = DeskRules.EvaluateReinstatement(sc);
            s.LogEngineRun(DeskRules.ReinSet, DeskRules.ReinVersion, $"{rein.Outcome}: {rein.OutcomeSub}", ctx.Actor);
            Log(s, "rules_evaluate", $"rules.evaluate({DeskRules.ReinSet}, {DeskRules.ReinVersion}){(rein.Eligible ? " ✓" : "")}", rein.Outcome, ctx);
            return ContractView(rein, "contractual — if all pass, the policy can be reinstated (the terms are underwritten on the personal statement)");
        }
        if (set.Contains("ALT") || set.Contains("CANCEL") || set.Contains("REDUC"))
        {
            if (sc.Alteration is null)
            {
                Log(s, "rules_evaluate", $"rules.evaluate({DeskRules.AltSet})", "no reduction or cancellation on this case", ctx, ok: false);
                return new { error = $"{sc.CaseNumber} doesn't reduce or cancel cover.", ruleSets = RuleSetsOnCase(sc) };
            }
            var alt = DeskRules.EvaluateAlteration(sc);
            s.LogEngineRun(DeskRules.AltSet, DeskRules.AltVersion, $"{alt.Outcome}: {alt.OutcomeSub}", ctx.Actor);
            Log(s, "rules_evaluate", $"rules.evaluate({DeskRules.AltSet}, {DeskRules.AltVersion})", alt.Outcome, ctx);
            return ContractView(alt, "contractual — the owner can reduce or cancel cover; the replacement check (ALT-04) is a group guideline");
        }

        var guidelines = set.Length == 0 || set.Contains("GUIDE") || set.Contains("FIN") || set.Contains("EXP") || set.Contains("TRT") || set.Contains("TREATY");
        if (!guidelines)
        {
            var j = DeskRules.Judgement(sc, set);
            if (j is null)
            {
                Log(s, "rules_evaluate", $"rules.evaluate({Brief(ruleSet, 20)})", "no facts for this rule set on the case", ctx, ok: false);
                return new { error = $"Rule set '{ruleSet}' doesn't apply to {sc.CaseNumber}.", ruleSets = RuleSetsOnCase(sc) };
            }
            s.LogEngineRun(j.RuleSet, j.Version, j.BookOutcome, ctx.Actor);
            Log(s, "rules_evaluate", $"rules.evaluate({j.RuleSet}, {j.Version})", j.BookOutcome, ctx);
            return new
            {
                ruleSet = j.RuleSet, version = j.Version, kind = "judgement — the manual informs the underwriter's decision",
                inputs = j.Inputs.Select(i => new { i.Input, i.Value, i.Source }),
                northvale = new { rule = j.BookRule, outcome = j.BookOutcome },
                caldova = new { rule = j.OtherRule, outcome = j.OtherOutcome },
            };
        }

        var g = DeskRules.EvaluateGuidelines(sc, w, s);
        s.LogEngineRun("EXP-01 · FIN-NV-03 · TRT-NV-2012", "v1.0 · v3.0 · v6", $"{g.Outcome}: {g.OutcomeSub}", ctx.Actor);
        Log(s, "rules_evaluate", $"rules.evaluate(FIN-NV-03, {DeskRules.FinNorthvaleLive.Version})",
            g.Over > 0 ? $"over by {DeskFmt.Compact(g.Over)}" : g.TreatyInside ? "within" : $"within · {DeskFmt.Compact(g.AboveTreaty)} above the treaty limit", ctx);
        return new
        {
            ruleSets = new[] { "EXP-01 v1.0", $"FIN-NV {DeskRules.FinNorthvaleLive.Version}", "TRT-NV-2012 v6" }, kind = "guidelines — inform the underwriter, don't override the contract",
            totalLifeCover = DeskFmt.Money(g.Exposure.Total), totalCompact = DeskFmt.Compact(g.Exposure.Total),
            sources = g.Exposure.Sources.Select(x => new { x.Label, x.Book, amount = DeskFmt.Money(x.Amount), x.Source, counted = x.Counted }),
            multiple = $"{g.Multiple} × income", limit = DeskFmt.Money(g.Limit), limitCompact = DeskFmt.Compact(g.Limit),
            over = DeskFmt.Money(g.Over), overCompact = DeskFmt.Compact(g.Over),
            northvaleTotal = DeskFmt.Money(g.Exposure.NorthvaleTotal), treatyAutomaticLimit = DeskFmt.Money(DeskSeed.TreatyNorthvale.AutoLimit), insideTreaty = g.TreatyInside,
            aboveTreaty = DeskFmt.Money(g.AboveTreaty), aboveTreatyCompact = DeskFmt.Compact(g.AboveTreaty),
            checks = g.Checks.Select(c => new { c.Id, c.Clause, c.Question, c.Result, c.Detail, c.Sub }),
            outcome = g.Outcome, detail = g.OutcomeSub,
        };
    }

    // ── Rules studio ────────────────────────────────────────────────────────

    public object GetRuleSet(DeskState s, string? ruleSetId, ToolCtx ctx)
    {
        var studio = s.Studio;
        var id = (ruleSetId ?? "FIN-NV").Trim().ToUpperInvariant();
        Log(s, "rules_getRuleSet", $"rules.getRuleSet({id})", "1 rule set", ctx);
        if (id.StartsWith("FIN"))
        {
            object Table(FinTable t) => new { t.RuleSetId, t.Version, t.Status, t.Since, bands = t.Bands.Select(b => new { b.Band, multiple = $"{b.Multiple} ×", b.Source, b.Note }) };
            return new
            {
                live = Table(DeskRules.FinNorthvaleLive), draft = studio.Draft is null ? null : Table(studio.Draft), caldova = Table(DeskRules.FinCaldova),
                status = studio.RuleStatus, draftedBy = studio.DraftBy, proposedEffective = DeskFmt.Date(DeskSeed.ProposedEffective), appliesTo = "new requests only",
            };
        }
        var set = DeskRules.RuleSets(studio).FirstOrDefault(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        return set is null ? new { error = $"No rule set '{ruleSetId}'." } : new { set.Id, set.Name, set.Scope, set.Version, rules = set.Rules.Select(r => new { r.Id, r.Clause, r.Text }) };
    }

    public object RunTests(DeskState s, ToolCtx ctx)
    {
        var studio = s.Studio;
        if (studio.Draft is null)
        {
            Log(s, "rules_runTests", "rules.runTests(FIN-NV)", "no draft", ctx, ok: false);
            return new { error = "There's no draft to test. The rules owner creates the draft first." };
        }
        var run = DeskRules.RunTests(studio.Draft, DateTimeOffset.UtcNow);
        studio.SetTests(run);
        Log(s, "rules_runTests", $"rules.runTests(FIN-NV, {studio.Draft.Version})", $"{run.Passed} of {run.Total} pass", ctx);
        return new
        {
            version = studio.Draft.Version, passed = run.Passed, total = run.Total,
            existing = run.Results.Count(r => r.Test.Origin.StartsWith("Existing")), suggestedByAi = run.Results.Count(r => !r.Test.Origin.StartsWith("Existing")),
            failures = run.Results.Where(r => !r.Pass).Select(r => new { r.Test.Id, r.Test.Name, expected = r.Test.Expected, actual = r.Actual }),
        };
    }

    public object Simulate(DeskState s, ToolCtx ctx)
    {
        var studio = s.Studio;
        if (studio.Draft is null)
        {
            Log(s, "rules_simulate", "rules.simulate(FIN-NV)", "no draft", ctx, ok: false);
            return new { error = "There's no draft to simulate." };
        }
        var sim = DeskRules.Simulate(DeskRules.FinNorthvaleLive, studio.Draft, DateTimeOffset.UtcNow);
        studio.SetSimulation(sim);
        Log(s, "rules_simulate", $"rules.simulate(FIN-NV, {studio.Draft.Version})", $"{sim.Changes.Count} open cases change", ctx);
        return new
        {
            version = sim.Version, decisionsReRun = sim.DecisionsRerun, pastDecisionsThatWouldDiffer = sim.DecisionsChanged, openCases = sim.OpenCases,
            openCasesThatChange = sim.Changes.Count, changes = sim.Changes.Select(c => new { c.Case, c.Life, now = c.Now, draft = c.Draft }),
            runsAs = GraceRole,
        };
    }

    // ── Northvale policy admin ──────────────────────────────────────────────

    public object GetPolicy(DeskState s, string? policyNumber, ToolCtx ctx)
    {
        var sc = s.Sc;
        if (!string.IsNullOrWhiteSpace(policyNumber) && sc.OtherPolicies.FirstOrDefault(o => o.Number.Equals(policyNumber.Trim(), StringComparison.OrdinalIgnoreCase)) is { } other)
        {
            Log(s, "admin_getPolicy", $"admin.getPolicy({other.Number})", $"not in this system ({other.Book})", ctx, ok: false);
            return new { error = $"{other.Number} is a {other.Book} policy: the Northvale admin system doesn't hold it. Use dataverse_query with table \"other_policy\"." };
        }
        Log(s, "admin_getPolicy", $"admin.getPolicy({sc.Policy.Number})", "1 policy", ctx);
        return PolicyView(s);
    }

    private static object PolicyView(DeskState s)
    {
        var sc = s.Sc;
        var p = s.CurrentPolicy;
        var adv = sc.AdviserById(p.AdviserId) ?? sc.Adviser;
        return new
        {
            p.Number, p.Book, p.Product, p.Status, statusNote = p.StatusNote, issued = DeskFmt.Date(p.Issued), adviser = $"{adv.Name}, {adv.Practice}",
            benefits = p.Benefits.Select(b => new { b.Name, sumInsured = DeskFmt.Money(b.SumInsured), terms = b.Terms.Select(x => x.Text) }),
            guaranteedInsurabilityOption = $"{p.GioLimit} · {p.GioTerms}", treaty = p.TreatyId,
            beneficiary = p.BeneficiaryIds.Count == 0 ? "none nominated" : $"{DeskFmt.Plural(p.BeneficiaryIds.Count, "nominated beneficiary", "nominated beneficiaries")} (restricted record)",
            reinstatement = sc.Reinstatement is { } r
                ? new { lapsed = DeskFmt.Date(r.LapsedOn), reason = r.LapseReason, unpaidPremiumsPaid = DeskFmt.Money(r.ArrearsPaid), paidOn = DeskFmt.Date(r.ArrearsPaidOn), reinstateBy = DeskFmt.Date(r.LapsedOn.AddMonths(DeskRules.ReinstateMonths)) }
                : null,
            interestNoted = sc.Alteration?.InterestNoted ?? "none",
            nextPremiumDue = sc.Alteration is { } a ? DeskFmt.Date(a.NextPremiumDue) : null,
        };
    }

    /// <summary>Sends the variation to the Northvale admin system once a person has decided every item.</summary>
    public object SendVariation(DeskState s, string? caseNumber, ToolCtx ctx)
    {
        var sc = s.Sc;
        var items = s.Items();
        if (s.Variation is { } done)
        {
            Log(s, "admin_sendVariation", $"admin.sendVariation({sc.CaseNumber})", $"already sent · {done.Id}", ctx);
            return new { sent = true, alreadySent = true, variation = done.Id, done.Summary, lines = done.Lines };
        }
        if (items.Count < sc.Items.Count || items.Any(i => !i.Decided))
        {
            var waiting = items.FirstOrDefault(i => i.AwaitingCoSign);
            var error = waiting is not null
                ? $"Not sent: item {waiting.N} is waiting for {waiting.Decision!.CoSignNeeded}'s co-signature. A person with the authority decides every item before the admin system changes."
                : $"Not sent: {items.Count(i => i.Decided)} of {sc.Items.Count} items are decided. A person decides every item before the admin system changes.";
            Log(s, "admin_sendVariation", $"admin.sendVariation({sc.CaseNumber})", "refused: decisions outstanding", ctx, ok: false);
            return new { sent = false, error };
        }

        var (updated, lines) = ApplyDecisions(s);
        var summary = $"{(sc.Reinstatement is null ? "Variation" : "Reinstatement and variation")} to {sc.Policy.Number} accepted by the Northvale admin system";
        var variation = new VariationRecord(sc.VariationId, s.Now(), summary, lines, ctx.Actor);
        s.ApplyVariation(variation, updated);
        var answers = sc.AlterationDisclosure.Answers.Count;
        Log(s, "admin_sendVariation", $"admin.sendVariation({sc.CaseNumber})", variation.Id, ctx);
        Log(s, "dataverse_create", $"dataverse.create(disclosure answers · {answers} rows)", "stored with wording and duty", ctx);
        return new { sent = true, variation = variation.Id, variation.Summary, lines, disclosureAnswers = $"{answers} rows stored with the exact wording and the duty that applied" };
    }

    /// <summary>The policy after the decisions on the case, and the variation's lines (also used to preview the variation before it's sent).</summary>
    public static (DeskPolicy Policy, List<string> Lines) ApplyDecisions(DeskState s)
    {
        var sc = s.Sc;
        var policy = sc.Policy;
        var lines = new List<string>();
        foreach (var item in s.Items())
        {
            var d = item.Decision;
            if (d is null) continue;
            var line = sc.ItemOrNull(item.N);
            var option = line?.Option(d.Outcome);
            if (option is null)
            {
                lines.Add($"Item {item.N}: {d.Outcome}");
                continue;
            }
            if (option.Apply is not null) policy = option.Apply(policy);
            lines.AddRange(option.Variation);
            if (d.ReviewTask && line!.ReviewTaskLine is { } review) lines.Add(review);
        }
        lines.Add("Disclosure answers stored as data with the exact wording and the duty that applied");
        return (policy, lines);
    }
}
