using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CaldovaUnderwriting.Agents;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// Runs the desk's agents. Each task goes to one Foundry agent (live) with MCP
/// tools, or is replayed offline from the same records and rules engine. The
/// result is parsed, checked by <see cref="DeskGuard"/> and stored as an AI
/// recommendation with the model, prompt version, sources and tool calls used.
/// A live run that fails falls back to the offline result and says so.
/// </summary>
public sealed class DeskAgentRunner
{
    public static readonly IReadOnlyDictionary<string, (string Agent, int? Item, string Title)> Tasks =
        new Dictionary<string, (string, int?, string)>
        {
            ["screen"] = ("screen", null, "Genetic screen of every document"),
            ["intake"] = ("intake", null, "Split the request into decision items"),
            ["link"] = ("link", null, "Find linked records across both books"),
            ["item1"] = ("reasoning", 1, "Recommend an action on item 1"),
            ["item2"] = ("reasoning", 2, "Reason from the evidence to the manual on item 2"),
            ["item3"] = ("reasoning", 3, "Suggest an outcome on item 3"),
            ["similar2"] = ("similar", 2, "Find similar decisions for item 2"),
            ["letter"] = ("issue", null, "Draft the adviser letter"),
            ["close"] = ("issue", null, "Send the variation and draft the adviser letter"),
            ["changenote"] = ("rules", null, "Draft the change note"),
        };

    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// At most three live agent runs at once: each tool round trip re-sends the
    /// conversation, and more in parallel only trips the model's rate limit.
    /// </summary>
    private static readonly SemaphoreSlim LiveSlots = new(3);

    private readonly DeskState _s;
    private readonly DeskTools _tools;
    private readonly UnderwritingAgentFactory _factory;
    private readonly ILogger<DeskAgentRunner> _logger;
    private int _replaying;

    public DeskAgentRunner(DeskState state, DeskTools tools, UnderwritingAgentFactory factory, ILogger<DeskAgentRunner> logger)
    {
        _s = state;
        _tools = tools;
        _factory = factory;
        _logger = logger;
    }

    public bool LiveAvailable => _factory.IsConfigured;
    public bool McpConnected => _factory.Options.McpConfigured;
    public string Model => _factory.Options.ModelDeploymentName ?? "model";
    public bool Replaying => Volatile.Read(ref _replaying) == 1;

