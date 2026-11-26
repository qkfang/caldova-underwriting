using CaldovaUnderwriting.Agents;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>A decision item on the case: one line of the request, with its own logic, evidence and outcome.</summary>
public record DeskItem(int N, string Title, string Kind, string Basis, string RuleSet, string Short, bool FromAgent, ItemDecision? Decision)
{
    public bool Decided => Decision is not null;
}

/// <summary>
/// An AI recommendation, stored with the model, prompt version, sources and
/// tool calls used, and who accepted or changed it.
/// </summary>
public record AiRec(
    string Id, string Task, int? Item, string AgentKey, string AgentId, string AgentName, string Mode,
    string Model, string PromptVersion, string? AgentVersion, string? ResponseId,
    DateTimeOffset StartedAt, DateTimeOffset CompletedAt, object Payload, string RawText, string? Prompt,
    IReadOnlyList<string> Sources, IReadOnlyList<string> GuardNotes, string? RunId,
    string Status = "Proposed", string? DecidedBy = null, DateTimeOffset? DecidedAt = null, string? DecisionNote = null)
{
    public long DurationMs => (long)(CompletedAt - StartedAt).TotalMilliseconds;
    public T? As<T>() where T : class => Payload as T;
}

/// <summary>A run of one agent on one task, live (Foundry) or offline.</summary>
public record DeskRun(
    string Id, string Task, int? Item, string AgentKey, string Title, string Status, string Mode,
    DateTimeOffset StartedAt, DateTimeOffset? EndedAt = null, string? Error = null, string? RecId = null, string? Note = null)
{
    public bool Active => Status is "queued" or "running";
}

/// <summary>
/// The desk's data and state (simulated Dataverse tables) for the scenario,
/// shared by the screens, the MCP tools and the agent runner. Every change
/// raises <see cref="Changed"/> so open screens refresh as agents work.
/// </summary>
public sealed class DeskState
{
    private readonly object _gate = new();
    private long _toolSeq;
    private int _recSeq = 55100;
    private int _noteSeq;
    private int _runSeq;
    private DateTimeOffset? _seedClock;

    private readonly List<DeskItem> _items = new();
    private readonly List<Redaction> _redactions = new();
    private readonly HashSet<string> _screened = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DeskNote> _notes = new();
    private readonly List<AiRec> _recs = new();
    private readonly List<ToolCall> _toolCalls = new();
    private readonly List<EngineRunRecord> _engineRuns = new();
    private readonly List<DeskRun> _runs = new();

    public event Action? Changed;

    public bool RequestArrived { get; private set; }
    public bool CaseCreated { get; private set; }
    public DateTimeOffset? ArrivedAt { get; private set; }
    public DeskPolicy CurrentPolicy { get; private set; } = DeskSeed.Policy;
    public string? NoteDraft { get; private set; }
    public VariationRecord? Variation { get; private set; }
    public bool DisclosureStored { get; private set; }
    public DateTimeOffset? DisclosureStoredAt { get; private set; }
    public DeskStart StartedAs { get; private set; } = DeskStart.Morning;

    // Rules studio
    public FinTable? Draft { get; private set; }
    public string? DraftBy { get; private set; }
    public DateTimeOffset? DraftAt { get; private set; }
    public TestRun? Tests { get; private set; }
    public SimulationRun? Simulation { get; private set; }
    public string RuleStatus { get; private set; } = "None";
    public DateTimeOffset? SentForReviewAt { get; private set; }
    public string? RuleApprovedBy { get; private set; }
    public DateTimeOffset? RuleApprovedAt { get; private set; }
    public string? ChangeNoteText { get; private set; }

    /// <summary>Real time, or the scenario clock while the morning is being seeded.</summary>
    public DateTimeOffset Now()
    {
        lock (_gate)
        {
            if (_seedClock is { } t)
            {
                _seedClock = t.AddSeconds(7);
                return t;
            }
        }
        return DateTimeOffset.UtcNow;
    }

    internal void SetSeedClock(DateTimeOffset? at)
    {
        lock (_gate) _seedClock = at;
    }

    public void NotifyChanged() => Changed?.Invoke();

    // ── Reset ───────────────────────────────────────────────────────────────

