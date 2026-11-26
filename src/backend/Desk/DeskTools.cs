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
/// and the Northvale policy admin system. Every call is security-trimmed to the
/// case's underwriter (or the rules owner) and logged, so the screens can show
/// each agent's tool calls.
/// </summary>
public class DeskTools
{
    public const string SophieRole = "Senior Underwriter · Northvale book · group-wide linked view (summaries)";
    public const string GraceRole = "Rules Owner · rules data and open-case summaries";

    private static readonly Regex GeneticPattern = new(@"\b(predictive\s+genetic|genetic\s+test|genetic\s+testing|cascade[-\s]+testing|gene\s+variant|BRCA\d?|genomic)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly DeskState _s;
    private readonly Dictionary<string, string> _reservedRecIds = new();
    private readonly object _gate = new();

    public DeskTools(DeskState state) => _s = state;

    public DeskState State => _s;

    private void Log(string tool, string display, string result, ToolCtx ctx, bool ok = true) =>
        _s.LogTool(tool, display, result, ctx.RunId, ctx.AgentKey, ctx.Mode, ctx.Actor, ok);

    private static string Brief(string? s, int max = 40) =>
        string.IsNullOrWhiteSpace(s) ? "" : s.Length <= max ? s.Trim() : s[..max].Trim() + "…";

    // ── Dataverse (simulated) ───────────────────────────────────────────────

    public object Search(string? query, ToolCtx ctx)
    {
        var q = (query ?? "").Trim();
        var key = q.ToLowerInvariant();
        var hit = key.Length == 0 || key.Contains("khan") || key.Contains("aisha") || key.Contains("10277") ||
                  key.Contains(DeskSeed.PolicyNumber.ToLowerInvariant()) || key.Contains(DeskSeed.ApplicationNumber.ToLowerInvariant()) || key.Contains("same life") || key.Contains("linked");
        if (!hit)
        {
            Log("dataverse_search", $"dataverse.search({Brief(q)})", "0 records", ctx);
            return new { query = q, records = Array.Empty<object>(), runsAs = SophieRole };
        }

        var a = DeskSeed.Aisha;
        var life = _s.CurrentPolicy.Benefits.First(b => b.Name == "Life").SumInsured;
        var records = new List<object>
        {
            new { table = "contact", id = a.Id, name = a.Name, dateOfBirth = DeskFmt.Date(a.DateOfBirth), book = "Both books", relationship = "life insured", match = "name and date of birth" },
            new { table = "policy", id = DeskSeed.PolicyNumber, book = Books.Northvale, relationship = "insured · owner", summary = $"In force since {DeskFmt.ShortYear(DeskSeed.Policy.Issued)} · life {DeskFmt.Money(life)} · TPD · trauma · adviser {DeskSeed.Moretti.Name}" },
            new { table = "application", id = DeskSeed.ApplicationNumber, book = Books.Caldova, relationship = "life insured · pending", created = DeskFmt.Date(DeskSeed.ApplicationLodged),
                  summary = $"Life {DeskFmt.Money(DeskSeed.Application.Life)} · {DeskSeed.Application.Route} · lodged {DeskFmt.Date(DeskSeed.ApplicationLodged)} by {DeskSeed.Nair.Name} ({DeskSeed.Nair.Practice}, {DeskSeed.Nair.Relationship})" },
            new { table = "group_cover", id = DeskSeed.Group.Id, book = Books.Caldova, relationship = "member", summary = $"{DeskSeed.Group.Fund} · default death and TPD {DeskFmt.Money(DeskSeed.Group.DeathTpd)} · {DeskSeed.Group.Extra} · member since {DeskSeed.Group.MemberSince}" },
            new { table = "claim", id = DeskSeed.Claim.Id, book = Books.Caldova, relationship = "claimant", summary = $"{DeskSeed.Claim.Type} {DeskSeed.Claim.Year} · {DeskSeed.Claim.Status} · {DeskSeed.Claim.Duration} · {DeskSeed.Claim.Cause} · summary only (medical file restricted)" },
            new { table = "contact", id = DeskSeed.Omar.Id, book = "Both books", relationship = "spouse · beneficiary on the Northvale policy", restricted = true, details = "Hidden — your security role doesn't include this record" },
            new { table = "adviser", id = DeskSeed.Moretti.Id, name = DeskSeed.Moretti.Name, practice = DeskSeed.Moretti.Practice, book = Books.Northvale, relationship = $"adviser {DeskSeed.Moretti.Relationship}" },
            new { table = "adviser", id = DeskSeed.Nair.Id, name = DeskSeed.Nair.Name, practice = DeskSeed.Nair.Practice, book = Books.Caldova, relationship = $"adviser · {DeskSeed.Nair.Relationship}" },
            new { table = "account", id = DeskSeed.Employer.Id, name = DeskSeed.Employer.Name, relationship = $"employer since {DeskSeed.Employer.Since}" },
        };
        Log("dataverse_search", $"dataverse.search({(q.Length == 0 ? "Aisha Khan" : Brief(q))} · both books)", $"{records.Count} records · 1 restricted", ctx);
        return new
        {
            query = q, searchedBooks = new[] { Books.Northvale, Books.Caldova }, runsAs = SophieRole, records,
            note = "Restricted records show that they exist, not what's in them. Dataverse security applies to search, the map and agents alike.",
        };
    }

    public object Query(string? table, string? filter, ToolCtx ctx)
    {
        var t = (table ?? "").Trim().ToLowerInvariant().Replace(" ", "_");
        object result;
        string summary;
        string label;
        switch (t)
        {
            case "uw_case" or "case" or "alteration_request" or "request":
                label = "UW case";
                result = new
                {
                    caseNumber = DeskSeed.CaseNumber, type = "Alteration request", policy = DeskSeed.PolicyNumber, book = Books.Northvale,
                    received = DeskFmt.Date(DeskSeed.Received), from = $"{DeskSeed.Moretti.Name}, {DeskSeed.Moretti.Practice}",
                    lifeInsured = DeskSeed.Aisha.Name, age = DeskRules.AishaAge, declaredIncome = DeskFmt.Money(DeskSeed.Aisha.Income),
                    requestLines = DeskSeed.RequestLines.Select(l => new { l.N, request = l.Short }),
                    qualifyingEvent = $"Home purchase, settled {DeskFmt.Date(DeskSeed.HomeSettled)} (contract of sale)",
                    documents = DeskSeed.Documents.Select(d => new { d.Id, d.FileName, d.ShortName, pages = d.Pages.Count }),
                    linkedRecords = new[] { DeskSeed.ApplicationNumber, DeskSeed.Group.Id, DeskSeed.Claim.Id },
                    items = _s.Items().Select(i => new { i.N, i.Title, i.Kind, status = i.Decided ? $"Decided: {i.Decision!.Outcome}" : "Open" }),
                };
                summary = "1 case";
                break;
            case "uw_request_item" or "item" or "items" or "decision_item":
                label = "UW items";
                var items = _s.Items();
                result = new { caseNumber = DeskSeed.CaseNumber, items = items.Select(i => new { i.N, i.Title, i.Kind, i.Basis, i.RuleSet, decision = i.Decision?.Outcome }) };
                summary = $"{items.Count} items";
                break;
            case "policy" or "policies":
                label = "policy";
                result = PolicyView();
                summary = "1 policy";
                break;
            case "application" or "applications":
                label = "applications · same life";
                result = new
                {
                    DeskSeed.Application.Number, DeskSeed.Application.Book, life = DeskFmt.Money(DeskSeed.Application.Life), DeskSeed.Application.Status,
                    DeskSeed.Application.Route, lodged = DeskFmt.Date(DeskSeed.Application.Lodged), adviser = $"{DeskSeed.Nair.Name}, {DeskSeed.Nair.Practice}",
                    decision = "Not yet decided (discretionary new business, with a Caldova Life underwriter)",
                    exposureNoteShared = _s.ExposureShared,
                };
                summary = "1 pending";
                break;
            case "group_cover" or "group":
                label = "group cover";
                result = new { DeskSeed.Group.Id, DeskSeed.Group.Fund, insurer = Books.Caldova, defaultDeathAndTpd = DeskFmt.Money(DeskSeed.Group.DeathTpd), DeskSeed.Group.Extra, DeskSeed.Group.MemberSince, employer = DeskSeed.Employer.Name };
                summary = "1 policy";
                break;
            case "claim" or "claims":
                label = "claims · same life";
                result = new
                {
                    claims = new[]
                    {
                        new { DeskSeed.Claim.Id, DeskSeed.Claim.Book, DeskSeed.Claim.Type, DeskSeed.Claim.Year, DeskSeed.Claim.Status, DeskSeed.Claim.Duration, DeskSeed.Claim.Cause, DeskSeed.Claim.Summary, medicalFile = "restricted — not available to this role" },
                    },
                    runsAs = SophieRole,
                };
                summary = "1 summary";
                break;
            case "disclosure" or "disclosure_answer" or "disclosures":
                label = "disclosure answers";
                result = new
                {
                    sets = new[] { DeskSeed.OriginalDisclosure, DeskSeed.AlterationDisclosure }.Select(d => new
                    {
                        d.Title, date = DeskFmt.Date(d.Date), duty = d.Duty, questions = d.Questions, d.Note,
                        answers = d.Answers.Select(x => new { question = x.Question, answer = x.Answer }),
                    }),
                };
                summary = "2 sets";
                break;
            case "decision" or "decisions":
                label = "decisions";
                var decided = _s.Items().Where(i => i.Decided).ToList();
                result = new { decisions = decided.Select(i => new { item = i.N, i.Title, i.Decision!.Outcome, aiSuggestion = i.Decision.AiSuggestion, agrees = i.Decision.AgreesWithAi, reason = i.Decision.Reason, decidedBy = i.Decision.By, reviewTask = i.Decision.ReviewTask }) };
                summary = $"{decided.Count} of {_s.Items().Count} decided";
                break;
            case "ai_recommendation" or "recommendation" or "recommendations":
                label = "AI recommendations";
                var recs = _s.Recs();
                result = new { recommendations = recs.Select(r => new { r.Id, r.Task, r.Item, agent = r.AgentName, r.Status, r.DecidedBy }) };
                summary = $"{recs.Count} recommendations";
                break;
            case "note" or "notes":
                label = "notes";
                var notes = _s.Notes();
                result = new { notes = notes.Select(n => new { n.Id, n.To, n.Text, n.By }) };
                summary = $"{notes.Count} notes";
                break;
            case "treaty" or "treaties":
                label = "treaties";
                result = new[] { DeskSeed.TreatyNorthvale, DeskSeed.TreatyCaldova }.Select(x => new { x.Id, x.Name, x.Book, x.Reinsurer, retention = DeskFmt.Money(x.Retention), automaticLimit = DeskFmt.Money(x.AutoLimit), x.Version });
                summary = "2 treaties";
                break;
            case "contact" or "contacts" or "person":
                label = "contacts";
                var a = DeskSeed.Aisha;
                result = new
                {
                    contacts = new object[]
                    {
                        new { a.Id, a.Name, dateOfBirth = DeskFmt.Date(a.DateOfBirth), age = DeskRules.AishaAge, suburb = $"{a.Suburb} {a.State}", a.Occupation, declaredIncome = DeskFmt.Money(a.Income), customerSince = a.CustomerSince },
                        new { DeskSeed.Omar.Id, name = DeskSeed.Omar.Name, relationship = "spouse", restricted = true, details = "Hidden — your security role doesn't include this record" },
                    },
                };
                summary = "2 contacts · 1 restricted";
                break;
            default:
                Log("dataverse_query", $"dataverse.query({Brief(table)})", "unknown table", ctx, ok: false);
                return new { error = $"Unknown table '{table}'.", tables = new[] { "uw_case", "uw_request_item", "policy", "application", "group_cover", "claims", "disclosure", "decision", "ai_recommendation", "note", "treaty", "contact" } };
        }
        var shown = string.IsNullOrWhiteSpace(filter) || label.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase) ? "" : " · " + Brief(filter, 24);
        Log("dataverse_query", $"dataverse.query({label}{shown})", summary, ctx);
        return result;
    }

