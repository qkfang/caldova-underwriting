using System.Collections.Concurrent;
using CaldovaUnderwriting.Agents;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>Where a step of the walkthrough is.</summary>
public enum StepState
{
    /// <summary>An earlier step isn't done yet.</summary>
    Locked,

    /// <summary>Ready to run (or for a person to start).</summary>
    Ready,

    /// <summary>An agent is working on it.</summary>
    Running,

    /// <summary>The agent's result is in, waiting for a person's review.</summary>
    Review,

    /// <summary>Decided, waiting for the Chief Underwriter's co-signature.</summary>
    CoSign,

    /// <summary>A person returned the result to the agent with feedback.</summary>
    Returned,

    Done,
}

/// <summary>
/// One step of a scenario: the request arriving, an agent session (with the
/// person who reviews its work, if any), closing the case, or the rules change.
/// </summary>
public sealed record WalkStep(
    string Id, int Index, string Title, string Kind, string? Task, string? AgentKey, Reviewer? Reviewer, string ReviewWhat,
    int? Item, string Icon, string Blurb)
{
    public bool IsAgent => Kind is "agent" or "close" or "rules";
}

/// <summary>A step with its state on the case, whether a person can act on it now, and its latest result, run and review.</summary>
public sealed record StepStatus(WalkStep Step, StepState State, bool Available, string Label, AiRec? Rec, DeskRun? Run, StepReview? Review)
{
    public bool Done => State == StepState.Done;
    public bool WaitingForPerson => State is StepState.Review or StepState.CoSign;
}

/// <summary>Where a case is, for the case list: a short status (and its pill tone), the next action, and the person it's waiting for.</summary>
public sealed record CaseStatus(string Label, string Tone, string Next, Reviewer? Waiting, bool Closed = false);

/// <summary>
/// Walks a scenario step by step: each agent session in turn, each person's
/// review of the agent's work, then closing the case (and, where the case
/// exposed a rules gap, the rules change and its compliance review). A step's
/// state comes from the case itself, so the desk's screens and the walkthrough
/// always agree. An end-to-end run does the steps in order, pausing at each
/// human review or following the scenario's script.
/// </summary>
public sealed class DeskWalkthrough
{
    private static readonly ConcurrentDictionary<string, IReadOnlyList<WalkStep>> StepCache = new();

    private readonly DeskHub _hub;
    private readonly DeskAgentRunner _runner;
    private readonly DeskActions _act;
    private readonly ILogger<DeskWalkthrough> _logger;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _auto = new();

    public DeskWalkthrough(DeskHub hub, DeskAgentRunner runner, DeskActions act, ILogger<DeskWalkthrough> logger)
    {
        _hub = hub;
        _runner = runner;
        _act = act;
        _logger = logger;
    }

    public static IReadOnlyList<WalkStep> Steps(DeskScenario sc) => StepCache.GetOrAdd(sc.Key, _ => BuildSteps(sc));