    public static string PromptVersion(string agentKey)
    {
        var text = UnderwritingAgents.InstructionsFor(agentKey);
        return "prompt " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..6].ToLowerInvariant();
    }

    // ── Scenario control ────────────────────────────────────────────────────

    /// <summary>Resets to the morning: the request has arrived and the agents' offline results are in.</summary>
    public void ResetMorning()
    {
        _s.Clear(DeskStart.Morning);
        _tools.ClearReservations();
        _s.SetSeedClock(DeskSeed.ArrivedAt);
        try
        {
            _s.MarkRequestArrived(DeskSeed.ArrivedAt);
            foreach (var task in new[] { "screen", "intake", "link", "item1", "item2", "item3", "similar2" })
                RunOfflineCore(task, StartRun(task, "offline"), delays: false).GetAwaiter().GetResult();
        }
        finally
        {
            _s.SetSeedClock(null);
        }
        _s.NotifyChanged();
    }

    /// <summary>Resets to before the request arrives.</summary>
    public void ResetFresh()
    {
        _s.Clear(DeskStart.Fresh);
        _tools.ClearReservations();
    }

    /// <summary>
    /// The adviser's request arrives and the agents work it: the genetic screen,
    /// intake and link-finding run together, then the reasoning on each item and
    /// the similar-decisions search.
    /// </summary>
    public async Task ReplayArrivalAsync(bool live)
    {
        if (Interlocked.Exchange(ref _replaying, 1) == 1) return;
        try
        {
            ResetFresh();
            await Task.Delay(600);
            _s.MarkRequestArrived(DateTimeOffset.UtcNow);
            _s.LogTool("dataverse_create", $"dataverse.create(UW case {DeskSeed.CaseNumber} · alteration request)", "created by the workflow", null, null, "workflow", "Adviser portal (workflow)");
            await Task.WhenAll(RunAsync("screen", live), RunAsync("intake", live), RunAsync("link", live));
            await Task.WhenAll(RunAsync("item1", live), RunAsync("item2", live), RunAsync("item3", live), RunAsync("similar2", live));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Desk replay failed");
        }
        finally
        {
            Volatile.Write(ref _replaying, 0);
            _s.NotifyChanged();
        }
    }

    /// <summary>Starts a task in the background (used by the screens' buttons).</summary>
    public void Start(string task, bool live) => _ = Task.Run(() => RunAsync(task, live));

    // ── One task ────────────────────────────────────────────────────────────

    private DeskRun StartRun(string task, string mode)
    {
        var (agent, item, title) = Tasks[task];
        return _s.StartRun(task, item, agent, title, mode);
    }

    public async Task<AiRec?> RunAsync(string task, bool live)
    {
        if (!Tasks.ContainsKey(task)) throw new ArgumentException($"Unknown desk task '{task}'.");
        if (_s.ActiveRun(task) is not null) return null;

        var useLive = live && LiveAvailable;
        var run = StartRun(task, useLive ? "live" : "offline");
        if (!useLive) return await RunOfflineCore(task, run, delays: true);

        try
        {
            using var cts = new CancellationTokenSource(RunTimeout);
            return await RunLiveCore(task, run, cts.Token);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Desk task {Task} failed live; using the offline result", task);
            var reason = Short(ex is OperationCanceledException ? "the run took too long" : ex.Message);
            _s.UpdateRun(run.Id, r => r with { Mode = "offline", Note = $"Live run failed ({reason}) — offline result" });
            return await RunOfflineCore(task, run, delays: true, liveFailure: reason);
        }
    }

    private async Task<AiRec> RunOfflineCore(string task, DeskRun run, bool delays, string? liveFailure = null)
    {
        var started = _s.Now();
        var (agentKey, item, _) = Tasks[task];
        var profile = AgentProfiles.Find(agentKey)!;
        var ctx = ToolCtx.Agent(agentKey, run.Id, "offline");
        foreach (var (_, call) in DeskPrompts.ToolPlan(task))
        {
            if (delays) await Task.Delay(180);
            try { call(_tools, ctx); }
            catch (Exception ex) { _logger.LogDebug(ex, "Offline tool call for {Task} failed", task); }
        }
        if (delays) await Task.Delay(250);

        object payload = OfflinePayload(task);
        var notes = new List<string>();
        if (liveFailure is not null) notes.Add($"Live run failed ({liveFailure}); this is the offline result from the same records and rules.");
        var rec = new AiRec(
            _tools.ReservedRecId(run.Id) ?? _s.NextRecId(), task, item, agentKey, profile.AgentId, profile.Name, "offline",
            "offline replay", PromptVersion(agentKey), null, null, started, _s.Now(), payload, OfflineText(task, payload), null,
            Sources(task, payload, []), notes, run.Id);
        Apply(task, rec);
        _s.AddRec(rec);
        _s.UpdateRun(run.Id, r => r with { Status = "done", EndedAt = rec.CompletedAt, RecId = rec.Id });
        return rec;
    }

    private async Task<AiRec> RunLiveCore(string task, DeskRun run, CancellationToken ct)
    {
        var started = DateTimeOffset.UtcNow;
        var (agentKey, item, _) = Tasks[task];
        var profile = AgentProfiles.Find(agentKey)!;
        var prompt = DeskPrompts.Build(task, run, _s, _tools, McpConnected);

        AgentTraceResult? trace = null;
        UnderwritingAgentBase? agent = null;
        var attempts = 0;
        if (!LiveSlots.Wait(0))
        {
            _s.UpdateRun(run.Id, r => r with { Note = "Queued — waiting for the model" });
            await LiveSlots.WaitAsync(ct);
            _s.UpdateRun(run.Id, r => r with { Note = null });
        }
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                attempts = attempt;
                try
                {
                    agent = _factory.Create(agentKey);
                    await foreach (var ev in agent.RunStreamingTraceAsync(prompt, ct))
                        if (ev is AgentStreamingCompleted done) trace = done.Trace;
                    if (string.IsNullOrWhiteSpace(trace?.Text)) throw new InvalidOperationException("The agent returned no text.");
                    break;
                }
                catch (Exception ex) when (IsRateLimited(ex) && attempt < 4 && !ct.IsCancellationRequested)
                {
                    // Through MCP the agent starts again from the beginning: its earlier calls belong to the failed attempt.
                    if (McpConnected) _s.RetagToolCalls(run.Id, $"{run.Id}·try{attempt}");
                    var wait = TimeSpan.FromSeconds(8 * attempt + Random.Shared.Next(0, 4));
                    _s.UpdateRun(run.Id, r => r with { Note = $"Model busy — retrying in {wait.TotalSeconds:0} s" });
                    await Task.Delay(wait, ct);
                }
            }
        }
        finally
        {
            LiveSlots.Release();
        }

        var text = BaseAgent.StripSourceMarkers(trace!.Text);
        var notes = new List<string>();
        var payload = ParseLive(task, text, notes);
        var rec = new AiRec(
            _tools.ReservedRecId(run.Id) ?? _s.NextRecId(), task, item, agentKey, profile.AgentId, profile.Name, "live",
            $"{Model} (Foundry)", PromptVersion(agentKey), agent?.Version, trace.ResponseId, started, DateTimeOffset.UtcNow,
            payload, text, prompt, Sources(task, payload, trace.Citations.Select(c => c.Title)), notes, run.Id);
        Apply(task, rec);
        _s.AddRec(rec);
        var note = notes.Count > 0 ? $"{notes.Count} guardrail correction{(notes.Count == 1 ? "" : "s")}" : null;
        if (attempts > 1) note = note is null ? $"done on attempt {attempts} (model busy)" : $"{note} · attempt {attempts}";
        _s.UpdateRun(run.Id, r => r with { Status = "done", EndedAt = DateTimeOffset.UtcNow, RecId = rec.Id, Note = note });
        return rec;
    }

    // ── Results ─────────────────────────────────────────────────────────────

    private object OfflinePayload(string task) => task switch
    {
        "screen" => DeskOffline.Screen(_s),
        "intake" => DeskOffline.Intake(),
        "link" => DeskOffline.Link(_s),
        "item1" => DeskOffline.Item1(_s),
        "item2" => DeskOffline.Item2(_s),
        "item3" => DeskOffline.Item3(_s),
        "similar2" => DeskOffline.Similar2(),
        "letter" or "close" => DeskOffline.Letter(_s),
        "changenote" => DeskOffline.ChangeNote(_s),
        _ => throw new ArgumentException(task),
    };

    private static string OfflineText(string task, object payload) =>
        payload is LetterPayload l ? l.Markdown : JsonSerializer.Serialize(payload, payload.GetType(), DeskPrompts.Json);

    /// <summary>Side effects of a finished task on the case (items for intake, the note draft for link-finding).</summary>
    private void Apply(string task, AiRec rec)
    {
        switch (task)
        {
            case "intake" when rec.Payload is IntakePayload p:
                foreach (var line in DeskSeed.RequestLines)
                {
                    if (_s.Item(line.N) is not null) continue;
                    var it = p.Items.FirstOrDefault(i => i.N == line.N);
                    _s.UpsertItem(line.N, it?.Title, it?.Kind, it?.Basis, fromAgent: rec.Mode == "live");
                }
                break;
            case "link" when rec.Payload is LinkPayload lp:
                if (!_s.ExposureShared) _s.SetNoteDraft(lp.ExposureNote);
                break;
            case "changenote" when rec.Payload is ChangeNotePayload cp:
                _s.SetChangeNote(cp.ChangeNote);
                break;
        }
    }

    private object ParseLive(string task, string text, List<string> notes)
    {
        if (task is "letter" or "close")
        {
            var md = Regex.Replace(text, @"(?im)^\s*Sources:.*$", "").Trim();
            var allowedL = DeskGuard.AllowedAmounts(_s);
            var bad = DeskGuard.UnknownFigures(md, allowedL);
            if (bad.Count > 0)
            {
                notes.Add($"Letter: replaced — it contained {string.Join(", ", bad)}, which isn't a figure from the rules engine or the records.");
                return DeskOffline.Letter(_s);
            }
            return new LetterPayload(md, _s.Variation?.Id);
        }

        var json = ExtractJson(text);
        var allowed = DeskGuard.AllowedAmounts(_s);
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        try
        {
            switch (task)
            {
                case "screen":
                {
                    // The tools did the screening; the banner always states what they found.
                    var fallback = DeskOffline.Screen(_s);
                    var p = json is null ? null : JsonSerializer.Deserialize<ScreenPayload>(json, opts);
                    if (p is not null && !string.IsNullOrWhiteSpace(p.Banner) && !p.Banner.Contains(_s.Redactions().Sum(r => r.Passages).ToString(), StringComparison.Ordinal) && _s.Redactions().Count > 0)
                        notes.Add("Banner: replaced with the screen's own count of withheld passages.");
                    return fallback;
                }
                case "intake":
                {
                    var p = json is null ? null : JsonSerializer.Deserialize<IntakePayload>(json, opts);
                    var items = DeskSeed.RequestLines.Select(l =>
                    {
                        var it = p?.Items?.FirstOrDefault(i => i?.N == l.N);
                        if (it is null) { notes.Add($"Item {l.N}: missing from the agent's split — taken from the request."); return new IntakeItem(l.N, l.Title, l.Kind, l.Basis, l.RuleSet); }
                        var kind = it.Kind?.ToLowerInvariant() is "contractual" or "judgement" ? it.Kind.ToLowerInvariant() : l.Kind;
                        if (kind != l.Kind) notes.Add($"Item {l.N}: the agent called it {kind}; the request line is {l.Kind}.");
                        return new IntakeItem(l.N, DeskGuard.Check(it.Title, l.Title, $"Item {l.N} title", allowed, notes), kind, string.IsNullOrWhiteSpace(it.Basis) ? l.Basis : it.Basis!, l.RuleSet);
                    }).ToList();
                    return new IntakePayload(items, p?.Note ?? DeskOffline.Intake().Note);
                }
                case "link":
                {
                    var f = DeskOffline.Link(_s);
                    var p = json is null ? null : JsonSerializer.Deserialize<LinkPayload>(json, opts);
                    if (p is null) { notes.Add("No JSON result — used the offline result."); return f; }
                    var lines = (p.NeedToKnow ?? []).Where(l => l is not null && !string.IsNullOrWhiteSpace(l.Text)).Take(5).Select((l, i) =>
                        new TaggedLine(DeskGuard.Check(l.Text, i < f.NeedToKnow.Count ? f.NeedToKnow[i].Text : "", $"What you need to know {i + 1}", allowed, notes),
                            DeskGuard.Resolve(l.Tag))).Where(l => l.Text.Length > 0).ToList();
                    return new LinkPayload(lines.Count > 0 ? lines : f.NeedToKnow,
                        DeskGuard.Check(p.LinkFound, f.LinkFound, "Link found", allowed, notes),
                        DeskGuard.Check(p.Suggested, f.Suggested, "Suggested", allowed, notes),
                        CheckList(p.WhyItMatters, f.WhyItMatters, "Why it matters", allowed, notes),
                        CheckList(p.WhyNot, f.WhyNot, "Why it doesn't", allowed, notes),
                        DeskGuard.Check(p.ExposureNote, f.ExposureNote, "Exposure note", allowed, notes));
                }
                case "item1":
                {
                    var f = DeskOffline.Item1(_s);
                    var p = json is null ? null : JsonSerializer.Deserialize<ActionPayload>(json, opts);
                    if (p is null) { notes.Add("No JSON result — used the offline result."); return f; }
                    var reasons = (p.Reasons ?? []).Where(r => r is not null && !string.IsNullOrWhiteSpace(r.Text))
                        .Select((r, i) => new CitedLine(DeskGuard.Check(r.Text, i < f.Reasons.Count ? f.Reasons[i].Text : f.Reasons[0].Text, $"Reason {i + 1}", allowed, notes), DeskGuard.Cites(r.Cites, $"Reason {i + 1}", notes))).ToList();
                    var calls = NormaliseCalls(p.PlannedCalls, f.PlannedCalls, notes);
                    return new ActionPayload(DeskGuard.Check(p.Recommendation, f.Recommendation, "Recommendation", allowed, notes), reasons.Count > 0 ? reasons : f.Reasons, calls, Confidence(p.Confidence, f.Confidence));
                }
                case "item2":
                {
                    var f = DeskOffline.Item2(_s);
                    var p = json is null ? null : JsonSerializer.Deserialize<ChainPayload>(json, opts);
                    if (p is null) { notes.Add("No JSON result — used the offline result."); return f; }
                    var evidence = (p.Evidence ?? []).Where(e => e is not null).Select(e =>
                    {
                        var known = f.Evidence.FirstOrDefault(x => x.DocumentId.Equals(e.DocumentId, StringComparison.OrdinalIgnoreCase));
                        if (known is null) { notes.Add($"Evidence \"{e.Label}\": dropped — not a document or record on this case."); return null; }
                        var label = e.Label ?? known.Label;
                        if (label.Contains("p.2", StringComparison.OrdinalIgnoreCase) && known.DocumentId == "DOC-SPEC") label = known.Label;
                        return new ChainEvidence(known.DocumentId, label, string.IsNullOrWhiteSpace(e.Note) ? known.Note : e.Note!, known.Restricted);
                    }).Where(e => e is not null).Cast<ChainEvidence>().ToList();
                    var findings = (p.Findings ?? []).Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Text))
                        .Select((x, i) => new CitedLine(DeskGuard.Check(x.Text, x.Text, $"Finding {i + 1}", allowed, notes), DeskGuard.Cites(x.Cites, $"Finding {i + 1}", notes)))
                        .Where(x => x.Cites.Count > 0 || x.Text.Length > 0).ToList();
                    var manual = p.Manual is not null && DeskRules.Lookup(p.Manual.Rule) is { } rule ? new ChainRule(rule.Id, string.IsNullOrWhiteSpace(p.Manual.Text) ? rule.Text : p.Manual.Text) : f.Manual;
                    if (p.Manual is not null && DeskRules.Lookup(p.Manual.Rule) is null) notes.Add($"Manual rule \"{p.Manual.Rule}\": replaced — not a rule in either book's manual.");
                    var also = p.AlsoChecked is not null && DeskRules.Lookup(p.AlsoChecked.Rule) is { } alsoRule ? new ChainRule(alsoRule.Id, p.AlsoChecked.Text ?? "gives the same result") : f.AlsoChecked;
                    var outcome = (p.Outcome ?? "").ToLowerInvariant() switch
                    {
                        var o when o.Contains("narrow") => "Narrow exclusion",
                        var o when o.Contains("keep") => "Keep exclusion",
                        var o when o.Contains("remove") => "Remove exclusion",
                        _ => f.Outcome,
                    };
                    return new ChainPayload(evidence.Count > 0 ? evidence : f.Evidence, findings.Count > 0 ? findings : f.Findings, manual, also, outcome,
                        Confidence(p.Confidence, f.Confidence), CheckList(p.WouldChange, f.WouldChange, "What would change this", allowed, notes),
                        string.IsNullOrWhiteSpace(p.NoneFound) ? f.NoneFound : p.NoneFound!);
                }
                case "item3":
                {
                    var f = DeskOffline.Item3(_s);
                    var p = json is null ? null : JsonSerializer.Deserialize<LoadingPayload>(json, opts);
                    if (p is null) { notes.Add("No JSON result — used the offline result."); return f; }
                    var suggestion = (p.Suggestion ?? "").ToLowerInvariant() switch
                    {
                        var s when s.Contains("reduce") => "Reduce loading",
                        var s when s.Contains("keep") => "Keep loading",
                        var s when s.Contains("remove") => "Remove loading",
                        _ => f.Suggestion,
                    };
                    var reasons = (p.Reasons ?? []).Where(r => r is not null && !string.IsNullOrWhiteSpace(r.Text))
                        .Select((r, i) => new CitedLine(DeskGuard.Check(r.Text, i < f.Reasons.Count ? f.Reasons[i].Text : f.Reasons[0].Text, $"Reason {i + 1}", allowed, notes), DeskGuard.Cites(r.Cites, $"Reason {i + 1}", notes))).ToList();
                    var also = p.AlsoChecked is not null && DeskRules.Lookup(p.AlsoChecked.Rule) is { } r2 ? new ChainRule(r2.Id, p.AlsoChecked.Text ?? "gives the same result") : f.AlsoChecked;
                    return new LoadingPayload(suggestion, reasons.Count > 0 ? reasons : f.Reasons, CheckList(p.WouldChange, f.WouldChange, "What would change this", allowed, notes), Confidence(p.Confidence, f.Confidence), also);
                }
                case "similar2":
                {
                    var f = DeskOffline.Similar2();
                    var p = json is null ? null : JsonSerializer.Deserialize<SimilarPayload>(json, opts);
                    if (p is null) { notes.Add("No JSON result — used the offline result."); return f; }
                    var outliers = (p.Outliers ?? []).Where(o => o is not null && !string.IsNullOrWhiteSpace(o.Case)).Select(o =>
                    {
                        if (DeskSeed.PastDecisions.Any(d => d.Case.Equals(o.Case.Trim(), StringComparison.OrdinalIgnoreCase)))
                            return new SimilarOutlier(o.Case.Trim(), DeskGuard.Check(o.Why, "", $"Outlier {o.Case}", allowed, notes));
                        notes.Add($"Outlier {o.Case}: dropped — not among the similar decisions found.");
                        return null;
                    }).Where(o => o is not null && o.Why.Length > 0).Cast<SimilarOutlier>().ToList();
                    return new SimilarPayload(DeskGuard.Check(p.Summary, f.Summary, "Summary", allowed, notes), DeskGuard.Check(p.ComparableBecause, f.ComparableBecause, "Comparable because", allowed, notes), outliers.Count > 0 ? outliers : f.Outliers);
                }
                case "changenote":
                {
                    var f = DeskOffline.ChangeNote(_s);
                    var p = json is null ? null : JsonSerializer.Deserialize<ChangeNotePayload>(json, opts);
                    if (p is null) { notes.Add("No JSON result — used the offline result."); return f; }
                    return new ChangeNotePayload(
                        DeskGuard.Check(p.ChangeNote, f.ChangeNote, "Change note", allowed, notes),
                        DeskGuard.Check(p.AdviserVersion, f.AdviserVersion, "Adviser version", allowed, notes),
                        (p.EdgeCases ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).Take(12).ToList() is { Count: > 0 } edges ? edges : f.EdgeCases,
                        DeskGuard.Check(p.ImpactSummary, f.ImpactSummary, "Impact", allowed, notes));
                }
            }
        }
        catch (JsonException ex)
        {
            notes.Add($"The agent's JSON didn't parse ({Short(ex.Message, 80)}) — used the offline result.");
        }
        return OfflinePayload(task);
    }

    private static IReadOnlyList<string> CheckList(IReadOnlyList<string>? items, IReadOnlyList<string> fallback, string field, IReadOnlyList<decimal> allowed, List<string> notes)
    {
        var kept = (items ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => (x, bad: DeskGuard.UnknownFigures(x, allowed))).ToList();
        foreach (var (x, bad) in kept.Where(k => k.bad.Count > 0))
            notes.Add($"{field}: dropped a line with {string.Join(", ", bad)} — not a figure from the rules engine or the records.");
        var ok = kept.Where(k => k.bad.Count == 0).Select(k => k.x.Trim()).Take(6).ToList();
        return ok.Count > 0 ? ok : fallback;
    }

    private static readonly string[] AllowedCalls =
    [
        $"rules.evaluate({DeskRules.GioSet}, {DeskRules.GioVersion})",
        $"dataverse.create(note → {DeskSeed.ApplicationNumber})",
        "dataverse.update(UW item 1 → approved)",
    ];

    private static IReadOnlyList<string> NormaliseCalls(IReadOnlyList<string>? calls, IReadOnlyList<string> fallback, List<string> notes)
    {
        var result = new List<string>();
        foreach (var c in calls ?? [])
        {
            if (string.IsNullOrWhiteSpace(c)) continue;
            var key = Regex.Replace(c.ToLowerInvariant(), @"[^a-z0-9]", "");
            var match = AllowedCalls.FirstOrDefault(a => key.Contains(Regex.Replace(a.ToLowerInvariant(), @"[^a-z0-9]", "")[..14]));
            if (match is not null) { if (!result.Contains(match)) result.Add(match); }
            else notes.Add($"Planned call \"{c}\": dropped — the desk only runs approved actions after the underwriter decides.");
        }
        return result.Count > 0 ? result : fallback;
    }

    private static string Confidence(string? value, string fallback) =>
        value?.Trim().ToLowerInvariant() is "high" or "medium" or "low" ? value.Trim().ToLowerInvariant() : fallback;

    private static string? ExtractJson(string text)
    {
        var fence = Regex.Match(text, @"```(?:json)?\s*(\{[\s\S]*?\})\s*```", RegexOptions.IgnoreCase);
        if (fence.Success) return fence.Groups[1].Value;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : null;
    }

    private static IReadOnlyList<string> Sources(string task, object payload, IEnumerable<string> citations)
    {
        var list = new List<string>(citations.Where(c => !string.IsNullOrWhiteSpace(c)));
        switch (payload)
        {
            case ChainPayload c:
                list.Add(c.Manual.Rule);
                if (c.AlsoChecked is not null) list.Add(c.AlsoChecked.Rule);
                list.AddRange(c.Evidence.Select(e => e.Label));
                break;
            case ActionPayload a:
                list.AddRange(a.Reasons.SelectMany(r => r.Cites));
                break;
            case LoadingPayload l:
                list.AddRange(l.Reasons.SelectMany(r => r.Cites));
                if (l.AlsoChecked is not null) list.Add(l.AlsoChecked.Rule);
                break;
            case LinkPayload:
                list.Add("EXP-01");
                list.Add("FIN-NV-03");
                break;
            case SimilarPayload:
                list.Add("Similar decisions · both books");
                break;
            case ChangeNotePayload:
                list.Add("FIN-NV v3.0 · draft v3.1");
                list.Add("FIN-CL v2.2");
                break;
        }
        if (task == "screen") list.Add("Caldova Group — Genetic screen and redaction");
        return list.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
    }

    private static bool IsRateLimited(Exception ex) => ex switch
    {
        AgentResponseFailedException f => f.IsRateLimit,
        System.ClientModel.ClientResultException r => r.Status == 429,
        _ => ex.InnerException is not null && IsRateLimited(ex.InnerException),
    };

    private static string Short(string? s, int max = 120) =>
        string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s[..max] + "…";
}
