using System.Text;
using CaldovaUnderwriting.Agents;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>A decision item on the case: one line of the request, with its own logic, evidence and outcome.</summary>
public record DeskItem(int N, string Title, string Kind, string Basis, string RuleSet, string Short, bool FromAgent, ItemDecision? Decision)
{
    /// <summary>Decided by a person with the authority it needs (co-signed when that was required).</summary>
    public bool Decided => Decision is { AwaitingCoSign: false };

    public bool AwaitingCoSign => Decision is { AwaitingCoSign: true };
}

/// <summary>
/// An AI recommendation, stored with the model, prompt version, sources and
/// tool calls used, what the guardrails checked, and who accepted or changed it.
/// </summary>
public record AiRec(
    string Id, string Task, int? Item, string AgentKey, string AgentId, string AgentName, string Mode,
    string Model, string PromptVersion, string? AgentVersion, string? ResponseId,
    DateTimeOffset StartedAt, DateTimeOffset CompletedAt, object Payload, string RawText, string? Prompt,
    IReadOnlyList<string> Sources, IReadOnlyList<string> GuardNotes, string? RunId,
    string Status = "Proposed", string? DecidedBy = null, DateTimeOffset? DecidedAt = null, string? DecisionNote = null,
    string? Feedback = null, IReadOnlyList<SessionItem>? Items = null, GuardReport? Checks = null)
{
    public long DurationMs => (long)(CompletedAt - StartedAt).TotalMilliseconds;
    public T? As<T>() where T : class => Payload as T;
}

/// <summary>A run of one agent on one task, live (Foundry) or offline.</summary>
public record DeskRun(
    string Id, string Task, int? Item, string AgentKey, string Title, string Status, string Mode,
    DateTimeOffset StartedAt, DateTimeOffset? EndedAt = null, string? Error = null, string? RecId = null, string? Note = null,
    string? Feedback = null, string? Prompt = null, int Attempts = 1)
{
    public bool Active => Status is "queued" or "running";
}

/// <summary>An end-to-end run of a scenario: live or offline, pausing at each human review or following the scenario's script.</summary>
public record AutoRun(bool Live, bool PauseAtReviews, DateTimeOffset StartedAt, string? Waiting = null, string? Note = null);

/// <summary>
/// The rules studio, shared by every scenario: the FIN-NV draft, its tests,
/// the impact simulation and the approval. Changes take effect only once
/// compliance approves them, and only for new requests.
/// </summary>
public sealed class RulesStudio
{
    private readonly object _gate = new();
    private readonly Action _notify;

    public RulesStudio(Action notify) => _notify = notify;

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

    public void Clear()
    {
        lock (_gate)
        {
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
        _notify();
    }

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
        _notify();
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
        _notify();
    }

    public void SetTests(TestRun run)
    {
        lock (_gate) Tests = run;
        _notify();
    }

    public void SetSimulation(SimulationRun run)
    {
        lock (_gate) Simulation = run;
        _notify();
    }

    public void SetChangeNote(string? text)
    {
        lock (_gate) ChangeNoteText = text;
        _notify();
    }

    public bool SendForReview()
    {
        lock (_gate)
        {
            if (RuleStatus != "Draft" || Tests is not { AllPass: true } || Simulation is null) return false;
            RuleStatus = "In review";
            SentForReviewAt = DateTimeOffset.UtcNow;
        }
        _notify();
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
        _notify();
        return true;
    }

    public bool ReturnRuleChange()
    {
        lock (_gate)
        {
            if (RuleStatus != "In review") return false;
            RuleStatus = "Draft";
            SentForReviewAt = null;
        }
        _notify();
        return true;
    }
}

/// <summary>
/// Every scenario on the desk, each with its own case state, and the rules
/// studio they share. Screens pick a scenario by its key (or case number,
/// person or policy); MCP tool calls find theirs by run id or case number.
/// </summary>
public sealed class DeskHub
{
    private readonly List<DeskState> _states;
    private int _runSeq;
    private string _activeKey;

    public DeskHub()
    {
        _states = DeskScenarios.All.Select(sc => new DeskState(sc, this)).ToList();
        _activeKey = _states[0].Key;
        Studio = new RulesStudio(() => RulesState.NotifyChanged());
    }

    /// <summary>Raised when anything on any scenario changes.</summary>
    public event Action? Changed;

    public IReadOnlyList<DeskState> States => _states;

    public RulesStudio Studio { get; }

    /// <summary>The scenario whose case exposes the rules gap (the rules studio's work belongs to it).</summary>
    public DeskState RulesState => _states.FirstOrDefault(s => s.Sc.RulesChange) ?? _states[0];