    public object Create(string? table, int? n, string? title, string? kind, string? basis, string? summary, ToolCtx ctx)
    {
        var t = (table ?? "").Trim().ToLowerInvariant().Replace(" ", "_");
        switch (t)
        {
            case "ai_recommendation" or "recommendation":
            {
                string id;
                lock (_gate)
                {
                    if (ctx.RunId is not null && _reservedRecIds.TryGetValue(ctx.RunId, out var existing)) id = existing;
                    else
                    {
                        id = _s.NextRecId();
                        if (ctx.RunId is not null) _reservedRecIds[ctx.RunId] = id;
                    }
                }
                Log("dataverse_create", $"dataverse.create(AI recommendation {id})", "created", ctx);
                return new { created = true, table = "ai_recommendation", id, note = "Stored with the model, prompt version, sources and tool calls; a person accepts or changes it." };
            }
            case "uw_request_item" or "item" or "decision_item":
            {
                if (n is null)
                {
                    Log("dataverse_create", "dataverse.create(UW item)", "refused: no item number", ctx, ok: false);
                    return new { created = false, error = "Give the item number n (1–3) matching the request line." };
                }
                try
                {
                    var item = _s.UpsertItem(n.Value, title, kind, basis, fromAgent: ctx.AgentKey is not null || ctx.Mode == "live");
                    Log("dataverse_create", $"dataverse.create(UW item {item.N} · {Brief(item.Title, 34)})", "created", ctx);
                    return new { created = true, table = "uw_request_item", item.N, item.Title, item.Kind, item.Basis, item.RuleSet };
                }
                catch (ArgumentException ex)
                {
                    Log("dataverse_create", $"dataverse.create(UW item {n})", "refused", ctx, ok: false);
                    return new { created = false, error = ex.Message };
                }
            }
            case "note" or "notes":
                Log("dataverse_create", $"dataverse.create(note → {DeskSeed.ApplicationNumber})", "refused: needs the underwriter's approval", ctx, ok: false);
                return new { created = false, error = "Notes to another case are created when the underwriter approves the action. Put the note in your recommendation instead." };
            default:
                Log("dataverse_create", $"dataverse.create({Brief(table)})", "refused", ctx, ok: false);
                return new { created = false, error = $"Agents can create 'ai_recommendation' and 'uw_request_item' rows only (not '{table}')." };
        }
    }