    /// <summary>Clears the scenario. The runner fills in the morning's agent work for <see cref="DeskStart.Morning"/>.</summary>
    public void Clear(DeskStart start)
    {
        lock (_gate)
        {
            _items.Clear();
            _redactions.Clear();
            _screened.Clear();
            _notes.Clear();
            _recs.Clear();
            _toolCalls.Clear();
            _engineRuns.Clear();
            _runs.RemoveAll(r => !r.Active);
            _recSeq = 55100;
            _noteSeq = 0;
            RequestArrived = false;
            CaseCreated = false;
            ArrivedAt = null;
            CurrentPolicy = DeskSeed.Policy;
            NoteDraft = null;
            Variation = null;
            DisclosureStored = false;
            DisclosureStoredAt = null;
            StartedAs = start;
            Draft = null;
            DraftBy = null;
            DraftAt = null;
            Tests = null;
            Simulation = null;
            RuleStatus = "None";
            SentForReviewAt = null;
            RuleApprovedBy = null;
            RuleApprovedAt = null;
            ChangeNoteText = null;
        }
        NotifyChanged();
    }

    public void MarkRequestArrived(DateTimeOffset at)
    {
        lock (_gate)
        {
            RequestArrived = true;
            ArrivedAt = at;
        }
        NotifyChanged();
    }

    // ── Items and decisions ─────────────────────────────────────────────────

    public IReadOnlyList<DeskItem> Items()
    {
        lock (_gate) return _items.OrderBy(i => i.N).ToList();
    }

    public DeskItem? Item(int n)
    {
        lock (_gate) return _items.FirstOrDefault(i => i.N == n);
    }

    /// <summary>Creates or updates a decision item (intake). Only the request's own lines can become items.</summary>
    public DeskItem UpsertItem(int n, string? title, string? kind, string? basis, bool fromAgent)
    {
        var line = DeskSeed.RequestLines.FirstOrDefault(l => l.N == n)
            ?? throw new ArgumentException($"The request has no line {n}; it has {DeskSeed.RequestLines.Count}.");
        DeskItem item;
        lock (_gate)
        {
            var existing = _items.FirstOrDefault(i => i.N == n);
            item = new DeskItem(n,
                string.IsNullOrWhiteSpace(title) ? line.Title : title.Trim(),
                kind is "contractual" or "judgement" ? kind : line.Kind,
                string.IsNullOrWhiteSpace(basis) ? line.Basis : basis.Trim(),
                line.RuleSet, line.Short, fromAgent, existing?.Decision);
            if (existing is not null) _items.Remove(existing);
            _items.Add(item);
            CaseCreated = true;
        }
        NotifyChanged();
        return item;
    }

    public void RecordDecision(ItemDecision d)
    {
        lock (_gate)
        {
            var item = _items.FirstOrDefault(i => i.N == d.N) ?? throw new InvalidOperationException($"Item {d.N} isn't on the case yet.");
            _items[_items.IndexOf(item)] = item with { Decision = d };
            if (d.AiRecommendationId is { } recId)
            {
                var rec = _recs.FirstOrDefault(r => r.Id == recId);
                if (rec is not null)
                    _recs[_recs.IndexOf(rec)] = rec with
                    {
                        Status = d.AgreesWithAi ? "Accepted" : "Overridden",
                        DecidedBy = d.By, DecidedAt = d.At,
                        DecisionNote = d.AgreesWithAi ? d.Outcome : $"{d.Outcome} — {d.Reason}",
                    };
            }
        }
        NotifyChanged();
    }

    public int DecidedCount()
    {
        lock (_gate) return _items.Count(i => i.Decided);
    }

    // ── Screening ───────────────────────────────────────────────────────────

    public bool IsScreened(string documentId)
    {
        lock (_gate) return _screened.Contains(documentId);
    }

    public IReadOnlyList<Redaction> Redactions()
    {
        lock (_gate) return _redactions.ToList();
    }

    public bool AllScreened()
    {
        lock (_gate) return DeskSeed.Documents.All(d => _screened.Contains(d.Id));
    }

    internal void MarkScreened(string documentId, Redaction? redaction)
    {
        lock (_gate)
        {
            _screened.Add(documentId);
            if (redaction is not null && !_redactions.Any(r => r.DocumentId == redaction.DocumentId && r.Page == redaction.Page))
                _redactions.Add(redaction);
        }
        NotifyChanged();
    }