    private static IReadOnlyList<WalkStep> BuildSteps(DeskScenario sc)
    {
        var list = new List<(string Id, string Title, string Kind, string? Task, string? Agent, Reviewer? Reviewer, string What, int? Item, string Icon, string Blurb)>
        {
            ("arrive", "Request arrives", "arrive", null, null, null, "", null, "📨",
                $"{sc.Adviser.Name} ({sc.Adviser.Practice}) lodges the {sc.RequestType} in the adviser portal; the workflow opens case {sc.CaseNumber} on the desk."),
            ("screen", "Genetic screen", "agent", "screen", "screen", null, "Automatic control: no person or agent reads a file before it's screened", null, "🛡️",
                $"Screens all {sc.Documents.Count} documents for predictive genetic test content before anyone reads them, and logs every redaction."),
            ("intake", "Intake", "agent", "intake", "intake", People.Nadia, "Confirm the decision items", null, "📥",
                $"Splits the request into {sc.Items.Count} decision items, each with its own rules: contractual rights and underwriting judgements."),
            ("link", "Linked records", "agent", "link", "link", People.Sophie,
                sc.NoteTo is { } to ? $"Share the {to.Label.ToLowerInvariant()} with {to.Audience}" : "Confirm what matters", null, "🔗",
                $"Searches both books for everything connected to {sc.Person.Name}, takes total cover from the rules engine and says what matters — and what doesn't."),
        };
        foreach (var item in sc.Items)
        {
            if (!item.Contractual)
                list.Add(($"similar{item.N}", $"Similar decisions · item {item.N}", "agent", $"similar{item.N}", "similar", null,
                    $"Informs {People.Sophie.First}'s decision on item {item.N}: no separate review", item.N, "📚",
                    $"Finds how comparable {item.Title.ToLowerInvariant()} decisions went across both books, and why the outliers differed."));
            list.Add(($"item{item.N}", $"Item {item.N} · {item.Title}", "agent", $"item{item.N}", "reasoning", People.Sophie,
                item.Options.Any(o => o.Authority == People.Helen.Level) ? $"Decide the item (some outcomes need {People.Helen.First}'s co-signature)" : "Decide the item",
                item.N, item.Contractual ? "⚖️" : "🧩",
                item.Contractual
                    ? $"Runs the rules engine on {item.RuleSet} and recommends the action, with the exact calls the desk makes if {People.Sophie.First} approves."
                    : $"Lays out the chain from the screened evidence to findings to the manual rule ({string.Join(", ", item.Rules)}) and a suggested outcome."));
        }
        list.Add(("close", "Close the case", "close", "close", "issue", People.Isla, "Approve the adviser letter", null, "📜",
            $"{People.Sophie.First} asks the policy issue agent to send the variation to the admin system (refused until every item is decided) and draft the letter to {sc.Adviser.Name}."));
        if (sc.RulesChange)
        {
            list.Add(("rules", "Rules change", "rules", "changenote", "rules", People.Grace, "Send the change to compliance", null, "📐",
                $"{People.Grace.First} drafts an alignment of FIN-NV with Caldova Life; the rules assistant runs the tests and the impact simulation and drafts the change note."));
            list.Add(("compliance", "Compliance review", "compliance", null, null, People.Quinn, "Approve or return the change", null, "✅",
                $"{People.Quinn.First} reviews the change, its tests and its impact. Nothing changes until it's approved and effective, for new requests only."));
        }
        return list.Select((x, i) => new WalkStep(x.Id, i + 1, x.Title, x.Kind, x.Task, x.Agent, x.Reviewer, x.What, x.Item, x.Icon, x.Blurb)).ToList();
    }

    public static WalkStep? Step(DeskScenario sc, string? id) => Steps(sc).FirstOrDefault(x => x.Id == id);

    // ── State ───────────────────────────────────────────────────────────────

