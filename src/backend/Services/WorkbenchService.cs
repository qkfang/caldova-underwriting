using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CaldovaUnderwriting.Agents;
using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

/// <summary>One event streamed to the workbench page.</summary>
public record WorkbenchEvent(int Index, string Kind, object Data, DateTimeOffset At);

/// <summary>
/// A workbench run of one case. Events are kept for the life of the session so
/// the page can reconnect, and a broadcast signal wakes every reader.
/// </summary>
public class WorkbenchSession
{
    private readonly List<WorkbenchEvent> _events = new();
    private TaskCompletionSource _signal = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public WorkbenchSession(string id, UwCase c, string mode)
    {
        Id = id;
        Case = c;
        Mode = mode;
    }

    public string Id { get; }
    public UwCase Case { get; }
    public string Mode { get; set; }
    public bool Completed { get; private set; }
    public DateTimeOffset Started { get; } = DateTimeOffset.UtcNow;
    public TaskCompletionSource<ApprovalRecord> Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool AwaitingApproval { get; set; }
    public string? RequiredApprover { get; set; }
    public ConcurrentDictionary<string, AgentProfile> ActiveSteps { get; } = new();
    public List<(string Persona, string Name, string Text)> Notes { get; } = new();
    public int LiveSteps;

    public void Append(string kind, object data)
    {
        lock (_events)
        {
            _events.Add(new WorkbenchEvent(_events.Count, kind, data, DateTimeOffset.UtcNow));
            if (kind == "done") Completed = true;
            var s = _signal;
            _signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            s.TrySetResult();
        }
    }

    public async Task<IReadOnlyList<WorkbenchEvent>> ReadFromAsync(int index, CancellationToken ct)
    {
        Task wait;
        lock (_events)
        {
            if (_events.Count > index) return _events.Skip(index).ToList();
            if (Completed) return [];
            wait = _signal.Task;
        }
        await wait.WaitAsync(ct);
        lock (_events) return _events.Skip(index).ToList();
    }
}

/// <summary>
/// The Underwriting Workbench: runs Caldova Life's agent team on a case, end to
/// end. Intake → (Team Leader plan) → STP issue, or Evidence → Medical ∥
/// Financial → Reinsurance → Decision → human approval → Issue → Quality.
/// Live mode runs the Foundry agents (streaming their text; their MCP tool calls
/// show up as system interactions); offline mode replays deterministic
/// narratives built from the same rules. A live run that can't reach Foundry
/// switches to offline and still completes.
/// </summary>
public class WorkbenchService
{
    private static readonly TimeSpan ApprovalTimeout = TimeSpan.FromMinutes(30);

    private readonly UnderwritingAgentFactory _factory;
    private readonly CaldovaSystems _systems;
    private readonly ILogger<WorkbenchService> _logger;
    private readonly ConcurrentDictionary<string, WorkbenchSession> _sessions = new(StringComparer.OrdinalIgnoreCase);

    public WorkbenchService(UnderwritingAgentFactory factory, CaldovaSystems systems, ILogger<WorkbenchService> logger)
    {
        _factory = factory;
        _systems = systems;
        _logger = logger;
    }

    public bool IsConfigured => _factory.IsConfigured;

    public WorkbenchSession? Get(string id) => _sessions.TryGetValue(id, out var s) ? s : null;

    public WorkbenchSession Start(UwCase c, bool offline)
    {
        // A rerun of the same case replaces any earlier session's state.
        foreach (var old in _sessions.Values.Where(s => s.Case.CaseNumber == c.CaseNumber && !s.Completed))
            old.Gate.TrySetCanceled();

        var mode = !offline && _factory.IsConfigured ? "live" : "offline";
        var session = new WorkbenchSession(Guid.NewGuid().ToString("N"), c, mode);
        _sessions[session.Id] = session;
        _ = Task.Run(() => RunAsync(session));
        return session;
    }

    public bool Decide(string sessionId, string action, string? note)
    {
        var s = Get(sessionId);
        if (s is null || !s.AwaitingApproval) return false;
        var approver = s.RequiredApprover ?? ScenarioCases.SeniorUnderwriter;
        var record = _systems.RecordApproval(s.Case, approver, action == "approve" ? "approved" : "returned", note ?? string.Empty);
        s.AwaitingApproval = false;
        return s.Gate.TrySetResult(record);
    }