    // ── Notes ───────────────────────────────────────────────────────────────

    public IReadOnlyList<DeskNote> Notes()
    {
        lock (_gate) return _notes.ToList();
    }

    public bool ExposureShared
    {
        get { lock (_gate) return _notes.Any(n => n.To == DeskSeed.ApplicationNumber); }
    }

    public void SetNoteDraft(string? text)
    {
        lock (_gate) NoteDraft = text;
        NotifyChanged();
    }

    public DeskNote AddNote(string to, string text, string by, string? recId)
    {
        DeskNote note;
        lock (_gate)
        {
            note = new DeskNote($"NOTE-{3100 + ++_noteSeq}", to, text, by, DateTimeOffset.UtcNow, recId);
            _notes.Add(note);
        }
        NotifyChanged();
        return note;
    }

    // ── AI recommendations ──────────────────────────────────────────────────

    public string NextRecId()
    {
        lock (_gate) return $"#{++_recSeq}";
    }

    public IReadOnlyList<AiRec> Recs()
    {
        lock (_gate) return _recs.ToList();
    }

    /// <summary>The latest recommendation for a task (e.g. "link", "item2"), if any.</summary>
    public AiRec? Rec(string task)
    {
        lock (_gate) return _recs.LastOrDefault(r => r.Task == task && r.Status != "Superseded");
    }

    public void AddRec(AiRec rec)
    {
        lock (_gate)
        {
            for (var i = 0; i < _recs.Count; i++)
                if (_recs[i].Task == rec.Task && _recs[i].Status == "Proposed")
                    _recs[i] = _recs[i] with { Status = "Superseded" };
            _recs.Add(rec);
        }
        NotifyChanged();
    }

    public void UpdateRec(string id, Func<AiRec, AiRec> update)
    {
        lock (_gate)
        {
            var i = _recs.FindIndex(r => r.Id == id);
            if (i >= 0) _recs[i] = update(_recs[i]);
        }
        NotifyChanged();
    }

    // ── Tool calls (agent activity) ─────────────────────────────────────────

    public IReadOnlyList<ToolCall> ToolCalls()
    {
        lock (_gate) return _toolCalls.ToList();
    }

    public IReadOnlyList<ToolCall> ToolCallsForRun(string? runId)
    {
        if (runId is null) return [];
        lock (_gate) return _toolCalls.Where(t => t.RunId == runId).ToList();
    }

    /// <summary>
    /// Moves a failed attempt's tool calls off the run (a retried run starts
    /// again from the beginning). They stay in the audit, tagged with the attempt.
    /// </summary>
    public void RetagToolCalls(string runId, string attemptId)
    {
        lock (_gate)
        {
            for (var i = 0; i < _toolCalls.Count; i++)
                if (_toolCalls[i].RunId == runId)
                    _toolCalls[i] = _toolCalls[i] with { RunId = attemptId, Result = _toolCalls[i].Result + " (failed attempt)" };
        }
        NotifyChanged();
    }

    /// <summary>Records a tool call. A call from Foundry is attributed to the agent run it belongs to.</summary>
    public ToolCall LogTool(string tool, string display, string result, string? runId, string? agentKey, string mode, string actor, bool ok = true)
    {
        ToolCall call;
        lock (_gate)
        {
            var run = ResolveRun(runId, tool, agentKey);
            call = new ToolCall(++_toolSeq, NowUnlocked(), tool, display, result, run?.Id ?? runId, run?.AgentKey ?? agentKey, mode, actor, ok);
            _toolCalls.Add(call);
        }
        NotifyChanged();
        return call;
    }

    private DateTimeOffset NowUnlocked()
    {
        if (_seedClock is { } t)
        {
            _seedClock = t.AddSeconds(7);
            return t;
        }
        return DateTimeOffset.UtcNow;
    }