    private static StepState Raw(DeskState s, WalkStep st, out AiRec? rec, out DeskRun? run, out StepReview? review)
    {
        rec = null;
        run = null;
        review = s.LastReview(st.Id);
        switch (st.Kind)
        {
            case "arrive":
                return s.RequestArrived ? StepState.Done : StepState.Ready;
            case "agent":
            {
                run = s.ActiveRun(st.Task!) ?? s.LastRun(st.Task!);
                rec = s.Rec(st.Task!);
                if (s.ActiveRun(st.Task!) is not null) return StepState.Running;
                if (rec is null) return StepState.Ready;
                if (st.Reviewer is null) return StepState.Done;
                if (st.Item is { } n)
                {
                    var item = s.Item(n);
                    if (item?.Decided == true) return StepState.Done;
                    if (item?.AwaitingCoSign == true) return StepState.CoSign;
                }
                if (review is { Returned: true } && review.RecId == rec.Id) return StepState.Returned;
                if (st.Id == "intake") return review is { Choice: ReviewChoices.Confirmed } && review.RecId == rec.Id ? StepState.Done : StepState.Review;
                if (st.Id == "link") return review is not null && !review.Returned ? StepState.Done : StepState.Review;
                return StepState.Review;
            }
            case "close":
            {
                var active = s.ActiveRun("close") ?? s.ActiveRun("letter");
                run = active ?? s.LastRun("letter") ?? s.LastRun("close");
                rec = DeskActions.LatestLetter(s);
                if (active is not null) return StepState.Running;
                if (s.Variation is null || rec is null) return StepState.Ready;
                if (review is { Choice: ReviewChoices.Approved }) return StepState.Done;
                if (review is { Returned: true } && review.RecId == rec.Id) return StepState.Returned;
                return StepState.Review;
            }
            case "rules":
            {
                run = s.ActiveRun("changenote") ?? s.LastRun("changenote");
                rec = s.Rec("changenote");
                if (s.ActiveRun("changenote") is not null) return StepState.Running;
                var status = s.Studio.RuleStatus;
                if (status is "In review" or "Approved") return StepState.Done;
                return s.Studio.Draft is null ? StepState.Ready : StepState.Review;
            }
            case "compliance":
                rec = s.Rec("changenote");
                return s.Studio.RuleStatus switch
                {
                    "Approved" => StepState.Done,
                    "In review" => StepState.Review,
                    _ => StepState.Ready,
                };
        }
        return StepState.Ready;
    }

    /// <summary>Every step's state, in order. A person can act on a step once every step before it is done.</summary>
    public IReadOnlyList<StepStatus> Statuses(DeskState s)
    {
        var result = new List<StepStatus>();
        var previousDone = true;
        foreach (var st in Steps(s.Sc))
        {
            var state = Raw(s, st, out var rec, out var run, out var review);
            var available = previousDone;
            if (!available && state == StepState.Ready) state = StepState.Locked;
            result.Add(new StepStatus(st, state, available, Label(st, state, available), rec, run, review));
            previousDone = previousDone && state == StepState.Done;
        }
        return result;
    }

    public StepStatus Status(DeskState s, string stepId) => Statuses(s).First(x => x.Step.Id == stepId);

    private static string Label(WalkStep st, StepState state, bool available) => state switch
    {
        StepState.Done => "Done",
        StepState.Running => "Agent processing",
        StepState.Review => available ? $"Waiting for {st.Reviewer?.First ?? "a person"}" : "Result in · reviewed later",
        StepState.CoSign => $"Waiting for {People.Helen.First}'s co-signature",
        StepState.Returned => "Returned to the agent",
        StepState.Locked => "Waiting for earlier steps",
        _ => st.Kind switch
        {
            "arrive" => "Ready: lodge the request",
            "close" => $"Ready: {People.Sophie.First} closes the case",
            "rules" => $"Ready: {People.Grace.First} drafts the change",
            "compliance" => "Waiting for the change",
            _ => "Ready to run",
        },
    };

    /// <summary>The first step that isn't done (null when the scenario is complete).</summary>
    public StepStatus? Current(DeskState s) => Statuses(s).FirstOrDefault(x => !x.Done);

    public (int Done, int Total) Progress(DeskState s)
    {
        var all = Statuses(s);
        return (all.Count(x => x.Done), all.Count);
    }

    /// <summary>The scenario hasn't been touched since its morning (or since it was reset): no review, no decision.</summary>
    public static bool Untouched(DeskState s) => s.Reviews().Count == 0 && s.Items().All(i => i.Decision is null) && s.Variation is null && !s.AnyActiveRuns();