    /// <summary>The scenario a person last opened (used when a call doesn't say which case it's for).</summary>
    public DeskState Active => Get(_activeKey);

    public void SetActive(string key)
    {
        if (_states.Any(s => s.Key == key)) _activeKey = key;
    }

    public DeskState Get(string key) => _states.First(s => s.Key == key);

    /// <summary>Finds a scenario by key, case number, person id or policy number.</summary>
    public DeskState? Find(string? value) => string.IsNullOrWhiteSpace(value) ? null : _states.FirstOrDefault(s => s.Sc.Matches(value));

    public DeskState? ByRun(string? runId) =>
        string.IsNullOrWhiteSpace(runId) ? null : _states.FirstOrDefault(s => s.HasRun(runId.Trim()));

    /// <summary>The scenario an MCP tool call belongs to: its run, else its case, else the one agent working, else the one a person last opened.</summary>
    public DeskState ForCall(string? runId, string? caseNumber)
    {
        if (ByRun(runId) is { } byRun) return byRun;
        if (Find(caseNumber) is { } byCase) return byCase;
        var working = _states.Where(s => s.AnyActiveRuns()).ToList();
        return working.Count == 1 ? working[0] : Active;
    }

    internal string NextRunId() => $"R-{4200 + Interlocked.Increment(ref _runSeq)}";

    internal void RaiseChanged() => Changed?.Invoke();
}

/// <summary>
/// One scenario's data and state (simulated Dataverse tables), shared by the
/// screens, the MCP tools and the agent runner. Every change raises
/// <see cref="Changed"/> so open screens refresh as agents work.
/// </summary>
public sealed class DeskState
{
    private readonly object _gate = new();
    private long _toolSeq;
    private int _recSeq;
    private int _noteSeq;
    private int _taskSeq;
    private DateTimeOffset? _seedClock;

    private readonly List<DeskItem> _items = new();
    private readonly List<Redaction> _redactions = new();
    private readonly HashSet<string> _screened = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DeskNote> _notes = new();
    private readonly List<DeskTask> _tasks = new();
    private readonly List<AiRec> _recs = new();
    private readonly List<ToolCall> _toolCalls = new();
    private readonly List<EngineRunRecord> _engineRuns = new();
    private readonly List<DeskRun> _runs = new();
    private readonly List<StepReview> _reviews = new();
    private readonly Dictionary<string, List<RunEvent>> _events = new();
    private readonly Dictionary<string, StringBuilder> _streams = new();
    private readonly Dictionary<string, string> _reservedRecIds = new();

    private long _lastStreamNotify;
    private int _streamNotifyPending;

    public DeskState(DeskScenario sc, DeskHub hub)
    {
        Sc = sc;
        Hub = hub;
        _recSeq = sc.RecBase;
        CurrentPolicy = sc.Policy;
    }

    public DeskScenario Sc { get; }
    public DeskHub Hub { get; }
    public string Key => Sc.Key;
    public RulesStudio Studio => Hub.Studio;

    public event Action? Changed;

    public bool RequestArrived { get; private set; }
    public bool CaseCreated { get; private set; }
    public DateTimeOffset? ArrivedAt { get; private set; }
    public DeskPolicy CurrentPolicy { get; private set; }
    public string? NoteDraft { get; private set; }
    public VariationRecord? Variation { get; private set; }
    public bool DisclosureStored { get; private set; }
    public DateTimeOffset? DisclosureStoredAt { get; private set; }
    public DeskStart StartedAs { get; private set; } = DeskStart.Morning;
    public AutoRun? Auto { get; private set; }

