using System.Text.RegularExpressions;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// What people do on the desk. Nadia confirms intake; Sophie shares notes,
/// agrees, disagrees or overrides (with a reason), and only then do the
/// item's planned tool calls run — under her permissions, logged against the
/// recommendation. Outcomes above her authority wait for the Chief
/// Underwriter's co-signature. Isla approves the adviser letter. Anyone
/// reviewing an agent's work can return it with feedback. Grace drafts, tests
/// and simulates rule changes; compliance approves them before they take effect.
/// </summary>
public sealed class DeskActions
{
    private readonly DeskHub _hub;
    private readonly DeskTools _tools;
    private readonly DeskAgentRunner _runner;

    public DeskActions(DeskHub hub, DeskTools tools, DeskAgentRunner runner)
    {
        _hub = hub;
        _tools = tools;
        _runner = runner;
    }

    private static ToolCtx PersonCtx(Reviewer who, string? recId) =>
        new("approval", recId is null ? $"{who.Name} (approval)" : $"{who.Name}'s approval · plan {recId}");

    private static ToolCtx Grace => new("rules", $"{People.Grace.Name} ({People.Grace.Role})");

    private static void Log(DeskState s, string tool, string display, string result, ToolCtx ctx, bool ok = true) =>
        s.LogTool(tool, display, result, null, null, ctx.Mode, ctx.Actor, ok);

    // ── Intake (Nadia) ──────────────────────────────────────────────────────

    public string? ConfirmItems(DeskState s, bool scripted = false)
    {
        var rec = s.Rec("intake");
        if (rec is null || s.Items().Count < s.Sc.Items.Count) return "Intake hasn't created the decision items yet.";
        if (s.LastReview("intake") is { Choice: ReviewChoices.Confirmed } done && done.RecId == rec.Id) return null;
        var who = People.Nadia;
        s.UpdateRec(rec.Id, r => r with { Status = "Accepted", DecidedBy = who.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = "Decision items confirmed" });
        Log(s, "dataverse_update", $"dataverse.update(UW case {s.Sc.CaseNumber} → items confirmed)", DeskFmt.Plural(s.Items().Count, "item"), PersonCtx(who, rec.Id));
        s.AddReview(new StepReview("intake", who.Name, who.Role, ReviewChoices.Confirmed, null, DateTimeOffset.UtcNow, scripted, rec.Id));
        return null;
    }

    // ── Linked records (Sophie) ─────────────────────────────────────────────

    public void SaveNoteDraft(DeskState s, string text) => s.SetNoteDraft(text);

    /// <summary>Shares the link-finding agent's note (as Sophie edited it) with the linked record's team.</summary>
    public string? ShareNote(DeskState s, string? text = null, bool scripted = false)
    {
        if (s.Sc.NoteTo is not { } to) return "No other team needs a note on this case.";
        if (s.NoteShared) return null;
        var rec = s.Rec("link");
        var body = (text ?? s.NoteDraft ?? DeskOffline.Link(s).Note).Trim();
        if (body.Length == 0) return "The note is empty.";
        ShareNoteCore(s, to, body, People.Sophie, rec?.Id);
        s.AddReview(new StepReview("link", People.Sophie.Name, People.Sophie.Role, ReviewChoices.Shared, null, DateTimeOffset.UtcNow, scripted, rec?.Id));
        return null;
    }

    private static void ShareNoteCore(DeskState s, LinkTarget to, string body, Reviewer who, string? recId)
    {
        var note = s.AddNote(to.Record, body, who.Name, recId);
        Log(s, "dataverse_create", $"dataverse.create(note → {to.Record})", note.Id, PersonCtx(who, recId));
        if (recId is not null)
            s.UpdateRec(recId, r => r.Status == "Proposed" ? r with { Status = "Accepted", DecidedBy = who.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = $"{to.Label} shared with {to.Audience}" } : r);
    }

    public string? DontShareNote(DeskState s, string? reason)
    {
        if (s.Sc.NoteTo is null) return "No other team needs a note on this case.";
        if (string.IsNullOrWhiteSpace(reason)) return "Say why the note isn't shared — the reason is stored against the AI recommendation.";
        var rec = s.Rec("link");
        if (rec is not null)
            s.UpdateRec(rec.Id, r => r with { Status = "Overridden", DecidedBy = People.Sophie.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = $"Note not shared — {reason.Trim()}" });
        s.AddReview(new StepReview("link", People.Sophie.Name, People.Sophie.Role, ReviewChoices.NotShared, reason.Trim(), DateTimeOffset.UtcNow, false, rec?.Id));
        return null;
    }