    /// <summary>Where a case is, for the case list: a short status, its tone, who it's waiting for and the next action.</summary>
    public CaseStatus CaseStatusOf(DeskState s)
    {
        var cur = Current(s);
        if (cur is null) return new("Closed", "green", s.Variation is { } v ? $"Variation {v.Id} sent · letter approved" : "Complete", null, Closed: true);
        if (!s.RequestArrived) return new("New", "indigo", "Lodge the request", null);
        if (s.AnyActiveRuns() || cur.State == StepState.Running)
        {
            var run = s.Runs().FirstOrDefault(r => r.Active);
            var agent = AgentProfiles.Find(run?.AgentKey ?? cur.Step.AgentKey);
            return new("Agent processing", "live", $"{agent?.Name ?? "Agent"} · {run?.Title ?? cur.Step.Title}", null);
        }
        return cur.State switch
        {
            StepState.CoSign => new($"With {People.Helen.First}", "amber", $"Co-sign {cur.Step.Title.Split(" · ")[0].ToLowerInvariant()}", People.Helen),
            StepState.Review => new($"With {cur.Step.Reviewer?.First ?? People.Sophie.First}", "amber",
                cur.Step.Item is { } n ? $"Decide item {n}" : cur.Step.ReviewWhat, cur.Step.Reviewer ?? People.Sophie),
            StepState.Returned => new("Returned to an agent", "orange", $"{cur.Step.Title}: run again with the feedback", null),
            _ => cur.Step.Kind switch
            {
                "close" => new($"With {People.Sophie.First}", "amber", "Close the case: send the variation", People.Sophie),
                "rules" => new($"With {People.Grace.First}", "amber", "Draft the rule change", People.Grace),
                _ => new("In progress", "indigo", $"{cur.Step.Title}: ready to run", null),
            },
        };
    }

    /// <summary>The decisions on a case, one line each ("1. Approve the increase · co-signed by Helen Zhao").</summary>
    public static IReadOnlyList<string> DecisionLines(DeskState s) =>
        s.Items().Where(i => i.Decision is not null).Select(i =>
        {
            var d = i.Decision!;
            return $"{i.N}. {d.Outcome}{(d.AwaitingCoSign ? $" · waiting for {d.CoSignNeeded}" : d.CoSignedBy is { } cs ? $" · co-signed by {cs}" : "")}";
        }).ToList();

    /// <summary>A one-line summary of where the case is.</summary>
    public string Phase(DeskState s)
    {
        var cur = Current(s);
        if (cur is null) return "Closed";
        if (!s.RequestArrived) return "New request";
        if (s.Auto is { } auto) return auto.Waiting is not null ? $"Paused · {Lower(cur.Label)}" : "Running all steps";
        return $"{cur.Step.Title} · {Lower(cur.Label)}";
    }

    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    // ── Running steps ───────────────────────────────────────────────────────

    /// <summary>Runs a step's agent (or starts it as the person who does), in the background.</summary>
    public string? RunStep(DeskState s, string stepId, bool live)
    {
        var st = Step(s.Sc, stepId);
        if (st is null) return "No such step.";
        var status = Status(s, stepId);
        if (!status.Available) return "Finish the earlier steps first.";
        if (status.State is not (StepState.Ready or StepState.Returned)) return status.State == StepState.Running ? "The agent is already processing this." : null;
        if (st.Kind == "close" && s.Variation is null && DeskActions.CloseRefusal(s) is { } refusal) return refusal;
        _ = Task.Run(() => RunStepAsync(s, st, live, CancellationToken.None));
        return null;
    }

    public async Task RunStepAsync(DeskState s, WalkStep st, bool live, CancellationToken ct)
    {
        var review = s.LastReview(st.Id);
        var feedback = review is { Returned: true, Feedback: { } f } ? $"{review.By}: \"{f}\"" : null;
        switch (st.Kind)
        {
            case "arrive":
                _runner.Arrive(s);
                await Task.Delay(300, ct);
                break;
            case "agent":
                await _runner.RunAsync(s, st.Task!, live, feedback);
                break;
            case "close":
                if (s.Variation is null)
                {
                    if (s.AllDecided) await _runner.RunAsync(s, "close", live);
                }
                else await _runner.RunAsync(s, "letter", live, feedback);
                break;
            case "rules":
                if (s.Studio.Draft is null) await _act.CreateDraftAsync(live);
                else await _runner.RunAsync(s, "changenote", live, feedback);
                break;
        }
    }

