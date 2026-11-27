using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CaldovaUnderwriting.Agents;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// Runs the desk's agents on a scenario's case. Each task goes to one Foundry
/// agent (live) with MCP tools, or is replayed offline from the same records
/// and rules engine. The run's events, live output and tool calls are kept for
/// the session view; the result is parsed, checked by <see cref="DeskGuard"/>
/// and stored as an AI recommendation with the model, prompt version, sources
/// and tool calls used. A live run that fails falls back to the offline result
/// and says so.
/// </summary>
public sealed class DeskAgentRunner
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(5);

    /// <summary>How a run's note starts when the model couldn't be used and the rules engine built the result.</summary>
    public const string ModelUnavailable = "Model unavailable";

    /// <summary>
    /// At most three live agent runs at once: each tool round trip re-sends the
    /// conversation, and more in parallel only trips the model's rate limit.
    /// </summary>
    private static readonly SemaphoreSlim LiveSlots = new(3);

    private static readonly JsonSerializerOptions ParseOptions = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    };

    private readonly DeskHub _hub;
    private readonly DeskTools _tools;
    private readonly UnderwritingAgentFactory _factory;
    private readonly ILogger<DeskAgentRunner> _logger;

    public DeskAgentRunner(DeskHub hub, DeskTools tools, UnderwritingAgentFactory factory, ILogger<DeskAgentRunner> logger)
    {
        _hub = hub;
        _tools = tools;
        _factory = factory;
        _logger = logger;
    }

    public DeskHub Hub => _hub;
    public bool LiveAvailable => _factory.IsConfigured;
    public bool McpConnected => _factory.Options.McpConfigured;
    public string Model => _factory.Options.ModelDeploymentName ?? "model";

    public static string PromptVersion(string agentKey)
    {
        var text = UnderwritingAgents.InstructionsFor(agentKey);
        return "prompt " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..6].ToLowerInvariant();
    }

    // ── Scenario control ────────────────────────────────────────────────────

    /// <summary>Resets a scenario to its morning: the request has arrived and the agents' offline results are in; nothing is reviewed or decided.</summary>
    public void ResetMorning(DeskState s)
    {
        s.Clear(DeskStart.Morning);
        if (s.Sc.RulesChange) s.Studio.Clear();
        s.SetSeedClock(s.Sc.ArrivedAt);
        try
        {
            s.MarkRequestArrived(s.Sc.ArrivedAt);
            LogArrival(s);
            foreach (var task in DeskTasks.Morning(s.Sc))
                RunOfflineCore(s, task, StartRun(s, task, "offline", null), delays: false, null, null).GetAwaiter().GetResult();
        }
        finally
        {
            s.SetSeedClock(null);
        }
        s.NotifyChanged();
    }

    public void ResetAllMorning()
    {
        foreach (var s in _hub.States) ResetMorning(s);
    }

    /// <summary>Runs a task offline straight away (no streaming delays), on the case's current clock.</summary>
    public AiRec RunOfflineNow(DeskState s, string task) =>
        RunOfflineCore(s, task, StartRun(s, task, "offline", null), delays: false, null, null).GetAwaiter().GetResult();

    /// <summary>Resets a scenario to before the request arrives.</summary>
    public void ResetFresh(DeskState s)
    {
        s.Clear(DeskStart.Fresh);
        if (s.Sc.RulesChange) s.Studio.Clear();
    }

    /// <summary>The adviser lodges the request and the workflow opens the case.</summary>
    public void Arrive(DeskState s)
    {
        if (s.RequestArrived) return;
        s.MarkRequestArrived(DateTimeOffset.UtcNow);
        LogArrival(s);
    }

    private static void LogArrival(DeskState s) =>
        s.LogTool("dataverse_create", $"dataverse.create(UW case {s.Sc.CaseNumber} · {s.Sc.RequestType})", "created by the workflow", null, null, "workflow", "Adviser portal (workflow)");

    /// <summary>Starts a task in the background (used by the screens' buttons).</summary>
    public void Start(DeskState s, string task, bool live, string? feedback = null) => _ = Task.Run(() => RunAsync(s, task, live, feedback));

    // ── One task ────────────────────────────────────────────────────────────

    private DeskRun StartRun(DeskState s, string task, string mode, string? feedback)
    {
        var (agent, item, title) = DeskTasks.Info(s.Sc, task);
        var run = s.StartRun(task, item, agent, title, mode, feedback);
        var profile = AgentProfiles.Find(agent);
        s.AddRunEvent(run.Id, "start", mode == "live"
            ? $"{profile?.Name} started on Foundry ({profile?.AgentId})"
            : $"{profile?.Name} started: its tool plan runs on the case's records and the rules engine (no model call)");
        if (!string.IsNullOrWhiteSpace(feedback)) s.AddRunEvent(run.Id, "feedback", $"Reviewer feedback goes into the prompt — {feedback}");
        return run;
    }

    public async Task<AiRec?> RunAsync(DeskState s, string task, bool live, string? feedback = null)
    {
        if (!DeskTasks.IsTask(s.Sc, task)) throw new ArgumentException($"Unknown desk task '{task}' on {s.Sc.CaseNumber}.");
        if (s.ActiveRun(task) is not null) return null;

        var useLive = live && LiveAvailable;
        var run = StartRun(s, task, useLive ? "live" : "offline", feedback);
        if (!useLive) return await RunOfflineCore(s, task, run, delays: true, null, feedback);

        try
        {
            using var cts = new CancellationTokenSource(RunTimeout);
            return await RunLiveCore(s, task, run, feedback, cts.Token);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Desk task {Task} on {Case} failed live; using the offline result", task, s.Sc.CaseNumber);
            var reason = Short(ex is OperationCanceledException ? "the run took too long" : ex.Message);
            s.AddRunEvent(run.Id, "fallback", $"{ModelUnavailable} ({reason}) — the rules engine builds the result from the same records");
            s.UpdateRun(run.Id, r => r with { Mode = "offline", Note = $"{ModelUnavailable} ({reason}) — result built by the rules engine" });
            return await RunOfflineCore(s, task, run, delays: true, reason, feedback);
        }
    }

    private async Task<AiRec> RunOfflineCore(DeskState s, string task, DeskRun run, bool delays, string? liveFailure, string? feedback)
    {
        var started = run.StartedAt;
        var (agentKey, item, _) = DeskTasks.Info(s.Sc, task);
        var profile = AgentProfiles.Find(agentKey)!;
        var ctx = ToolCtx.Agent(agentKey, run.Id, "offline");
        var plan = DeskPrompts.ToolPlan(s, task);
        if (delays) s.AddRunEvent(run.Id, "plan", $"Tool plan: {DeskFmt.Plural(plan.Count, "call")} through the desk's MCP tools");
        foreach (var (_, call) in plan)
        {
            if (delays) await Task.Delay(180);
            try { call(_tools, ctx); }
            catch (Exception ex) { _logger.LogDebug(ex, "Offline tool call for {Task} failed", task); }
        }

        var payload = DeskOffline.Payload(s, task);
        var text = OfflineText(payload);
        if (delays)
        {
            s.AddRunEvent(run.Id, "stream", "Writing the result");
            foreach (var chunk in Chunks(text, 64))
            {
                s.AppendStream(run.Id, chunk);
                await Task.Delay(10);
            }
        }

        var notes = new List<string>();
        if (liveFailure is not null) notes.Add($"{ModelUnavailable} ({liveFailure}); the rules engine built this result from the same records.");
        var prompt = DeskPrompts.Build(task, run, s, _tools, mcpConnected: true, feedback);
        var rec = Settle(new AiRec(
            s.ReservedRecId(run.Id) ?? s.NextRecId(), task, item, agentKey, profile.AgentId, profile.Name, "offline",
            "offline", PromptVersion(agentKey), null, null, started, s.Now(), payload, text, prompt,
            Sources(task, payload, []), notes, run.Id,
            Feedback: feedback,
            Items: [new SessionItem("tool plan", $"{DeskFmt.Plural(plan.Count, "tool call")}"), new SessionItem("message", "Result built by the rules engine from the case's records")],
            Checks: DeskGuard.Audit(payload)));
        Apply(s, task, rec);
        s.AddRec(rec);
        s.AddRunEvent(run.Id, "stored", StoredEvent(rec));
        s.UpdateRun(run.Id, r => r with { Status = "done", EndedAt = rec.CompletedAt, RecId = rec.Id });
        return rec;
    }

    /// <summary>The genetic screen is an automatic control: its redactions apply before anyone reads the file, so its result is stored as applied, not proposed.</summary>
    private static AiRec Settle(AiRec rec) => rec.Task == "screen"
        ? rec with { Status = "Applied", DecisionNote = "Applied to the working copies before anyone read them" }
        : rec;

    private static string StoredEvent(AiRec rec) => rec.Status == "Applied"
        ? $"Stored as recommendation {rec.Id} — applied automatically (a control, not a decision); the audit records each redaction"
        : $"Stored as recommendation {rec.Id} — proposed; a person decides";

    private async Task<AiRec> RunLiveCore(DeskState s, string task, DeskRun run, string? feedback, CancellationToken ct)
    {
        var started = DateTimeOffset.UtcNow;
        var (agentKey, item, _) = DeskTasks.Info(s.Sc, task);
        var profile = AgentProfiles.Find(agentKey)!;
        var prompt = DeskPrompts.Build(task, run, s, _tools, McpConnected, feedback);
        s.UpdateRun(run.Id, r => r with { Prompt = prompt });
        s.AddRunEvent(run.Id, "prompt", McpConnected
            ? $"Prompt built ({prompt.Length:N0} characters); the agent calls the desk's tools through MCP"
            : $"Prompt built ({prompt.Length:N0} characters); MCP isn't connected, so the desk ran the tools and put their results in the prompt");

        AgentTraceResult? trace = null;
        UnderwritingAgentBase? agent = null;
        var attempts = 0;
        if (!LiveSlots.Wait(0))
        {
            s.UpdateRun(run.Id, r => r with { Note = "Queued — waiting for the model" });
            s.AddRunEvent(run.Id, "queued", "Queued: three agents are already working on the model");
            await LiveSlots.WaitAsync(ct);
            s.UpdateRun(run.Id, r => r with { Note = null });
        }
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                attempts = attempt;
                try
                {
                    agent = _factory.Create(agentKey);
                    s.AddRunEvent(run.Id, "sent", $"Sent to {profile.AgentId}{(agent.Version is { } v ? $" v{v}" : "")} on Foundry (Responses API, streaming){(attempt > 1 ? $" · attempt {attempt}" : "")}");
                    s.ResetStream(run.Id);
                    var first = true;
                    await foreach (var ev in agent.RunStreamingTraceAsync(prompt, ct))
                    {
                        if (ev is AgentStreamingDelta d)
                        {
                            if (first)
                            {
                                first = false;
                                s.AddRunEvent(run.Id, "stream", "The model started writing its answer");
                            }
                            s.AppendStream(run.Id, d.Text);
                        }
                        else if (ev is AgentStreamingCompleted done) trace = done.Trace;
                    }
                    if (string.IsNullOrWhiteSpace(trace?.Text)) throw new InvalidOperationException("The agent returned no text.");
                    break;
                }
                catch (Exception ex) when (IsRateLimited(ex) && attempt < 4 && !ct.IsCancellationRequested)
                {
                    // Through MCP the agent starts again from the beginning: its earlier calls belong to the failed attempt.
                    if (McpConnected) s.RetagToolCalls(run.Id, $"{run.Id}·try{attempt}");
                    var wait = TimeSpan.FromSeconds(8 * attempt + Random.Shared.Next(0, 4));
                    s.UpdateRun(run.Id, r => r with { Note = $"Model busy — retrying in {wait.TotalSeconds:0} s", Attempts = attempt + 1 });
                    s.AddRunEvent(run.Id, "retry", $"Model busy (rate limit) on attempt {attempt} — retrying in {wait.TotalSeconds:0} s");
                    await Task.Delay(wait, ct);
                }
            }
        }
        finally
        {
            LiveSlots.Release();
        }

        var text = BaseAgent.StripSourceMarkers(trace!.Text);
        var items = SessionItems(trace.OutputItems);
        s.AddRunEvent(run.Id, "response", $"Response received in {DeskFmt.Seconds(TimeSpan.FromMilliseconds(trace.DurationMs))}: {Summarise(items)}");
        var notes = new List<string>();
        var payload = ParseLive(s, task, text, notes);
        s.AddRunEvent(run.Id, "guard", notes.Count == 0
            ? "Guardrails checked the figures, citations, withheld pages and planned calls: no corrections"
            : $"Guardrails made {DeskFmt.Plural(notes.Count, "correction")}");
        var rec = Settle(new AiRec(
            s.ReservedRecId(run.Id) ?? s.NextRecId(), task, item, agentKey, profile.AgentId, profile.Name, "live",
            $"{Model} (Foundry)", PromptVersion(agentKey), agent?.Version, trace.ResponseId, started, DateTimeOffset.UtcNow,
            payload, text, prompt, Sources(task, payload, trace.Citations.Select(c => c.Title)), notes, run.Id,
            Feedback: feedback, Items: items, Checks: DeskGuard.Audit(payload)));
        Apply(s, task, rec);
        s.AddRec(rec);
        s.AddRunEvent(run.Id, "stored", StoredEvent(rec));
        var note = notes.Count > 0 ? $"{DeskFmt.Plural(notes.Count, "guardrail correction")}" : null;
        if (attempts > 1) note = note is null ? $"done on attempt {attempts} (model busy)" : $"{note} · attempt {attempts}";
        s.UpdateRun(run.Id, r => r with { Status = "done", EndedAt = DateTimeOffset.UtcNow, RecId = rec.Id, Note = note, Attempts = attempts });
        return rec;
    }

    // ── Results ─────────────────────────────────────────────────────────────

    private static string OfflineText(object payload) =>
        payload is LetterPayload l ? l.Markdown : JsonSerializer.Serialize(payload, payload.GetType(), DeskPrompts.Json);

    private static IEnumerable<string> Chunks(string text, int size)
    {
        for (var i = 0; i < text.Length; i += size)
            yield return text.Substring(i, Math.Min(size, text.Length - i));
    }

    /// <summary>What the Foundry response held: MCP calls, searches, reasoning and the message.</summary>
    private static IReadOnlyList<SessionItem> SessionItems(IReadOnlyList<JsonElement> output)
    {
        var list = new List<SessionItem>();
        foreach (var item in output)
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("type", out var typeEl)) continue;
            var type = typeEl.GetString() ?? "";
            string? Prop(string name) => item.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            switch (type)
            {
                case "mcp_call":
                    list.Add(new SessionItem("mcp", $"{Prop("name") ?? "tool"}{(Prop("server_label") is { } l ? $" · {l}" : "")}{(Prop("error") is { Length: > 0 } e ? $" · error: {Short(e, 60)}" : "")}"));
                    break;
                case "mcp_list_tools":
                    list.Add(new SessionItem("mcp_list", $"listed the tools on {Prop("server_label") ?? "the MCP server"}"));
                    break;
                case "mcp_approval_request":
                    list.Add(new SessionItem("approval", $"{Prop("name") ?? "tool"} · approval request (auto-approved for reads)"));
                    break;
                case "message":
                    list.Add(new SessionItem("message", "the agent's answer"));
                    break;
                case "reasoning":
                    list.Add(new SessionItem("reasoning", "reasoning"));
                    break;
                default:
                    if (type.EndsWith("_call", StringComparison.Ordinal))
                        list.Add(new SessionItem("search", type.Replace("_call", "").Replace('_', ' ')));
                    break;
            }
        }
        return list;
    }

    private static string Summarise(IReadOnlyList<SessionItem> items)
    {
        var parts = new List<string>();
        var mcp = items.Count(i => i.Type == "mcp");
        if (mcp > 0) parts.Add(DeskFmt.Plural(mcp, "MCP tool call"));
        var search = items.Count(i => i.Type == "search");
        if (search > 0) parts.Add(DeskFmt.Plural(search, "knowledge search", "knowledge searches"));
        if (items.Any(i => i.Type == "message")) parts.Add("the answer");
        return parts.Count == 0 ? "the answer" : string.Join(" · ", parts);
    }

    /// <summary>Side effects of a finished task on the case (items for intake, the note draft for link-finding, the change note).</summary>
    private static void Apply(DeskState s, string task, AiRec rec)
    {
        switch (task)
        {
            case "intake" when rec.Payload is IntakePayload p:
                foreach (var line in s.Sc.Items)
                {
                    if (s.Item(line.N) is not null) continue;
                    var it = p.Items.FirstOrDefault(i => i.N == line.N);
                    s.UpsertItem(line.N, it?.Title, it?.Kind, it?.Basis, fromAgent: rec.Mode == "live");
                }
                break;
            case "link" when rec.Payload is LinkPayload lp:
                if (s.Sc.NoteTo is not null && !s.NoteShared) s.SetNoteDraft(string.IsNullOrWhiteSpace(lp.Note) ? null : lp.Note);
                break;
            case "changenote" when rec.Payload is ChangeNotePayload cp:
                s.Studio.SetChangeNote(cp.ChangeNote);
                break;
        }
    }

    private sealed record LinkDto(List<TaggedLine>? NeedToKnow, string? LinkFound, string? Suggested, List<string>? WhyItMatters, List<string>? WhyNot, string? Note, string? ExposureNote);

    private object ParseLive(DeskState s, string task, string text, List<string> notes)
    {
        var sc = s.Sc;
        var g = DeskGuard.For(s);
        if (task is "letter" or "close")
        {
            var md = Regex.Replace(text, @"(?im)^\s*Sources:.*$", "").Trim();
            var bad = g.UnknownFigures(md);
            if (bad.Count > 0)
            {
                notes.Add($"Letter: replaced — it contained {string.Join(", ", bad)}, which isn't a figure from the rules engine or the records.");
                return DeskOffline.Letter(s);
            }
            return new LetterPayload(md, s.Variation?.Id);
        }

        var json = ExtractJson(text);
        try
        {
            switch (task)
            {
                case "screen":
                {
                    // The tools did the screening; the banner always states what they found.
                    var fallback = DeskOffline.Screen(s);
                    var p = json is null ? null : JsonSerializer.Deserialize<ScreenPayload>(json, ParseOptions);
                    var withheld = s.Redactions().Sum(r => r.Passages);
                    if (p is not null && !string.IsNullOrWhiteSpace(p.Banner) && withheld > 0 && !p.Banner.Contains(withheld.ToString(), StringComparison.Ordinal))
                        notes.Add("Banner: replaced with the screen's own count of withheld passages.");
                    return fallback;
                }
                case "intake":
                {
                    var p = json is null ? null : JsonSerializer.Deserialize<IntakePayload>(json, ParseOptions);
                    var items = sc.Items.Select(l =>
                    {
                        var lineKind = l.Contractual ? "contractual" : "judgement";
                        var it = p?.Items?.FirstOrDefault(i => i?.N == l.N);
                        if (it is null)
                        {
                            notes.Add($"Item {l.N}: missing from the agent's split — taken from the request.");
                            return new IntakeItem(l.N, l.Title, lineKind, l.Basis, l.RuleSet);
                        }
                        var kind = it.Kind?.ToLowerInvariant() is "contractual" or "judgement" ? it.Kind.ToLowerInvariant() : lineKind;
                        if (kind != lineKind) notes.Add($"Item {l.N}: the agent called it {kind}; the request line is {lineKind}.");
                        return new IntakeItem(l.N, g.Check(it.Title, l.Title, $"Item {l.N} title", notes), kind, string.IsNullOrWhiteSpace(it.Basis) ? l.Basis : it.Basis!, l.RuleSet);
                    }).ToList();
                    return new IntakePayload(items, string.IsNullOrWhiteSpace(p?.Note) ? sc.IntakeNote : g.Check(p.Note, sc.IntakeNote, "Note", notes));
                }
                case "link":
                {
                    var f = DeskOffline.Link(s);
                    var p = json is null ? null : JsonSerializer.Deserialize<LinkDto>(json, ParseOptions);
                    if (p is null)
                    {
                        notes.Add("No JSON result — used the rules engine's result.");
                        return f;
                    }
                    var lines = (p.NeedToKnow ?? []).Where(l => l is not null && !string.IsNullOrWhiteSpace(l.Text)).Take(5).Select((l, i) =>
                        new TaggedLine(g.Check(l.Text, i < f.NeedToKnow.Count ? f.NeedToKnow[i].Text : "", $"What you need to know {i + 1}", notes), g.Resolve(l.Tag)))
                        .Where(l => l.Text.Length > 0).ToList();
                    var note = sc.NoteTo is null ? "" : g.Check(p.Note ?? p.ExposureNote, f.Note, "Note", notes);
                    if (sc.NoteTo is null && !string.IsNullOrWhiteSpace(p.Note ?? p.ExposureNote))
                        notes.Add("Note: dropped — no other team needs a note on this case.");
                    return new LinkPayload(lines.Count > 0 ? lines : f.NeedToKnow,
                        g.Check(p.LinkFound, f.LinkFound, "Link found", notes),
                        g.Check(p.Suggested, f.Suggested, "Suggested", notes),
                        g.CheckList(p.WhyItMatters, f.WhyItMatters, "Why it matters", notes),
                        g.CheckList(p.WhyNot, f.WhyNot, "Why it doesn't", notes),
                        note);
                }
                case "changenote":
                {
                    var f = DeskOffline.ChangeNote(s);
                    var p = json is null ? null : JsonSerializer.Deserialize<ChangeNotePayload>(json, ParseOptions);
                    if (p is null)
                    {
                        notes.Add("No JSON result — used the rules engine's result.");
                        return f;
                    }
                    return new ChangeNotePayload(
                        g.Check(p.ChangeNote, f.ChangeNote, "Change note", notes),
                        g.Check(p.AdviserVersion, f.AdviserVersion, "Adviser version", notes),
                        (p.EdgeCases ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).Take(12).ToList() is { Count: > 0 } edges ? edges : f.EdgeCases,
                        g.Check(p.ImpactSummary, f.ImpactSummary, "Impact", notes));
                }
            }

            if (DeskTasks.ItemOf(task) is { } n && sc.ItemOrNull(n) is { } item)
            {
                if (task.StartsWith("similar", StringComparison.Ordinal)) return ParseSimilar(item, json, g, notes);
                return item.Contractual ? ParseAction(s, item, json, g, notes) : ParseChain(s, item, json, g, notes);
            }
        }
        catch (JsonException ex)
        {
            notes.Add($"The agent's JSON didn't parse ({Short(ex.Message, 80)}) — used the rules engine's result.");
        }
        return DeskOffline.Payload(s, task);
    }

    private static ActionPayload ParseAction(DeskState s, ScenarioItem item, string? json, GuardScope g, List<string> notes)
    {
        var f = DeskOffline.Action(s, item);
        var p = json is null ? null : JsonSerializer.Deserialize<ActionPayload>(json, ParseOptions);
        if (p is null)
        {
            notes.Add("No JSON result — used the rules engine's result.");
            return f;
        }
        var option = DeskOutcomes.Match(item, p.Outcome) ?? DeskOutcomes.Match(item, p.Recommendation);
        if (option is null) notes.Add($"Outcome \"{p.Outcome ?? p.Recommendation}\": not one of the item's options — used the rules engine's outcome.");
        else if (!option.IsAvailable(s)) notes.Add($"Outcome \"{option.Outcome}\": the rules engine says it isn't available on this case — kept for the underwriter to see, but she can't choose it.");
        var reasons = (p.Reasons ?? []).Where(r => r is not null && !string.IsNullOrWhiteSpace(r.Text))
            .Select((r, i) => (r, text: g.UnknownFigures(r.Text), i))
            .Where(x =>
            {
                if (x.text.Count == 0) return true;
                notes.Add($"Reason {x.i + 1}: dropped — it contained {string.Join(", ", x.text)}, which isn't a figure from the rules engine or the records.");
                return false;
            })
            .Select(x => new CitedLine(DeskGuard.Tidy(x.r.Text), g.Cites(x.r.Cites, $"Reason {x.i + 1}", notes))).ToList();
        var allowed = option?.Calls is { Count: > 0 } oc ? oc : item.Options.SelectMany(o => o.Calls ?? []).Distinct().ToList();
        var calls = NormaliseCalls(p.PlannedCalls, allowed, option?.Calls ?? f.PlannedCalls, notes);
        return new ActionPayload(
            g.Check(p.Recommendation, f.Recommendation, "Recommendation", notes),
            reasons.Count > 0 ? reasons : f.Reasons, calls, Confidence(p.Confidence, f.Confidence),
            option?.Outcome ?? f.Outcome);
    }

    private static ChainPayload ParseChain(DeskState s, ScenarioItem item, string? json, GuardScope g, List<string> notes)
    {
        var sc = s.Sc;
        var f = DeskOffline.Chain(s, item);
        var p = json is null ? null : JsonSerializer.Deserialize<ChainPayload>(json, ParseOptions);
        if (p is null)
        {
            notes.Add("No JSON result — used the rules engine's result.");
            return f;
        }
        var withheld = DeskTools.GeneticPages(sc);
        var records = sc.RecordIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var evidence = (p.Evidence ?? []).Where(e => e is not null && !string.IsNullOrWhiteSpace(e.DocumentId)).Select(e =>
        {
            var known = f.Evidence.FirstOrDefault(x => x.DocumentId.Equals(e.DocumentId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (known is null && sc.DocumentOrNull(e.DocumentId) is { } doc) known = new ChainEvidence(doc.Id, doc.Title, doc.Summary, false);
            if (known is null && records.Contains(e.DocumentId.Trim())) known = new ChainEvidence(e.DocumentId.Trim().ToUpperInvariant(), e.Label ?? e.DocumentId, e.Note ?? "summary only", true);
            if (known is null)
            {
                notes.Add($"Evidence \"{e.Label ?? e.DocumentId}\": dropped — not a document or record on this case.");
                return null;
            }
            var label = string.IsNullOrWhiteSpace(e.Label) ? known.Label : e.Label!;
            if (withheld.Any(w => w.DocumentId == known.DocumentId && Regex.IsMatch(label, $@"p\.?\s?{w.Page}\b|p\.?\s?\d\s*[–-]\s*{w.Page}\b")))
            {
                notes.Add($"Evidence \"{label}\": the withheld page can't be cited — label corrected.");
                label = known.Label;
            }
            return new ChainEvidence(known.DocumentId, label, g.Check(e.Note, known.Note, $"Evidence {known.DocumentId}", notes), known.Restricted);
        }).OfType<ChainEvidence>().ToList();

        var findings = new List<CitedLine>();
        foreach (var (x, i) in (p.Findings ?? []).Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Text)).Select((x, i) => (x, i)))
        {
            var bad = g.UnknownFigures(x.Text);
            if (bad.Count > 0)
            {
                notes.Add($"Finding {i + 1}: dropped — it contained {string.Join(", ", bad)}, which isn't a figure from the rules engine or the records.");
                continue;
            }
            findings.Add(new CitedLine(DeskGuard.Tidy(x.Text), g.Cites(x.Cites, $"Finding {i + 1}", notes)));
        }

        var manual = p.Manual is not null && DeskRules.Lookup(p.Manual.Rule) is { } rule ? new ChainRule(rule.Id, string.IsNullOrWhiteSpace(p.Manual.Text) ? rule.Text : g.Check(p.Manual.Text, rule.Text, "Manual rule", notes)) : f.Manual;
        if (p.Manual is not null && DeskRules.Lookup(p.Manual.Rule) is null) notes.Add($"Manual rule \"{p.Manual.Rule}\": replaced — not a rule in either book's manual.");
        var also = p.AlsoChecked is not null && DeskRules.Lookup(p.AlsoChecked.Rule) is { } alsoRule
            ? new ChainRule(alsoRule.Id, g.Check(p.AlsoChecked.Text, "gives the same result", "Also checked", notes)) : f.AlsoChecked;
        var option = DeskOutcomes.Match(item, p.Outcome);
        if (option is null) notes.Add($"Outcome \"{p.Outcome}\": not one of the item's options — used the offline suggestion.");
        return new ChainPayload(evidence.Count > 0 ? evidence : f.Evidence, findings.Count > 0 ? findings : f.Findings, manual, also, option?.Outcome ?? f.Outcome,
            Confidence(p.Confidence, f.Confidence), g.CheckList(p.WouldChange, f.WouldChange, "What would change this", notes),
            string.IsNullOrWhiteSpace(p.NoneFound) ? f.NoneFound : g.Check(p.NoneFound, f.NoneFound, "None found", notes));
    }

    private static SimilarPayload ParseSimilar(ScenarioItem item, string? json, GuardScope g, List<string> notes)
    {
        var f = DeskOffline.Similar(item);
        var p = json is null ? null : JsonSerializer.Deserialize<SimilarPayload>(json, ParseOptions);
        if (p is null)
        {
            notes.Add("No JSON result — used the rules engine's result.");
            return f;
        }
        var cases = DeskSeed.Decisions(item.Topic).Select(d => d.Case).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var outliers = (p.Outliers ?? []).Where(o => o is not null && !string.IsNullOrWhiteSpace(o.Case)).Select(o =>
        {
            if (cases.Contains(o.Case.Trim())) return new SimilarOutlier(o.Case.Trim().ToUpperInvariant(), g.Check(o.Why, "", $"Outlier {o.Case}", notes));
            notes.Add($"Outlier {o.Case}: dropped — not among the similar decisions found.");
            return null;
        }).Where(o => o is not null && o.Why.Length > 0).Cast<SimilarOutlier>().ToList();
        return new SimilarPayload(g.Check(p.Summary, f.Summary, "Summary", notes), g.Check(p.ComparableBecause, f.ComparableBecause, "Comparable because", notes), outliers.Count > 0 ? outliers : f.Outliers);
    }

    /// <summary>Maps the agent's planned calls to the item's approved calls; anything else is dropped (the desk runs only approved actions, after a person decides).</summary>
    private static IReadOnlyList<string> NormaliseCalls(IReadOnlyList<string>? calls, IReadOnlyList<string> allowed, IReadOnlyList<string> fallback, List<string> notes)
    {
        static string Fn(string c) => c.Split('(')[0].Trim().ToLowerInvariant().Replace('_', '.');
        static HashSet<string> Tokens(string c) => Regex.Matches(c.ToLowerInvariant(), "[a-z0-9]+").Select(m => m.Value).ToHashSet();
        static double Jaccard(HashSet<string> a, HashSet<string> b) => a.Count + b.Count == 0 ? 0 : (double)a.Intersect(b).Count() / a.Union(b).Count();

        var result = new List<string>();
        foreach (var c in calls ?? [])
        {
            if (string.IsNullOrWhiteSpace(c)) continue;
            var tokens = Tokens(c);
            var best = allowed.Where(a => Fn(a) == Fn(c)).Select(a => (a, score: Jaccard(tokens, Tokens(a)))).OrderByDescending(x => x.score).FirstOrDefault();
            if (best.a is not null && best.score >= 0.4)
            {
                if (!result.Contains(best.a)) result.Add(best.a);
            }
            else notes.Add($"Planned call \"{c}\": dropped — the desk only runs the item's approved actions after a person decides.");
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
        return list.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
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