    /// <summary>Sophie confirms what the link-finding agent found (when no note is needed).</summary>
    public string? ConfirmLink(DeskState s, bool scripted = false)
    {
        var rec = s.Rec("link");
        if (rec is null) return "The link-finding agent hasn't reported yet.";
        s.UpdateRec(rec.Id, r => r.Status == "Proposed" ? r with { Status = "Accepted", DecidedBy = People.Sophie.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = "Linked records confirmed" } : r);
        s.AddReview(new StepReview("link", People.Sophie.Name, People.Sophie.Role, ReviewChoices.Confirmed, null, DateTimeOffset.UtcNow, scripted, rec.Id));
        return null;
    }

    // ── Decisions (Sophie, with the Chief Underwriter's co-signature when needed) ─

    /// <summary>Why an option isn't available on this case (the rules engine's outcome).</summary>
    public static string UnavailableWhy(DeskState s, ScenarioItem line) =>
        line.Contractual ? DeskRules.Contract(s.Sc, line, WhatIf.For(s.Sc)).Outcome.ToLowerInvariant() : "the evidence doesn't support it";

    public string? Decide(DeskState s, int n, string outcome, string? reason, bool reviewTask, Reviewer? by = null, bool scripted = false)
    {
        by ??= People.Sophie;
        var line = s.Sc.ItemOrNull(n);
        var item = s.Item(n);
        if (line is null || item is null) return "The case doesn't have its decision items yet.";
        if (item.Decision is { } existing)
            return existing.AwaitingCoSign ? $"Item {n} is waiting for {existing.CoSignNeeded}'s co-signature." : null;
        var option = line.Option(outcome);
        if (option is null) return $"\"{outcome}\" isn't an outcome for item {n}.";
        if (!option.IsAvailable(s)) return $"\"{option.Outcome}\" isn't available here: {UnavailableWhy(s, line)}.";

        var rec = s.Rec($"item{n}");
        var ai = DeskOutcomes.AiSuggestion(s, n);
        var agrees = ai is not null && option.Outcome.Equals(ai, StringComparison.OrdinalIgnoreCase);
        if (!agrees && ai is not null && string.IsNullOrWhiteSpace(reason))
            return "Say why you're not following the AI — the reason is stored against its recommendation, with you as the approver.";

        var needsChief = People.Rank(option.Authority) > People.Rank(by.Level);
        var d = new ItemDecision(n, option.Outcome, ai ?? "(no AI recommendation)", agrees, agrees ? null : reason?.Trim(), by.Name, DateTimeOffset.UtcNow,
            reviewTask && line.ReviewTask is not null, rec?.Id, scripted,
            needsChief ? People.Helen.Name : null, needsChief ? option.AuthorityWhy ?? $"Needs the {option.Authority}." : null);
        s.RecordDecision(d);
        var ctx = PersonCtx(by, rec?.Id);
        s.AddReview(new StepReview($"item{n}", by.Name, by.Role, option.Outcome, d.Reason, d.At, scripted, rec?.Id));
        if (needsChief)
        {
            Log(s, "dataverse_update", $"dataverse.update(UW item {n} → awaiting co-signature)", agrees ? "agrees with AI" : "overrides AI · reason stored", ctx);
            Log(s, "dataverse_create", $"dataverse.create(approval request → {People.Helen.Name})", $"co-signature needed: {d.CoSignWhy}", ctx);
            return null;
        }
        if (option.Calls is not { Count: > 0 })
            Log(s, "dataverse_update", $"dataverse.update(UW item {n} → {option.Outcome.ToLowerInvariant()})", agrees ? "agrees with AI" : "overrides AI · reason stored", ctx);
        Execute(s, line, option, d, ctx);
        return null;
    }