    /// <summary>Real time, or the scenario clock while the morning is being seeded.</summary>
    public DateTimeOffset Now()
    {
        lock (_gate) return NowUnlocked();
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

    internal void SetSeedClock(DateTimeOffset? at)
    {
        lock (_gate) _seedClock = at;
    }

    public void NotifyChanged()
    {
        Changed?.Invoke();
        Hub.RaiseChanged();
    }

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
            _tasks.Clear();
            _recs.Clear();
            _toolCalls.Clear();
            _engineRuns.Clear();
            _runs.RemoveAll(r => !r.Active);
            _reviews.Clear();
            _reservedRecIds.Clear();
            foreach (var id in _events.Keys.Where(id => !_runs.Any(r => r.Id == id)).ToList()) _events.Remove(id);
            foreach (var id in _streams.Keys.Where(id => !_runs.Any(r => r.Id == id)).ToList()) _streams.Remove(id);
            _recSeq = Sc.RecBase;
            _noteSeq = 0;
            _taskSeq = 0;
            RequestArrived = false;
            CaseCreated = false;
            ArrivedAt = null;
            CurrentPolicy = Sc.Policy;
            NoteDraft = null;
            Variation = null;
            DisclosureStored = false;
            DisclosureStoredAt = null;
            StartedAs = start;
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

    public void SetAuto(AutoRun? auto)
    {
        lock (_gate) Auto = auto;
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
        var line = Sc.ItemOrNull(n)
            ?? throw new ArgumentException($"The request has no line {n}; it has {Sc.Items.Count} (1–{Sc.Items.Count}).");
        var lineKind = line.Contractual ? "contractual" : "judgement";
        DeskItem item;
        lock (_gate)
        {
            var existing = _items.FirstOrDefault(i => i.N == n);
            item = new DeskItem(n,
                string.IsNullOrWhiteSpace(title) ? line.Title : title.Trim(),
                kind is "contractual" or "judgement" ? kind : lineKind,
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
            var similar = _recs.FindLastIndex(r => r.Task == $"similar{d.N}" && r.Status == "Proposed");
            if (similar >= 0)
                _recs[similar] = _recs[similar] with { Status = "Considered", DecidedBy = d.By, DecidedAt = d.At, DecisionNote = $"Considered in item {d.N}'s decision" };
        }
        NotifyChanged();
    }

    public ItemDecision? UpdateDecision(int n, Func<ItemDecision, ItemDecision> update)
    {
        ItemDecision? d = null;
        lock (_gate)
        {
            var item = _items.FirstOrDefault(i => i.N == n);
            if (item?.Decision is null) return null;
            d = update(item.Decision);
            _items[_items.IndexOf(item)] = item with { Decision = d };
        }
        NotifyChanged();
        return d;
    }

    public int DecidedCount()
    {
        lock (_gate) return _items.Count(i => i.Decided);
    }

    /// <summary>Takes a decision off an item (a co-signer sent it back); its AI recommendation is open again.</summary>
    public void ClearDecision(int n)
    {
        lock (_gate)
        {
            var item = _items.FirstOrDefault(i => i.N == n);
            if (item?.Decision is null) return;
            var recId = item.Decision.AiRecommendationId;
            _items[_items.IndexOf(item)] = item with { Decision = null };
            var i = recId is null ? -1 : _recs.FindIndex(r => r.Id == recId);
            if (i >= 0) _recs[i] = _recs[i] with { Status = "Proposed", DecidedBy = null, DecidedAt = null, DecisionNote = null };
            var similar = _recs.FindLastIndex(r => r.Task == $"similar{n}" && r.Status == "Considered");
            if (similar >= 0) _recs[similar] = _recs[similar] with { Status = "Proposed", DecidedBy = null, DecidedAt = null, DecisionNote = null };
        }
        NotifyChanged();
    }

    /// <summary>Every request line has an item, and a person has decided each one.</summary>
    public bool AllDecided
    {
        get { lock (_gate) return _items.Count >= Sc.Items.Count && _items.All(i => i.Decided); }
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
        lock (_gate) return Sc.Documents.All(d => _screened.Contains(d.Id));
    }

    public int ScreenedCount()
    {
        lock (_gate) return Sc.Documents.Count(d => _screened.Contains(d.Id));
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

    // ── Notes and tasks ─────────────────────────────────────────────────────

    public IReadOnlyList<DeskNote> Notes()
    {
        lock (_gate) return _notes.ToList();
    }

    /// <summary>The link-finding agent's note has been shared with the linked record's team.</summary>
    public bool NoteShared
    {
        get { lock (_gate) return Sc.NoteTo is { } to && _notes.Any(n => n.To == to.Record); }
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
            note = new DeskNote($"NOTE-{3100 + Math.Max(0, Sc.RecBase / 1000 - 55) * 100 + ++_noteSeq}", to, text, by, NowUnlocked(), recId);
            _notes.Add(note);
        }
        NotifyChanged();
        return note;
    }

    public IReadOnlyList<DeskTask> Tasks()
    {
        lock (_gate) return _tasks.ToList();
    }

    public DeskTask AddTask(string kind, string text, string by, int? item = null)
    {
        DeskTask task;
        lock (_gate)
        {
            var existing = _tasks.FirstOrDefault(t => t.Kind == kind && t.Text == text);
            if (existing is not null) return existing;
            task = new DeskTask($"TASK-{Sc.RecBase / 100 * 10 + ++_taskSeq}", kind, text, by, NowUnlocked(), item);
            _tasks.Add(task);
        }
        NotifyChanged();
        return task;
    }

    // ── AI recommendations ──────────────────────────────────────────────────

    public string NextRecId()
    {
        lock (_gate) return $"#{++_recSeq}";
    }

    /// <summary>The recommendation id an agent reserves with dataverse_create during a run (the same id for the whole run).</summary>
    public string ReserveRecId(string? runId)
    {
        lock (_gate)
        {
            if (runId is not null && _reservedRecIds.TryGetValue(runId, out var existing)) return existing;
            var id = $"#{++_recSeq}";
            if (runId is not null) _reservedRecIds[runId] = id;
            return id;
        }
    }

    public string? ReservedRecId(string runId)
    {
        lock (_gate) return _reservedRecIds.TryGetValue(runId, out var id) ? id : null;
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

    public AiRec? RecById(string? id)
    {
        if (id is null) return null;
        lock (_gate) return _recs.FirstOrDefault(r => r.Id == id);
    }

    public IReadOnlyList<AiRec> RecsFor(string task)
    {
        lock (_gate) return _recs.Where(r => r.Task == task).ToList();
    }

    public void AddRec(AiRec rec)
    {
        lock (_gate)
        {
            for (var i = 0; i < _recs.Count; i++)
                if (_recs[i].Task == rec.Task && _recs[i].Status is "Proposed" or "Returned" or "Applied")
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

    // ── Runs, their events and live output ──────────────────────────────────

    public DeskRun StartRun(string task, int? item, string agentKey, string title, string mode, string? feedback = null)
    {
        DeskRun run;
        lock (_gate)
        {
            run = new DeskRun(Hub.NextRunId(), task, item, agentKey, title, "running", mode, NowUnlocked(), Feedback: feedback);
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

    public DeskRun? Run(string? id)
    {
        if (id is null) return null;
        lock (_gate) return _runs.FirstOrDefault(r => r.Id == id);
    }

    public bool HasRun(string id)
    {
        lock (_gate) return _runs.Any(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    public DeskRun? ActiveRun(string task)
    {
        lock (_gate) return _runs.LastOrDefault(r => r.Task == task && r.Active);
    }

    public DeskRun? LastRun(string task)
    {
        lock (_gate) return _runs.LastOrDefault(r => r.Task == task);
    }

    public bool AnyActiveRuns()
    {
        lock (_gate) return _runs.Any(r => r.Active);
    }

    public void AddRunEvent(string runId, string kind, string text)
    {
        lock (_gate)
        {
            if (!_events.TryGetValue(runId, out var list)) _events[runId] = list = new List<RunEvent>();
            list.Add(new RunEvent(NowUnlocked(), kind, text));
        }
        NotifyChanged();
    }

    public IReadOnlyList<RunEvent> RunEvents(string? runId)
    {
        if (runId is null) return [];
        lock (_gate) return _events.TryGetValue(runId, out var list) ? list.ToList() : [];
    }

    /// <summary>Appends the model's output as it streams; screens refresh a few times a second, not on every token.</summary>
    public void AppendStream(string runId, string text)
    {
        lock (_gate)
        {
            if (!_streams.TryGetValue(runId, out var sb)) _streams[runId] = sb = new StringBuilder();
            sb.Append(text);
        }
        var now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastStreamNotify) > 300)
        {
            Interlocked.Exchange(ref _lastStreamNotify, now);
            NotifyChanged();
        }
        else if (Interlocked.Exchange(ref _streamNotifyPending, 1) == 0)
        {
            _ = Task.Delay(320).ContinueWith(_ =>
            {
                Interlocked.Exchange(ref _streamNotifyPending, 0);
                Interlocked.Exchange(ref _lastStreamNotify, Environment.TickCount64);
                NotifyChanged();
            }, TaskScheduler.Default);
        }
    }

    public void ResetStream(string runId)
    {
        lock (_gate) _streams.Remove(runId);
        NotifyChanged();
    }

    public string? Stream(string? runId)
    {
        if (runId is null) return null;
        lock (_gate) return _streams.TryGetValue(runId, out var sb) ? sb.ToString() : null;
    }

    // ── Human reviews of each step ──────────────────────────────────────────

    public IReadOnlyList<StepReview> Reviews()
    {
        lock (_gate) return _reviews.ToList();
    }

    public IReadOnlyList<StepReview> ReviewsFor(string stepId)
    {
        lock (_gate) return _reviews.Where(r => r.StepId == stepId).ToList();
    }

    public StepReview? LastReview(string stepId)
    {
        lock (_gate) return _reviews.LastOrDefault(r => r.StepId == stepId);
    }

    public void AddReview(StepReview review)
    {
        lock (_gate) _reviews.Add(review);
        NotifyChanged();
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
}