    /// <summary>The recommendation id an agent reserved with dataverse_create during a run, if any.</summary>
    public string? ReservedRecId(string runId)
    {
        lock (_gate) return _reservedRecIds.TryGetValue(runId, out var id) ? id : null;
    }

    public void ClearReservations()
    {
        lock (_gate) _reservedRecIds.Clear();
    }

    public object SearchDecisions(string? topic, ToolCtx ctx)
    {
        var t = (topic ?? "").ToLowerInvariant();
        var build = t.Contains("build") || t.Contains("bmi") || t.Contains("weight") || t.Contains("loading");
        var list = build ? DeskSeed.PastBuildDecisions : DeskSeed.PastDecisions;
        var counts = list.GroupBy(d => d.Outcome).Select(g => new { outcome = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToList();
        var years = $"{list.Min(d => d.Year)}–{list.Max(d => d.Year) % 100:D2}";
        Log("dataverse_search", $"dataverse.search(similar decisions{(build ? " · build loading" : "")})", $"{list.Count}", ctx);
        return new
        {
            topic = build ? "Build loading reviews after weight loss" : "Lumbar spine exclusion reviews (mechanical back pain)",
            books = new[] { Books.Northvale, Books.Caldova }, years, total = list.Count, counts,
            decisions = list.Select(d => new { d.Case, d.Year, d.Book, d.Outcome, d.Summary }),
        };
    }

    // ── Document store (screened working copies) ────────────────────────────

    public object ListDocuments(string? caseNumber, ToolCtx ctx)
    {
        var docs = DeskSeed.Documents.Select(d =>
        {
            var screened = _s.IsScreened(d.Id);
            var withheld = _s.Redactions().Where(r => r.DocumentId == d.Id).Sum(r => r.Passages);
            return new { d.Id, d.FileName, d.Title, d.Type, pages = d.Pages.Count, received = DeskFmt.Date(d.Received), d.Source, screened, passagesWithheld = screened ? withheld : (int?)null };
        }).ToList();
        Log("documents_list", $"documents.list({caseNumber ?? DeskSeed.CaseNumber})", $"{docs.Count} files", ctx);
        return new { caseNumber = DeskSeed.CaseNumber, documents = docs, rule = "Every document is screened for genetic test content before any person or AI reads it." };
    }

    public object ReadDocument(string? documentId, ToolCtx ctx)
    {
        DeskDocument doc;
        try { doc = DeskSeed.Document(documentId ?? ""); }
        catch (ArgumentException ex)
        {
            Log("documents_read", $"documents.read({Brief(documentId)})", "not found", ctx, ok: false);
            return new { error = ex.Message, documents = DeskSeed.Documents.Select(d => d.Id) };
        }
        if (!_s.IsScreened(doc.Id))
        {
            Log("documents_read", $"documents.read({doc.FileName})", "refused: not screened yet", ctx, ok: false);
            return new { error = $"{doc.FileName} hasn't been through the genetic screen yet. Run screen_genetic first — no person or AI reads a file before it's screened." };
        }
        var redactions = _s.Redactions().Where(r => r.DocumentId == doc.Id).ToList();
        var pages = doc.Pages.Select(p => new { page = p.Number, text = WorkingCopy(p.Text, redactions.FirstOrDefault(r => r.Page == p.Number)) }).ToList();
        Log("documents_read", $"documents.read({doc.FileName}, {(redactions.Count > 0 ? "redacted copy" : "working copy")})", $"{doc.Pages.Count} page{(doc.Pages.Count == 1 ? "" : "s")}", ctx);
        return new { doc.Id, doc.FileName, doc.Title, doc.Type, received = DeskFmt.Date(doc.Received), copy = redactions.Count > 0 ? "redacted working copy" : "working copy", pages, cite = $"Cite as \"{CiteName(doc)} p.N\"" };
    }

    public static string CiteName(DeskDocument d) => d.Id switch
    {
        "DOC-GP" => "GP",
        "DOC-PHYSIO" => "physio",
        "DOC-SPEC" => "specialist",
        "DOC-ALT" => "alteration form",
        "DOC-SALE" => "contract of sale",
        _ => d.ShortName,
    };

    private static string WorkingCopy(string text, Redaction? r)
    {
        if (r is null) return text;
        var sentences = Regex.Split(text, @"(?<=[.!?])\s+");
        return string.Join(" ", sentences.Select(s => GeneticPattern.IsMatch(s) ? $"[Passage withheld — {r.Category} · Audit {r.AuditId}]" : s));
    }

    public object ScreenGenetic(string? documentId, ToolCtx ctx)
    {
        DeskDocument doc;
        try { doc = DeskSeed.Document(documentId ?? ""); }
        catch (ArgumentException ex)
        {
            Log("screen_genetic", $"screen.genetic({Brief(documentId)})", "not found", ctx, ok: false);
            return new { error = ex.Message, documents = DeskSeed.Documents.Select(d => d.Id) };
        }
        if (_s.IsScreened(doc.Id))
        {
            var prior = _s.Redactions().Where(r => r.DocumentId == doc.Id).ToList();
            Log("screen_genetic", $"screen.genetic({doc.FileName})", prior.Count == 0 ? "already screened · clear" : $"already screened · {prior.Sum(p => p.Passages)} redaction", ctx);
            return new { doc.Id, doc.FileName, alreadyScreened = true, redactions = prior.Select(p => new { p.Page, p.Category, p.Passages, p.AuditId }) };
        }

        Redaction? redaction = null;
        foreach (var page in doc.Pages)
        {
            var hits = Regex.Split(page.Text, @"(?<=[.!?])\s+").Count(s => GeneticPattern.IsMatch(s));
            if (hits == 0) continue;
            redaction = new Redaction("AUD-7731", doc.Id, doc.Title, doc.FileName, page.Number, "predictive genetic test content", hits, _s.Now(), ctx.Actor);
            break;
        }
        _s.MarkScreened(doc.Id, redaction);
        Log("screen_genetic", $"screen.genetic({doc.FileName})", redaction is null ? "clear" : $"{redaction.Passages} redaction", ctx);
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

    public object LookupRule(string? ruleId, ToolCtx ctx)
    {
        var rule = DeskRules.Lookup(ruleId);
        if (rule is null)
        {
            Log("manual_lookup", $"manual.lookup({Brief(ruleId)})", "not found", ctx, ok: false);
            return new { error = $"No rule '{ruleId}'.", rules = DeskRules.AllRules.Select(r => r.Id) };
        }
        var parts = rule.Id.Split(" · ");
        Log("manual_lookup", parts.Length == 2 ? $"manual.lookup({parts[0]}, {parts[1]})" : $"manual.lookup({rule.Id})", "1 rule", ctx);
        return new { rule.Id, source = rule.Clause, rule.Text, rule.Book, rule.Version };
    }

    public object Evaluate(string? ruleSet, bool? countPending, bool? groupAt50, decimal? increase, ToolCtx ctx)
    {
        var set = (ruleSet ?? "").Trim().ToUpperInvariant();
        var w = new WhatIf(countPending ?? true, groupAt50 ?? false, increase ?? DeskRules.GioCap);
        if (set.Contains("GIO") || set.Contains("INSURABILITY"))
        {
            var gio = DeskRules.EvaluateGio(w.Increase);
            _s.LogEngineRun(DeskRules.GioSet, DeskRules.GioVersion, $"{gio.Outcome}: {gio.OutcomeSub}", ctx.Actor);
            Log("rules_evaluate", $"rules.evaluate({DeskRules.GioSet}, {DeskRules.GioVersion}){(gio.Eligible ? " ✓" : "")}", gio.Outcome, ctx);
            return new
            {
                ruleSet = DeskRules.GioSet, version = DeskRules.GioVersion, effective = DeskFmt.Date(DeskRules.GioEffective), kind = "contractual — if all pass, the increase must be granted",
                checks = gio.Checks.Select(c => new { c.Id, c.Clause, c.Question, c.Result, c.Detail, c.Sub }),
                outcome = gio.Outcome, detail = gio.OutcomeSub, underOption = DeskFmt.Money(gio.UnderOption), fullyUnderwritten = DeskFmt.Money(gio.FullyUnderwritten),
            };
        }
        if (set.Contains("MSK") || set.Contains("BACK"))
        {
            var m = DeskRules.EvaluateMsk();
            Log("rules_evaluate", "rules.evaluate(MSK, v1.8)", m.NorthvaleOutcome, ctx);
            return new { ruleSet = "MSK", version = "v1.8", yearsSinceLastEpisode = m.YearsSince, currentTreatment = "none", imaging = "none since 2019", fullDuties = true, northvale = new { rule = "NV-2012 · MSK-07", outcome = m.NorthvaleOutcome }, caldova = new { rule = "CL-2023 · MSK-04", outcome = m.CaldovaOutcome } };
        }
        if (set.Contains("BUILD") || set.Contains("BMI"))
        {
            var b = DeskRules.EvaluateBuild();
            Log("rules_evaluate", "rules.evaluate(BUILD, v2.0)", b.NorthvaleOutcome, ctx);
            return new { ruleSet = "BUILD", version = "v2.0", bmi2012 = b.Bmi2012, band2012 = b.Band2012, bmiNow = b.BmiNow, bandNow = b.BandNow, measured = $"GP, {DeskFmt.Date(DeskSeed.GpMeasured)}", northvale = new { rule = "BUILD-NV-02", outcome = b.NorthvaleOutcome }, caldova = new { rule = "CL-2023 · BUILD-01", outcome = b.CaldovaOutcome } };
        }

        var g = DeskRules.EvaluateGuidelines(w, _s);
        _s.LogEngineRun("EXP-01 · FIN-NV-03 · TRT-NV-2012", "v1.0 · v3.0 · v6", $"{g.Outcome}: {g.OutcomeSub}", ctx.Actor);
        Log("rules_evaluate", $"rules.evaluate(FIN-NV-03, {DeskRules.FinNorthvaleLive.Version})", g.Over > 0 ? $"over by {DeskFmt.Compact(g.Over)}" : "within", ctx);
        return new
        {
            ruleSets = new[] { "EXP-01 v1.0", $"FIN-NV {DeskRules.FinNorthvaleLive.Version}", "TRT-NV-2012 v6" }, kind = "guidelines — inform the underwriter, don't override the contract",
            totalLifeCover = DeskFmt.Money(g.Exposure.Total), totalCompact = DeskFmt.Compact(g.Exposure.Total),
            sources = g.Exposure.Sources.Select(s => new { s.Label, s.Book, amount = DeskFmt.Money(s.Amount), s.Source, counted = s.Counted }),
            multiple = $"{g.Multiple} × income", limit = DeskFmt.Money(g.Limit), limitCompact = DeskFmt.Compact(g.Limit),
            over = DeskFmt.Money(g.Over), overCompact = DeskFmt.Compact(g.Over),
            northvaleTotal = DeskFmt.Money(g.Exposure.NorthvaleTotal), treatyAutomaticLimit = DeskFmt.Money(DeskSeed.TreatyNorthvale.AutoLimit), insideTreaty = g.TreatyInside,
            checks = g.Checks.Select(c => new { c.Id, c.Clause, c.Question, c.Result, c.Detail, c.Sub }),
            outcome = g.Outcome, detail = g.OutcomeSub,
        };
    }

    // ── Rules studio ────────────────────────────────────────────────────────

    public object GetRuleSet(string? ruleSetId, ToolCtx ctx)
    {
        var id = (ruleSetId ?? "FIN-NV").Trim().ToUpperInvariant();
        Log("rules_getRuleSet", $"rules.getRuleSet({id})", "1 rule set", ctx);
        if (id.StartsWith("FIN"))
        {
            object Table(FinTable t) => new { t.RuleSetId, t.Version, t.Status, t.Since, bands = t.Bands.Select(b => new { b.Band, multiple = $"{b.Multiple} ×", b.Source, b.Note }) };
            return new
            {
                live = Table(DeskRules.FinNorthvaleLive), draft = _s.Draft is null ? null : Table(_s.Draft), caldova = Table(DeskRules.FinCaldova),
                status = _s.RuleStatus, draftedBy = _s.DraftBy, proposedEffective = DeskFmt.Date(DeskSeed.ProposedEffective), appliesTo = "new requests only",
            };
        }
        var set = DeskRules.RuleSets(_s).FirstOrDefault(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        return set is null ? new { error = $"No rule set '{ruleSetId}'." } : new { set.Id, set.Name, set.Scope, set.Version, rules = set.Rules.Select(r => new { r.Id, r.Clause, r.Text }) };
    }

    public object RunTests(ToolCtx ctx)
    {
        if (_s.Draft is null)
        {
            Log("rules_runTests", "rules.runTests(FIN-NV)", "no draft", ctx, ok: false);
            return new { error = "There's no draft to test. The rules owner creates the draft first." };
        }
        var run = DeskRules.RunTests(_s.Draft, DateTimeOffset.UtcNow);
        _s.SetTests(run);
        Log("rules_runTests", $"rules.runTests(FIN-NV, {_s.Draft.Version})", $"{run.Passed} of {run.Total} pass", ctx);
        return new
        {
            version = _s.Draft.Version, passed = run.Passed, total = run.Total,
            existing = run.Results.Count(r => r.Test.Origin.StartsWith("Existing")), suggestedByAi = run.Results.Count(r => !r.Test.Origin.StartsWith("Existing")),
            failures = run.Results.Where(r => !r.Pass).Select(r => new { r.Test.Id, r.Test.Name, expected = r.Test.Expected, actual = r.Actual }),
        };
    }

    public object Simulate(ToolCtx ctx)
    {
        if (_s.Draft is null)
        {
            Log("rules_simulate", "rules.simulate(FIN-NV)", "no draft", ctx, ok: false);
            return new { error = "There's no draft to simulate." };
        }
        var sim = DeskRules.Simulate(DeskRules.FinNorthvaleLive, _s.Draft, DateTimeOffset.UtcNow);
        _s.SetSimulation(sim);
        Log("rules_simulate", $"rules.simulate(FIN-NV, {_s.Draft.Version})", $"{sim.Changes.Count} open cases change", ctx);
        return new
        {
            version = sim.Version, decisionsReRun = sim.DecisionsRerun, pastDecisionsThatWouldDiffer = sim.DecisionsChanged, openCases = sim.OpenCases,
            openCasesThatChange = sim.Changes.Count, changes = sim.Changes.Select(c => new { c.Case, c.Life, now = c.Now, draft = c.Draft }),
            runsAs = GraceRole,
        };
    }

    // ── Northvale policy admin ──────────────────────────────────────────────

    public object GetPolicy(string? policyNumber, ToolCtx ctx)
    {
        Log("admin_getPolicy", $"admin.getPolicy({policyNumber ?? DeskSeed.PolicyNumber})", "1 policy", ctx);
        return PolicyView();
    }

    private object PolicyView()
    {
        var p = _s.CurrentPolicy;
        return new
        {
            p.Number, p.Book, p.Product, p.Status, issued = DeskFmt.Date(p.Issued), adviser = $"{DeskSeed.Moretti.Name}, {DeskSeed.Moretti.Practice}",
            benefits = p.Benefits.Select(b => new { b.Name, sumInsured = DeskFmt.Money(b.SumInsured), terms = b.Terms.Select(x => x.Text) }),
            guaranteedInsurabilityOption = $"{p.GioLimit} · {p.GioTerms}", treaty = p.TreatyId,
            beneficiary = "1 nominated beneficiary (restricted record)",
        };
    }

    /// <summary>Sends the variation to the Northvale admin system once a person has decided every item.</summary>
    public object SendVariation(string? caseNumber, ToolCtx ctx)
    {
        var items = _s.Items();
        if (_s.Variation is { } done)
        {
            Log("admin_sendVariation", $"admin.sendVariation({DeskSeed.CaseNumber})", $"already sent · {done.Id}", ctx);
            return new { sent = true, alreadySent = true, variation = done.Id, done.Summary, lines = done.Lines };
        }
        if (items.Count < DeskSeed.RequestLines.Count || items.Any(i => !i.Decided))
        {
            Log("admin_sendVariation", $"admin.sendVariation({DeskSeed.CaseNumber})", "refused: decisions outstanding", ctx, ok: false);
            return new { sent = false, error = $"Not sent: {items.Count(i => i.Decided)} of {DeskSeed.RequestLines.Count} items are decided. A person decides every item before the admin system changes." };
        }

        var (updated, lines) = ApplyDecisions(DeskSeed.Policy, items);
        var variation = new VariationRecord("NV-VAR-2026-0412", _s.Now(), $"Variation to {DeskSeed.PolicyNumber} accepted by the Northvale admin system", lines, ctx.Actor);
        _s.ApplyVariation(variation, updated);
        Log("admin_sendVariation", $"admin.sendVariation({DeskSeed.CaseNumber})", variation.Id, ctx);
        Log("dataverse_create", "dataverse.create(disclosure answers · 4 rows)", "stored with wording and duty", ctx);
        return new { sent = true, variation = variation.Id, variation.Summary, lines, disclosureAnswers = "4 rows stored with the exact wording and the duty that applied" };
    }

    public static (DeskPolicy Policy, List<string> Lines) ApplyDecisions(DeskPolicy original, IReadOnlyList<DeskItem> items)
    {
        var lines = new List<string>();
        var life = original.Benefits.First(b => b.Name == "Life").SumInsured;
        var increase = items.FirstOrDefault(i => i.N == 1)?.Decision;
        if (increase is not null && increase.Outcome.StartsWith("Approve", StringComparison.OrdinalIgnoreCase))
        {
            life += DeskRules.GioCap;
            lines.Add($"Life cover {DeskFmt.Money(life - DeskRules.GioCap)} → {DeskFmt.Money(life)} under the guaranteed insurability option (home purchase)");
        }
        var exclusion = items.FirstOrDefault(i => i.N == 2)?.Decision;
        var exclusionTerm = exclusion?.Outcome switch
        {
            var o when o?.StartsWith("Remove", StringComparison.OrdinalIgnoreCase) == true => null,
            var o when o?.StartsWith("Narrow", StringComparison.OrdinalIgnoreCase) == true => new TermTag("Exclusion · lumbar surgery only", "exclusion"),
            _ => new TermTag("Exclusion · lumbar spine", "exclusion"),
        };
        lines.Add(exclusionTerm is null ? "TPD: lumbar spine exclusion removed" : $"TPD: {exclusionTerm.Text.ToLowerInvariant()}");
        var loading = items.FirstOrDefault(i => i.N == 3)?.Decision;
        var loadingText = loading?.Outcome switch
        {
            var o when o?.Contains("+25", StringComparison.Ordinal) == true => "+25% loading",
            var o when o?.StartsWith("Remove", StringComparison.OrdinalIgnoreCase) == true => null,
            _ => "+50% loading",
        };
        lines.Add(loadingText is null ? "Build loading removed from life, TPD and trauma" : $"Build loading {(loadingText == "+50% loading" ? "kept at +50%" : "reduced from +50% to +25%")} on life, TPD and trauma");
        if (loading?.ReviewTask == true) lines.Add($"Review task created for {DeskSeed.ReviewMonth}: GP-measured weight; adviser told");
        lines.Add("Disclosure answers stored as data with the exact wording and the duty that applied");

        TermTag[] Load(string? extra) => loadingText is null ? [] : [new(extra is null ? loadingText : $"{loadingText} · {extra}", "loading")];
        var benefits = original.Benefits.Select(b => b.Name switch
        {
            "Life" => b with { SumInsured = life, Terms = Load("BMI") },
            var n when n.StartsWith("TPD") => b with { Terms = (exclusionTerm is null ? Array.Empty<TermTag>() : [exclusionTerm]).Concat(Load(null)).ToList() },
            _ => b with { Terms = Load(null) },
        }).ToList();
        return (original with { Benefits = benefits }, lines);
    }
}