    /// <summary>The Chief Underwriter co-signs a decision above the underwriter's authority; then its planned calls run.</summary>
    public string? CoSign(DeskState s, int n, Reviewer? by = null, bool scripted = false)
    {
        by ??= People.Helen;
        var line = s.Sc.ItemOrNull(n);
        if (line is null || s.Item(n)?.Decision is not { AwaitingCoSign: true } d) return $"Nothing on item {n} is waiting for a co-signature.";
        if (People.Rank(by.Level) < People.Rank(People.Helen.Level)) return $"Only the {People.Helen.Role} can co-sign this.";
        var signed = s.UpdateDecision(n, x => x with { CoSignedBy = by.Name, CoSignedAt = DateTimeOffset.UtcNow })!;
        var ctx = PersonCtx(by, d.AiRecommendationId);
        Log(s, "dataverse_update", $"dataverse.update(UW item {n} → co-signed)", $"{by.Name}, {by.Role}", ctx);
        s.AddReview(new StepReview($"item{n}", by.Name, by.Role, "Co-signed", null, DateTimeOffset.UtcNow, scripted, d.AiRecommendationId));
        var option = line.Option(d.Outcome);
        if (option is not null) Execute(s, line, option, signed, PersonCtx(People.Sophie, d.AiRecommendationId) with { Actor = $"{People.Sophie.Name}'s approval, co-signed by {by.Name}" });
        return null;
    }

    /// <summary>The Chief Underwriter sends a decision back to the underwriter, with a reason.</summary>
    public string? SendBack(DeskState s, int n, string? reason, Reviewer? by = null)
    {
        by ??= People.Helen;
        if (s.Item(n)?.Decision is not { AwaitingCoSign: true } d) return $"Nothing on item {n} is waiting for a co-signature.";
        if (string.IsNullOrWhiteSpace(reason)) return "Say why — the underwriter sees your reason.";
        s.ClearDecision(n);
        Log(s, "dataverse_update", $"dataverse.update(UW item {n} → sent back)", reason.Trim(), PersonCtx(by, d.AiRecommendationId));
        s.AddReview(new StepReview($"item{n}", by.Name, by.Role, "Sent back to the underwriter", reason.Trim(), DateTimeOffset.UtcNow, false, d.AiRecommendationId));
        return null;
    }

    /// <summary>Runs an outcome's planned calls once it's decided with the authority it needs, and creates its tasks.</summary>
    private void Execute(DeskState s, ScenarioItem line, ItemOption option, ItemDecision d, ToolCtx ctx)
    {
        var who = d.CoSignedBy is null ? d.By : $"{d.By}, co-signed by {d.CoSignedBy}";
        var calls = option.Calls ?? [];
        foreach (var call in calls)
        {
            var c = call.ToLowerInvariant();
            if (c.StartsWith("rules.evaluate", StringComparison.Ordinal))
                _tools.Evaluate(s, line.RuleSet, null, null, null, ctx);
            else if (c.StartsWith("dataverse.create(note", StringComparison.Ordinal))
            {
                if (s.Sc.NoteTo is not { } to) continue;
                if (s.NoteShared) Log(s, "dataverse_create", call, "already shared at the linked-records review", ctx);
                else if (s.LastReview("link") is { Choice: ReviewChoices.NotShared }) Log(s, "dataverse_create", call, $"skipped: {People.Sophie.First} chose not to share the note", ctx);
                else ShareNoteCore(s, to, (s.NoteDraft ?? DeskOffline.Link(s).Note).Trim(), People.Sophie, d.AiRecommendationId);
            }
            else if (c.StartsWith("dataverse.create(task", StringComparison.Ordinal))
            {
                var task = s.AddTask("Follow-up", option.FollowUp ?? call, who, line.N);
                Log(s, "dataverse_create", call, task.Id, ctx);
            }
            else if (c.StartsWith("dataverse.create(facultative", StringComparison.Ordinal))
            {
                var g = DeskRules.EvaluateGuidelines(s.Sc, WhatIf.For(s.Sc), s);
                var task = s.AddTask("Facultative referral",
                    $"Refer {DeskFmt.Compact(g.AboveTreaty)} of life cover above the automatic limit to Reinsurer A for facultative acceptance (TRT-NV-2012) — {who}", who, line.N);
                Log(s, "dataverse_create", call, task.Id, ctx);
            }
            else Log(s, c.StartsWith("dataverse.update", StringComparison.Ordinal) ? "dataverse_update" : "desk_action", call, "done", ctx);
        }
        if (option.FollowUp is not null && !calls.Any(c => c.StartsWith("dataverse.create(task", StringComparison.OrdinalIgnoreCase)))
        {
            var task = s.AddTask("Follow-up", option.FollowUp, who, line.N);
            Log(s, "dataverse_create", $"dataverse.create(task · {option.FollowUp.ToLowerInvariant()})", task.Id, ctx);
        }
        if (d.ReviewTask && line.ReviewTask is not null)
        {
            var task = s.AddTask("Review", line.ReviewTaskLine ?? line.ReviewTask, who, line.N);
            var month = Regex.Match(line.ReviewTask, @"\b(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)\w*\s+\d{4}");
            Log(s, "dataverse_create", $"dataverse.create(review task{(month.Success ? $" · {month.Value}" : "")})", $"{task.Id} · adviser to be told", ctx);
        }
    }