    /// <summary>
    /// What the case's people do at a step when a run completes reviews automatically (<paramref name="scripted"/>),
    /// or what they did earlier when the case is brought to where it stands at the start of the day.
    /// </summary>
    public string? ApplyScript(DeskState s, StepStatus status, bool scripted = true)
    {
        var st = status.Step;
        switch (st.Id)
        {
            case "intake":
                return _act.ConfirmItems(s, scripted);
            case "link":
                return s.Sc.LinkScript == "Share" && s.Sc.NoteTo is not null ? _act.ShareNote(s, scripted: scripted) : _act.ConfirmLink(s, scripted);
            case "close":
                return _act.ApproveLetter(s, scripted);
            case "rules":
                return _act.SendForReview(scripted);
            case "compliance":
                return _act.ApproveAsCompliance(scripted);
        }
        if (st.Item is not { } n) return null;
        if (status.State == StepState.CoSign) return _act.CoSign(s, n, People.Helen, scripted);
        var line = s.Sc.Item(n);
        var ai = DeskOutcomes.AiSuggestion(s, n);
        var option = line.Option(line.Script.Choice);
        if (option is null || !option.IsAvailable(s))
            option = line.Option(ai) is { } aiOption && aiOption.IsAvailable(s) ? aiOption : line.Options.First(o => o.IsAvailable(s));
        var reason = line.Script.Reason;
        if (ai is not null && !option.Outcome.Equals(ai, StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(reason))
            reason = scripted ? $"Decision recorded by an automatic run: {option.Outcome.ToLowerInvariant()}." : $"{option.Outcome}, on the evidence on file.";
        return _act.Decide(s, n, option.Outcome, reason, line.Script.ReviewTask, People.Sophie, scripted);
    }

    // ── End-to-end runs ─────────────────────────────────────────────────────

    public bool AutoRunning(DeskState s) => _auto.ContainsKey(s.Key);

    /// <summary>Runs the scenario to the end from where it is: agents in turn, pausing at each review (a person acts on screen) or following the script.</summary>
    public void StartAuto(DeskState s, bool live, bool pauseAtReviews)
    {
        var cts = new CancellationTokenSource();
        if (!_auto.TryAdd(s.Key, cts)) return;
        s.SetAuto(new AutoRun(live && _runner.LiveAvailable, pauseAtReviews, DateTimeOffset.UtcNow));
        _ = Task.Run(async () =>
        {
            try
            {
                await AutoLoop(s, live, pauseAtReviews, cts.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "End-to-end run of {Case} failed", s.Sc.CaseNumber);
            }
            finally
            {
                _auto.TryRemove(s.Key, out _);
                cts.Dispose();
                s.SetAuto(null);
            }
        });
    }

    public void StopAuto(DeskState s)
    {
        if (_auto.TryGetValue(s.Key, out var cts))
        {
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
        }
    }

    private void Note(DeskState s, string? waiting, string note)
    {
        if (s.Auto is { } a && (a.Waiting != waiting || a.Note != note)) s.SetAuto(a with { Waiting = waiting, Note = note });
    }

    private async Task AutoLoop(DeskState s, bool live, bool pause, CancellationToken ct)
    {
        for (var guard = 0; guard < 400 && !ct.IsCancellationRequested; guard++)
        {
            var cur = Current(s);
            if (cur is null)
            {
                Note(s, null, "Complete");
                return;
            }
            var st = cur.Step;
            switch (cur.State)
            {
                case StepState.Running:
                    Note(s, null, $"{st.Title}: {AgentProfiles.Find(st.AgentKey)?.Name ?? "the agent"} processing");
                    await Task.Delay(400, ct);
                    break;
                case StepState.Ready or StepState.Returned:
                    Note(s, null, st.Kind == "arrive" ? "The request arrives" : $"{st.Title}: running");
                    await RunStepAsync(s, st, live, ct);
                    await Task.Delay(250, ct);
                    break;
                case StepState.Review or StepState.CoSign:
                    var who = cur.State == StepState.CoSign ? People.Helen : st.Reviewer;
                    if (pause)
                    {
                        Note(s, st.Id, $"Paused for {who?.Name ?? "a person"}: {(cur.State == StepState.CoSign ? "co-sign the decision" : st.ReviewWhat.ToLowerInvariant())}");
                        while (!ct.IsCancellationRequested)
                        {
                            await Task.Delay(400, ct);
                            var now = Status(s, st.Id);
                            if (now.State != cur.State || now.Rec?.Id != cur.Rec?.Id) break;
                        }
                    }
                    else
                    {
                        Note(s, null, $"{who?.Name ?? "A person"} reviews {st.Title.ToLowerInvariant()} (completed automatically)");
                        await Task.Delay(700, ct);
                        if (ApplyScript(s, cur) is { } refusal)
                        {
                            Note(s, st.Id, $"Stopped at {st.Title}: {refusal}");
                            return;
                        }
                        await Task.Delay(300, ct);
                    }
                    break;
                case StepState.Locked:
                    return;
            }
        }
    }

    /// <summary>Resets a case (stopping any end-to-end run): before the request arrives, or to where it stood at the start of the day.</summary>
    public async Task ResetAsync(DeskState s, DeskStart start)
    {
        StopAuto(s);
        for (var i = 0; i < 50 && (AutoRunning(s) || s.AnyActiveRuns()); i++) await Task.Delay(200);
        if (start == DeskStart.Fresh) _runner.ResetFresh(s);
        else ResetStartOfDay(s);
    }

    // ── The start of the day ────────────────────────────────────────────────

    /// <summary>Puts every case where it stood at the start of the day.</summary>
    public void ResetAllStartOfDay()
    {
        foreach (var s in _hub.States) ResetStartOfDay(s);
    }

    /// <summary>
    /// Puts a case where it stood at the start of the day: the request in and the agents' first results in, then
    /// (see <see cref="DeskScenario.StartsAt"/>) the reviews and decisions people made before today, at times after
    /// the request arrived, offline.
    /// </summary>
    public void ResetStartOfDay(DeskState s)
    {
        _runner.ResetMorning(s);
        if (s.Sc.StartsAt is not { } target) return;
        var (stepId, cosign) = target.StartsWith("cosign:", StringComparison.Ordinal) ? (target["cosign:".Length..], true) : (target, false);
        var clock = (s.Recs().Count > 0 ? s.Recs().Max(r => r.CompletedAt) : s.Sc.ArrivedAt).AddMinutes(20);
        try
        {
            for (var guard = 0; guard < 100; guard++)
            {
                var cur = Current(s);
                if (cur is null || (cur.Step.Id == stepId && (!cosign || cur.State == StepState.CoSign))) return;
                s.SetSeedClock(clock);
                if (cur.WaitingForPerson)
                {
                    if (ApplyScript(s, cur, scripted: false) is { } refusal)
                    {
                        _logger.LogWarning("Start of day for {Case} stopped at {Step}: {Refusal}", s.Sc.CaseNumber, cur.Step.Id, refusal);
                        return;
                    }
                    clock = clock.AddMinutes(cur.State == StepState.CoSign ? 55 : 35);
                }
                else if (cur.State is StepState.Ready && cur.Step.Kind is "agent" or "close")
                {
                    _runner.RunOfflineNow(s, cur.Step.Kind == "agent" ? cur.Step.Task! : s.Variation is null ? "close" : "letter");
                    clock = clock.AddMinutes(4);
                }
                else return;
            }
        }
        finally
        {
            s.SetSeedClock(null);
            s.NotifyChanged();
        }
    }
}