    private DeskRun? ResolveRun(string? runId, string tool, string? agentKey)
    {
        if (!string.IsNullOrWhiteSpace(runId))
        {
            var byId = _runs.FirstOrDefault(r => r.Id.Equals(runId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (byId is not null) return byId;
        }
        var active = _runs.Where(r => r.Active && (agentKey is null || r.AgentKey == agentKey)).ToList();
        var allowed = active.Where(r => AgentProfiles.Find(r.AgentKey)?.McpTools.Contains(tool) == true).ToList();
        return allowed.Count >= 1 ? allowed.OrderByDescending(r => r.StartedAt).First() : null;
    }

    // ── Rules engine runs ───────────────────────────────────────────────────

    public void LogEngineRun(string ruleSet, string version, string summary, string by)
    {
        lock (_gate) _engineRuns.Add(new EngineRunRecord(NowUnlocked(), ruleSet, version, summary, by));
        NotifyChanged();
    }

    public IReadOnlyList<EngineRunRecord> EngineRuns()
    {
        lock (_gate) return _engineRuns.ToList();
    }

    // ── Runs ────────────────────────────────────────────────────────────────

    public DeskRun StartRun(string task, int? item, string agentKey, string title, string mode)
    {
        DeskRun run;
        lock (_gate)
        {
            run = new DeskRun($"R-{4200 + ++_runSeq}", task, item, agentKey, title, "running", mode, NowUnlocked());
            _runs.Add(run);
        }
        NotifyChanged();
        return run;
    }

    public void UpdateRun(string id, Func<DeskRun, DeskRun> update)
    {
        lock (_gate)
        {
            var i = _runs.FindIndex(r => r.Id == id);
            if (i >= 0) _runs[i] = update(_runs[i]);
        }
        NotifyChanged();
    }

    public IReadOnlyList<DeskRun> Runs()
    {
        lock (_gate) return _runs.ToList();
    }

    public DeskRun? ActiveRun(string task)
    {
        lock (_gate) return _runs.LastOrDefault(r => r.Task == task && r.Active);
    }

    public bool AnyActiveRuns()
    {
        lock (_gate) return _runs.Any(r => r.Active);
    }

    // ── Close: variation and disclosure record ──────────────────────────────

    public void ApplyVariation(VariationRecord variation, DeskPolicy updated)
    {
        lock (_gate)
        {
            Variation = variation;
            CurrentPolicy = updated;
            DisclosureStored = true;
            DisclosureStoredAt = variation.At;
        }
        NotifyChanged();
    }

    // ── Rules studio ────────────────────────────────────────────────────────

    public void CreateDraft(FinTable draft, string by)
    {
        lock (_gate)
        {
            Draft = draft;
            DraftBy = by;
            DraftAt = DateTimeOffset.UtcNow;
            Tests = null;
            Simulation = null;
            RuleStatus = "Draft";
            SentForReviewAt = null;
            RuleApprovedBy = null;
            RuleApprovedAt = null;
        }
        NotifyChanged();
    }

    public void SetDraftMultiple(string band, int multiple)
    {
        lock (_gate)
        {
            if (Draft is null || RuleStatus != "Draft") return;
            Draft = Draft with { Bands = Draft.Bands.Select(b => b.Band == band ? b with { Multiple = Math.Clamp(multiple, 1, 40) } : b).ToList() };
            Tests = null;
            Simulation = null;
        }
        NotifyChanged();
    }

    public void SetTests(TestRun run)
    {
        lock (_gate) Tests = run;
        NotifyChanged();
    }

    public void SetSimulation(SimulationRun run)
    {
        lock (_gate) Simulation = run;
        NotifyChanged();
    }

    public void SetChangeNote(string? text)
    {
        lock (_gate) ChangeNoteText = text;
        NotifyChanged();
    }

    public bool SendForReview()
    {
        lock (_gate)
        {
            if (RuleStatus != "Draft" || Tests is not { AllPass: true } || Simulation is null) return false;
            RuleStatus = "In review";
            SentForReviewAt = DateTimeOffset.UtcNow;
        }
        NotifyChanged();
        return true;
    }

    public bool ApproveRuleChange(string by)
    {
        lock (_gate)
        {
            if (RuleStatus != "In review") return false;
            RuleStatus = "Approved";
            RuleApprovedBy = by;
            RuleApprovedAt = DateTimeOffset.UtcNow;
        }
        NotifyChanged();
        return true;
    }

    public void ReturnRuleChange()
    {
        lock (_gate)
        {
            if (RuleStatus != "In review") return;
            RuleStatus = "Draft";
            SentForReviewAt = null;
        }
        NotifyChanged();
    }
}