    // ── Returning work to an agent ──────────────────────────────────────────

    /// <summary>A reviewer returns an agent's result with feedback; the agent runs again with the feedback in its prompt.</summary>
    public string? ReturnToAgent(DeskState s, string stepId, string task, string? feedback, Reviewer by, bool live)
    {
        if (string.IsNullOrWhiteSpace(feedback)) return "Tell the agent what to change — your feedback goes into its prompt.";
        if (s.ActiveRun(task) is not null) return "The agent is already working on this.";
        var rec = task is "close" or "letter" ? LatestLetter(s) : s.Rec(task);
        if (rec is not null)
            s.UpdateRec(rec.Id, r => r with { Status = "Returned", DecidedBy = by.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = feedback.Trim() });
        s.AddReview(new StepReview(stepId, by.Name, by.Role, ReviewChoices.Returned, null, DateTimeOffset.UtcNow, false, rec?.Id, feedback.Trim()));
        var rerun = task == "close" && s.Variation is not null ? "letter" : task;
        _runner.Start(s, rerun, live, $"{by.Name} ({by.Role}): \"{feedback.Trim()}\"");
        return null;
    }

    // ── Close (Sophie sends the variation; Isla approves the letter) ────────

    /// <summary>The adviser letter the policy issue agent drafted last (when closing, or redrafted on its own).</summary>
    public static AiRec? LatestLetter(DeskState s) =>
        s.Recs().Where(r => r.Task is "close" or "letter" && r.Status != "Superseded").OrderBy(r => r.CompletedAt).LastOrDefault();

    public string? SendVariation(DeskState s, bool live)
    {
        if (CloseRefusal(s) is { } refusal) return refusal;
        if (s.Variation is not null) return null;
        _runner.Start(s, "close", live);
        return null;
    }

    /// <summary>Why the case can't be closed yet (null when every item is decided with the authority it needs).</summary>
    public static string? CloseRefusal(DeskState s)
    {
        if (s.Items().FirstOrDefault(i => i.AwaitingCoSign) is { } waiting)
            return $"Item {waiting.N} is waiting for {waiting.Decision!.CoSignNeeded}'s co-signature.";
        return s.AllDecided ? null : "Decide every item first — a person decides each one before the admin system changes.";
    }

    public void DraftLetter(DeskState s, bool live) => _runner.Start(s, "letter", live);

    public string? ApproveLetter(DeskState s, bool scripted = false)
    {
        var rec = LatestLetter(s);
        if (rec is null) return "There's no letter to approve yet.";
        if (s.Variation is null) return "Send the variation first: the letter explains what changed.";
        if (s.LastReview("close") is { Choice: ReviewChoices.Approved }) return null;
        var who = People.Isla;
        s.UpdateRec(rec.Id, r => r with { Status = "Accepted", DecidedBy = who.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = "Letter approved and sent" });
        Log(s, "comms_send", $"comms.send(letter → {s.Sc.Adviser.Name}, {s.Sc.Adviser.Practice})", "sent through the adviser portal", PersonCtx(who, rec.Id));
        s.AddReview(new StepReview("close", who.Name, who.Role, ReviewChoices.Approved, null, DateTimeOffset.UtcNow, scripted, rec.Id));
        return null;
    }

    // ── Rules studio (Grace, then compliance) ───────────────────────────────

    private DeskState R => _hub.RulesState;