    // ── Orchestration ─────────────────────────────────────────────────────────
    private async Task RunAsync(WorkbenchSession s)
    {
        var c = s.Case;
        var sw = Stopwatch.StartNew();
        _systems.ResetCase(c.CaseNumber);

        void OnLogged(IntegrationEvent e)
        {
            if (!string.Equals(e.CaseNumber, c.CaseNumber, StringComparison.OrdinalIgnoreCase) || s.Completed) return;
            s.Append("system", new
            {
                e.Seq, e.System, icon = e.Icon, e.Operation, e.Summary, actor = Attribute(s, e.Actor), e.Kind,
                time = e.At.ToLocalTime().ToString("HH:mm:ss"),
            });
        }

        _systems.Log.Logged += OnLogged;
        try
        {
            s.Append("session", new
            {
                sessionId = s.Id, caseNumber = c.CaseNumber, mode = s.Mode, mcp = _factory.Options.McpConfigured,
                lifeInsured = c.Life.Name, channel = c.Channel, flow = c.Flow,
            });
            Info(s, s.Mode == "live"
                ? $"Live run: Caldova Life's Foundry agents ({_factory.Options.ModelDeploymentName}) work the case{(_factory.Options.McpConfigured ? " and call Caldova's systems through MCP" : ", with system results supplied in their prompts (MCP isn't connected in this environment)")}."
                : "Offline run: Foundry isn't configured here, so each agent's work is replayed from the case facts with the same rules.");

            // ── Intake ──
            Stage(s, "Intake", "active");
            if (c.IsPaper)
            {
                Info(s, $"📬 {Fmt.Date(c.Lodged)} — paper application arrives in the mailroom; document capture scans and extracts it.");
                var form = c.Documents.FirstOrDefault(d => d.Type == "Application form");
                if (form is not null) _systems.CaptureDocument(c, form, "Document capture");
            }
            else
                Info(s, $"🖥️ {Fmt.Date(c.Lodged)} — {c.Adviser.Name} lodges the {c.RequestType.ToLowerInvariant()} through the adviser portal.");

            await RunStepAsync(s, AgentProfiles.Intake, "Triage the application",
                "Triage this case. Use case_getApplication, adviser_checkRegistration, mdm_findCustomer and rules_runAutomatedUnderwriting.",
                DateOnly.FromDateTime(c.Lodged),
                offlineTools: () =>
                {
                    _systems.GetApplication(c, Persona(AgentProfiles.Intake));
                    _systems.CheckAdviser(c, Persona(AgentProfiles.Intake));
                    _systems.FindCustomer(c, Persona(AgentProfiles.Intake));
                    _systems.RunRules(c, Persona(AgentProfiles.Intake));
                });

            var rules = UnderwritingManual.RunRulesEngine(c);
            _systems.OpenWorkflowCase(c, rules);

            var planText = await RunStepAsync(s, AgentProfiles.TeamLeader, "Plan the case",
                "Plan this case after intake. Start with the JSON plan in a ```json block (route, specialists, priority, approver, reasons), then give a short plan in plain English.",
                DateOnly.FromDateTime(c.Lodged));
            var (plan, corrections) = WorkbenchPlan.Guard(WorkbenchPlan.Parse(planText), c);
            s.Append("plan", new { plan.Route, plan.Specialists, plan.Priority, plan.Approver, plan.Reasons, plan.Source, corrections });
            Stage(s, "Intake", "done");

            if (plan.Stp)
            {
                Stage(s, "Decide", "active");
                Info(s, "⚡ STP: the rules engine accepted the case at standard rates inside the mandate — no person needs to touch it.");
                _systems.PublishEvent(c, "uw.decision.stp", "Rules engine");
                Stage(s, "Decide", "done");
                await IssueAndAssureAsync(s, plan, null);
            }
            else
            {
                // ── Evidence ──
                if (plan.Specialists.Contains("evidence"))
                {
                    Stage(s, "Evidence", "active");
                    await ReplayEvidenceTimelineAsync(s);
                    var lastEvidence = c.Evidence.Where(e => e.Received is not null).Select(e => e.Received!.Value).DefaultIfEmpty(DateOnly.FromDateTime(c.Lodged)).Max();
                    await RunStepAsync(s, AgentProfiles.Evidence, "Evidence and follow-ups",
                        "The workflow ordered the evidence this case needs and it has come back (see the timeline). Use evidence_getRequirements and evidence_getDocument, record any chase with evidence_chaseRequirement, and report status, follow-ups, extracted facts and anything to clarify.",
                        lastEvidence,
                        offlineTools: () =>
                        {
                            _systems.GetRequirements(c, Persona(AgentProfiles.Evidence));
                            _systems.GetDocument(c, "all", Persona(AgentProfiles.Evidence));
                            foreach (var q in c.Clarifications)
                                _systems.Log.Log(c.CaseNumber, Systems.AdviserPortal, "Clarification request", $"Neutral question to {c.Adviser.Name}: please confirm the 'awaiting tests' answer with the client", Persona(AgentProfiles.Evidence), "write");
                        });
                    Stage(s, "Evidence", "done");
                }

                // ── Assess: medical ∥ financial, then reinsurance ──
                Stage(s, "Assess", "active");
                var assessDate = c.Evidence.Where(e => e.Received is not null).Select(e => e.Received!.Value).DefaultIfEmpty(DateOnly.FromDateTime(c.Lodged)).Max();
                var parallel = new List<Task>();
                if (plan.Specialists.Contains("medical"))
                    parallel.Add(RunStepAsync(s, AgentProfiles.Medical, "Medical assessment",
                        "Assess the medical side of this case with the evidence received. Use case_getApplication, evidence_getDocument and manual_rateImpairments, and propose terms per cover.",
                        assessDate,
                        offlineTools: () =>
                        {
                            foreach (var d in c.Documents.Where(d => d.Type is "GP report" or "Pathology" or "Medical examination" or "ECG" or "Questionnaire"))
                                _systems.GetDocument(c, d.Id, Persona(AgentProfiles.Medical));
                            _systems.RateImpairments(c, Persona(AgentProfiles.Medical));
                        }));
                if (plan.Specialists.Contains("financial"))
                    parallel.Add(RunStepAsync(s, AgentProfiles.Financial, "Financial and occupation assessment",
                        "Assess the financial and occupation side of this case. Use case_getApplication, mdm_findCustomer, evidence_getDocument for financial evidence and manual_checkFinancials.",
                        assessDate,
                        offlineTools: () =>
                        {
                            foreach (var d in c.Documents.Where(d => d.Type is "Financial evidence" or "Business valuation" or "Financial statements"))
                                _systems.GetDocument(c, d.Id, Persona(AgentProfiles.Financial));
                            _systems.CheckFinancials(c, Persona(AgentProfiles.Financial));
                        }));
                if (parallel.Count > 1) Info(s, "🔀 Mira and Fiona assess in parallel.");
                await Task.WhenAll(parallel);

                if (plan.Specialists.Contains("reinsurance"))
                {
                    Info(s, "🌐 The totals on the life are outside the Southern Cross Re treaty's automatic limits — Rhys's agent prepares a facultative referral.");
                    await RunStepAsync(s, AgentProfiles.Reinsurance, "Reinsurance and facultative referral",
                        "Check this case against the Southern Cross Re treaty with reinsurance_checkTreaty and, because it is outside the automatic limits, submit the facultative referral with reinsurance_submitFacultative and report the reinsurer's response.",
                        c.Reinsurance?.Responded ?? assessDate,
                        offlineTools: () =>
                        {
                            _systems.CheckTreaty(c, Persona(AgentProfiles.Reinsurance));
                            _systems.SubmitFacultative(c, "Buy-sell revalued; key person 5 × package; exam, bloods and ECG normal; proposed standard terms", Persona(AgentProfiles.Reinsurance));
                        });
                }
                else
                    _systems.CheckTreaty(c, "Workflow");
                Stage(s, "Assess", "done");

                // ── Decide ──
                Stage(s, "Decide", "active");
                var recommendation = UnderwritingManual.Recommend(c);
                await RunStepAsync(s, AgentProfiles.Decision, "Recommended decision",
                    "Consolidate the team's findings into one recommended decision per cover, write the reasons for the file and in plain English, and check the authority matrix with decision_checkAuthority. The approver reads your recommendation in the workbench.",
                    c.Expected.DecisionDate,
                    offlineTools: () => _systems.CheckAuthority(c, Persona(AgentProfiles.Decision)));

                s.RequiredApprover = recommendation.Authority.Approver;
                s.AwaitingApproval = true;
                s.Append("gate", new
                {
                    approver = recommendation.Authority.Approver,
                    level = recommendation.Authority.RequiredLevel,
                    reason = recommendation.Authority.Reason,
                    outcome = recommendation.Outcome,
                    kind = recommendation.Kind,
                    covers = recommendation.Covers.Select(cv => new
                    {
                        cv.Cover, requested = Fmt.Amount(cv.Cover, cv.Requested),
                        offered = cv.Postponed ? "—" : Fmt.Amount(cv.Cover, cv.Approved), cv.Terms, cv.RateBasis,
                    }),
                    reasons = recommendation.ReasonsPlain,
                    standardPremium = Fmt.Money2(recommendation.StandardPremium),
                    proposedPremium = recommendation.Postponed ? null : Fmt.Money2(recommendation.ProposedPremium),
                });
                _systems.Log.Log(c.CaseNumber, Systems.Workflow, "Approval task", $"Task assigned to {recommendation.Authority.Approver}", "Workflow", "write");

                ApprovalRecord approval;
                try
                {
                    approval = await s.Gate.Task.WaitAsync(ApprovalTimeout);
                }
                catch (Exception ex) when (ex is TimeoutException or TaskCanceledException)
                {
                    s.AwaitingApproval = false;
                    Info(s, $"No decision was recorded, so the case stays with {recommendation.Authority.Approver}.");
                    Outcome(s, "Waiting for approval", "info", "The recommendation is with the approver; nothing has been issued.", sw);
                    return;
                }
                s.Append("decision", new { approval.Approver, approval.Action, approval.Note });
                Stage(s, "Decide", "done");

                if (!approval.Approved)
                {
                    Info(s, $"↩️ {approval.Approver} returned the recommendation for review. Nothing is issued; the case goes back to the underwriters.");
                    await RunAssureAsync(s);
                    Outcome(s, "Returned to underwriter", "info", $"{approval.Approver} asked for a review: {approval.Note}", sw);
                    return;
                }
                await IssueAndAssureAsync(s, plan, approval);
            }

            var final = UnderwritingManual.Recommend(c);
            Outcome(s, final.Outcome, final.Kind, c.Expected.Summary, sw);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Workbench run failed for {CaseNumber}", c.CaseNumber);
            s.Append("error", new { message = "The workbench run failed: " + ex.Message });
        }
        finally
        {
            _systems.Log.Logged -= OnLogged;
            s.Append("done", new { });
        }
    }

    private async Task IssueAndAssureAsync(WorkbenchSession s, WorkbenchPlan plan, ApprovalRecord? approval)
    {
        var c = s.Case;
        Stage(s, "Issue", "active");
        var task = approval is null
            ? "The rules engine accepted this case inside the STP mandate. Issue it: check decision_getApprovalStatus, then policy_issue, comms_generateLetter (letterType 'auto') and crm_updateCase."
            : $"{approval.Approver} approved the decision in the workbench{(string.IsNullOrWhiteSpace(approval.Note) ? "" : $" (\"{approval.Note}\")")}. Action it: check decision_getApprovalStatus, then policy_issue, comms_generateLetter (letterType 'auto'), crm_updateCase, and confirm the adviser's commission basis with adviser_checkRegistration.";
        await RunStepAsync(s, AgentProfiles.Issue, approval is null ? "Issue the policy" : "Action the approved decision", task,
            c.Expected.DecisionDate,
            offlineTools: () => IssueActions(c, Persona(AgentProfiles.Issue)),
            offlineText: () => OfflineNarratives.Issue(c, _systems.States.Get(c.CaseNumber)));

        // The workflow guarantees the system-of-record actions even if the
        // agent didn't (or couldn't) call its tools.
        var state = _systems.States.Get(c.CaseNumber);
        if (state.Issue is null || state.Letters.Count == 0 || state.CrmNotes.Count == 0)
            IssueActions(c, "Workflow");
        Stage(s, "Issue", "done");
        await RunAssureAsync(s);
    }

    private void IssueActions(UwCase c, string actor)
    {
        var state = _systems.States.Get(c.CaseNumber);
        _systems.GetApprovalStatus(c, actor);
        if (state.Issue is null) _systems.IssuePolicy(c, actor);
        if (state.Letters.Count == 0) _systems.GenerateLetter(c, "auto", actor);
        if (state.CrmNotes.Count == 0)
        {
            var rec = UnderwritingManual.Recommend(c);
            _systems.UpdateCrm(c, rec.Postponed ? "Postponed — awaiting results" : rec.RequiresClientAcceptance ? "Counter-offer sent" : c.IsIncrease ? "Alteration issued" : "Policy issued",
                "Letter sent to the client via the adviser", actor);
        }
    }

    private async Task RunAssureAsync(WorkbenchSession s)
    {
        var c = s.Case;
        Stage(s, "Assure", "active");
        await RunStepAsync(s, AgentProfiles.Quality, "Quality and compliance review",
            "Review this case after the decision: use qa_getCaseFile and decision_checkAuthority, check it against the quality assurance framework and score it.",
            c.Expected.DecisionDate,
            offlineTools: () =>
            {
                _systems.GetCaseFile(c, Persona(AgentProfiles.Quality));
                _systems.CheckAuthority(c, Persona(AgentProfiles.Quality));
            },
            offlineText: () => OfflineNarratives.Quality(c, _systems.States.Get(c.CaseNumber)));
        Stage(s, "Assure", "done");
    }

    private async Task ReplayEvidenceTimelineAsync(WorkbenchSession s)
    {
        var c = s.Case;
        var timeline = new List<(DateOnly Date, int Order, Action Act)>();
        foreach (var e in c.Evidence)
        {
            timeline.Add((e.Ordered, 0, () =>
            {
                Info(s, $"📨 {Fmt.Date(e.Ordered)} — {e.Requirement.Split(':')[0]} ordered from {e.Provider} ({e.Trigger}).");
                _systems.Log.Log(c.CaseNumber, Systems.Workflow, "Order evidence", $"{e.Requirement.Split(':')[0]} from {e.Provider}", "Workflow", "write");
            }));
            foreach (var f in e.FollowUps)
                timeline.Add((f.Date, 1, () =>
                {
                    Info(s, $"⏰ {Fmt.Date(f.Date)} — {f.Note}.");
                    _systems.Log.Log(c.CaseNumber, Systems.Workflow, "Follow-up", $"{e.Requirement.Split(':')[0]}: {f.Note}", f.Who, "write");
                }));
        }
        foreach (var d in c.Documents.Where(d => d.Type != "Application form"))
            timeline.Add((d.Received, 2, () =>
            {
                Info(s, $"⏩ {Fmt.Date(d.Received)} — {d.Title} arrives ({d.Channel.ToLowerInvariant()}).");
                _systems.CaptureDocument(c, d);
            }));

        foreach (var item in timeline.OrderBy(t => t.Date).ThenBy(t => t.Order))
        {
            item.Act();
            await Task.Delay(s.Mode == "live" ? 250 : 350);
        }
    }

    // ── One agent step ───────────────────────────────────────────────────────
    private async Task<string> RunStepAsync(
        WorkbenchSession s,
        AgentProfile profile,
        string title,
        string task,
        DateOnly caseDate,
        Action? offlineTools = null,
        Func<string>? offlineText = null)
    {
        var c = s.Case;
        var stepId = $"{profile.Key}-{Guid.NewGuid().ToString("N")[..6]}";
        s.Append("step-start", new
        {
            stepId, agentKey = profile.Key, profile.Persona, profile.Role, profile.Name, profile.Icon, profile.Accent, profile.Stage,
            title, mode = s.Mode, caseDate = Fmt.Date(caseDate),
        });
        s.ActiveSteps[stepId] = profile;
        var sw = Stopwatch.StartNew();
        try
        {
            if (s.Mode == "live")
            {
                var prompt = BuildPrompt(s, profile, task, caseDate);
                for (var attempt = 1; ; attempt++)
                {
                    try
                    {
                        var agent = _factory.Create(profile.Key);
                        AgentTraceResult? trace = null;
                        await foreach (var ev in agent.RunStreamingTraceAsync(prompt))
                        {
                            if (ev is AgentStreamingDelta d && !string.IsNullOrEmpty(d.Text))
                                s.Append("delta", new { stepId, text = d.Text });
                            else if (ev is AgentStreamingCompleted done)
                                trace = done.Trace;
                        }
                        var text = trace?.Text ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("The agent returned no text.");
                        Interlocked.Increment(ref s.LiveSteps);
                        s.Append("step-done", new
                        {
                            stepId, agentKey = profile.Key, text, mode = "live", durationMs = sw.ElapsedMilliseconds,
                            citations = trace!.Citations.Select(ci => new { ci.Title, ci.Url }),
                            tools = ToolCalls(trace.OutputItems),
                            responseId = trace.ResponseId,
                            agentId = profile.AgentId,
                            input = prompt,
                        });
                        lock (s.Notes) s.Notes.Add((profile.Persona, profile.Name, text));
                        return text;
                    }
                    catch (Exception ex) when (IsRateLimited(ex) && attempt < 4)
                    {
                        var wait = TimeSpan.FromSeconds(10 * attempt + Random.Shared.Next(0, 4));
                        _logger.LogWarning("Step {Agent} on {CaseNumber} was rate limited; retrying in {Seconds}s (attempt {Attempt})",
                            profile.AgentId, c.CaseNumber, wait.TotalSeconds, attempt + 1);
                        s.Append("step-reset", new { stepId });
                        Info(s, $"⏳ The model is busy — retrying {profile.Persona}'s step in {wait.TotalSeconds:0} s.");
                        await Task.Delay(wait);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Live step {Agent} failed on {CaseNumber}", profile.AgentId, c.CaseNumber);
                        if (s.LiveSteps == 0)
                        {
                            s.Mode = "offline";
                            s.Append("mode", new { mode = "offline", reason = Shorten(ex.Message) });
                            Info(s, $"The live Foundry agents can't be reached ({Shorten(ex.Message)}), so the rest of the run is replayed offline from the case facts.");
                        }
                        else
                        {
                            s.Append("step-reset", new { stepId });
                            s.Append("error", new { stepId, message = $"{profile.Persona}'s agent didn't finish ({Shorten(ex.Message)}); using the offline result for this step." });
                        }
                        break;
                    }
                }
            }

            // Offline (or fallback): emulate the agent's tool calls, then stream its narrative.
            if (offlineTools is not null)
            {
                offlineTools();
                await Task.Delay(300);
            }
            var narrative = offlineText?.Invoke() ?? OfflineNarratives.For(profile.Key, c, _systems.States.Get(c.CaseNumber));
            foreach (var chunk in Chunks(narrative, 28))
            {
                s.Append("delta", new { stepId, text = chunk });
                await Task.Delay(14);
            }
            s.Append("step-done", new
            {
                stepId, agentKey = profile.Key, text = narrative, mode = "offline", durationMs = sw.ElapsedMilliseconds,
                citations = Sources(narrative).Select(t => new { title = t, url = "" }),
                tools = profile.McpTools.Select(t => new { name = t, kind = "mcp (offline)" }),
                responseId = (string?)null,
                agentId = profile.AgentId,
                input = (string?)null,
            });
            lock (s.Notes) s.Notes.Add((profile.Persona, profile.Name, narrative));
            return narrative;
        }
        finally
        {
            s.ActiveSteps.TryRemove(stepId, out _);
        }
    }

    private string BuildPrompt(WorkbenchSession s, AgentProfile profile, string task, DateOnly caseDate)
    {
        var c = s.Case;
        var sb = new StringBuilder();
        sb.AppendLine($"Caldova Life underwriting workbench — case {c.CaseNumber}. In this case's timeline it is {Fmt.Date(caseDate)}.");
        sb.AppendLine();
        sb.AppendLine($"Your task: {task}");
        sb.AppendLine();
        sb.AppendLine("Case file:");
        sb.AppendLine(CaseBrief.Application(c));
        if (!_factory.Options.McpConfigured)
        {
            sb.AppendLine();
            sb.AppendLine(CaseBrief.SystemResults(c, profile.Key));
        }
        List<(string Persona, string Name, string Text)> notes;
        lock (s.Notes) notes = s.Notes.ToList();
        if (notes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Notes from the team so far:");
            foreach (var (persona, name, text) in notes)
            {
                sb.AppendLine($"### {persona} — {name}");
                sb.AppendLine(Shorten(text, profile.Key is "decision" or "quality" or "issue" ? 2400 : 1500));
            }
        }
        sb.AppendLine();
        sb.AppendLine("Follow your output format. Be concise.");
        return sb.ToString();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    private static bool IsRateLimited(Exception ex) => ex switch
    {
        AgentResponseFailedException f => f.IsRateLimit,
        System.ClientModel.ClientResultException r => r.Status == 429,
        _ => ex.InnerException is not null && IsRateLimited(ex.InnerException),
    };

    private static string Persona(AgentProfile p) => $"{p.Persona}'s agent";

    private static string Attribute(WorkbenchSession s, string actor)
    {
        if (!actor.StartsWith("MCP:", StringComparison.Ordinal)) return actor;
        var tool = actor[4..];
        var match = s.ActiveSteps.Values.FirstOrDefault(p => p.McpTools.Contains(tool));
        return match is null ? $"Foundry agent · {tool}" : $"{match.Persona}'s agent · {tool}";
    }

    private static void Stage(WorkbenchSession s, string stage, string status) => s.Append("stage", new { stage, status });

    private static void Info(WorkbenchSession s, string text) => s.Append("info", new { text });

    private void Outcome(WorkbenchSession s, string label, string kind, string summary, Stopwatch sw)
    {
        var c = s.Case;
        var state = _systems.States.Get(c.CaseNumber);
        var trail = _systems.Log.ForCase(c.CaseNumber);
        var rec = UnderwritingManual.Recommend(c);
        s.Append("outcome", new
        {
            label, kind, summary,
            caseNumber = c.CaseNumber,
            policyNumbers = state.Issue?.PolicyNumbers ?? [],
            issue = state.Issue?.Summary,
            letters = state.Letters.Select(l => new { l.Title, url = l.Url }),
            approver = state.Approval?.Approver ?? (rec.Stp ? "STP mandate (automated)" : null),
            metrics = new
            {
                elapsed = $"{sw.Elapsed.TotalSeconds:0} s",
                agentSteps = s.Notes.Count,
                systemsTouched = trail.Select(t => t.System).Distinct().Count(),
                systemActions = trail.Count,
                humanTouches = (rec.Stp ? 0 : 1) + (c.IsPaper ? 1 : 0),
                businessDays = CaldovaSystems.BusinessDays(DateOnly.FromDateTime(c.Lodged), c.Expected.DecisionDate),
                mode = s.Mode,
            },
        });
    }

    private static IEnumerable<object> ToolCalls(IReadOnlyList<JsonElement> items)
    {
        foreach (var item in items)
        {
            if (!item.TryGetProperty("type", out var typeEl)) continue;
            var type = typeEl.GetString() ?? "";
            if (type == "mcp_call")
                yield return new { name = item.TryGetProperty("name", out var n) ? n.GetString() : "mcp", kind = "mcp" };
            else if (type.EndsWith("_call", StringComparison.Ordinal))
                yield return new { name = type.Replace("_call", "").Replace('_', ' '), kind = "foundry" };
        }
    }

    private static IEnumerable<string> Sources(string narrative)
    {
        var line = narrative.Split('\n').LastOrDefault(l => l.Contains("Sources:", StringComparison.Ordinal));
        if (line is null) return [];
        return line.Trim().Trim('*').Replace("Sources:", "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.TrimEnd('.', '*'));
    }

    private static IEnumerable<string> Chunks(string text, int size)
    {
        for (var i = 0; i < text.Length; i += size)
            yield return text.Substring(i, Math.Min(size, text.Length - i));
    }

    private static string Shorten(string? s, int max = 160) =>
        string.IsNullOrEmpty(s) ? string.Empty : s.Length <= max ? s : s[..max] + "…";
}