    public void CreateDraft(bool live) => _ = CreateDraftAsync(live);

    public async Task CreateDraftAsync(bool live)
    {
        var studio = _hub.Studio;
        if (studio.Draft is not null) return;
        var draft = DeskRules.Align(DeskRules.FinNorthvaleLive, DeskRules.FinCaldova, 49);
        studio.CreateDraft(draft, People.Grace.Name);
        Log(R, "rules_createDraft", $"rules.createDraft(FIN-NV {draft.Version} · align 18–49 with FIN-CL {DeskRules.FinCaldova.Version})", "draft created", Grace);
        _tools.RunTests(R, Grace);
        _tools.Simulate(R, Grace);
        await _runner.RunAsync(R, "changenote", live);
    }

    public void SetMultiple(string band, int multiple)
    {
        var studio = _hub.Studio;
        if (studio.Draft is null || studio.RuleStatus != "Draft") return;
        studio.SetDraftMultiple(band, multiple);
        Log(R, "rules_updateDraft", $"rules.updateDraft(FIN-NV {studio.Draft.Version} · {band} → {multiple} ×)", "row updated", Grace);
        _tools.RunTests(R, Grace);
        _tools.Simulate(R, Grace);
    }

    public void RunTests() => _tools.RunTests(R, Grace);

    public void Simulate() => _tools.Simulate(R, Grace);

    public string? SendForReview(bool scripted = false)
    {
        var studio = _hub.Studio;
        if (studio.Tests is not { AllPass: true }) return "Every test must pass before the change goes to compliance.";
        if (studio.Simulation is null) return "Run the impact simulation first.";
        if (!studio.SendForReview()) return "The draft can't be sent for review in its current state.";
        Log(R, "rules_submit", $"rules.submit(FIN-NV {studio.Draft!.Version} → compliance review)", "in review", Grace);
        if (R.Rec("changenote") is { Status: "Proposed" } note)
            R.UpdateRec(note.Id, r => r with { Status = "Accepted", DecidedBy = People.Grace.Name, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = "Change note sent with the change for compliance review" });
        R.AddReview(new StepReview("rules", People.Grace.Name, People.Grace.Role, ReviewChoices.Sent, null, DateTimeOffset.UtcNow, scripted, R.Rec("changenote")?.Id));
        return null;
    }

    public string? ApproveAsCompliance(bool scripted = false)
    {
        var studio = _hub.Studio;
        if (!studio.ApproveRuleChange(People.Quinn.Name)) return "Nothing is waiting for compliance review.";
        Log(R, "rules_approve", $"rules.approve(FIN-NV {studio.Draft!.Version} · effective {DeskFmt.ShortYear(DeskSeed.ProposedEffective)})", "approved · not live until effective",
            new ToolCtx("rules", $"{People.Quinn.Name} ({People.Quinn.Role})"));
        R.AddReview(new StepReview("compliance", People.Quinn.Name, People.Quinn.Role, ReviewChoices.Approved, null, DateTimeOffset.UtcNow, scripted, R.Rec("changenote")?.Id));
        return null;
    }

    public string? ReturnToDraft(string? reason = null)
    {
        if (!_hub.Studio.ReturnRuleChange()) return "Nothing is waiting for compliance review.";
        Log(R, "rules_return", $"rules.return(FIN-NV {_hub.Studio.Draft!.Version} → draft)", string.IsNullOrWhiteSpace(reason) ? "returned to the rules owner" : reason.Trim(),
            new ToolCtx("rules", $"{People.Quinn.Name} ({People.Quinn.Role})"));
        R.AddReview(new StepReview("compliance", People.Quinn.Name, People.Quinn.Role, ReviewChoices.Returned, null, DateTimeOffset.UtcNow, false, R.Rec("changenote")?.Id, reason?.Trim()));
        return null;
    }

    /// <summary>The rules owner edits the change note the rules assistant drafted.</summary>
    public void EditChangeNote(string text)
    {
        var studio = _hub.Studio;
        if (studio.Draft is null || studio.RuleStatus != "Draft" || string.IsNullOrWhiteSpace(text)) return;
        studio.SetChangeNote(text.Trim());
        Log(R, "rules_updateNote", $"rules.updateNote(FIN-NV {studio.Draft.Version})", "change note edited", Grace);
    }
}
