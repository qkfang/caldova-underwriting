namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// What people do on the desk. Sophie approves, agrees, disagrees or overrides
/// (with a reason), and only then do the agent's planned tool calls run — under
/// her permissions, logged against the recommendation. Grace drafts, tests and
/// simulates rule changes; compliance approves them before they take effect.
/// </summary>
public sealed class DeskActions
{
    private readonly DeskState _s;
    private readonly DeskTools _tools;
    private readonly DeskAgentRunner _runner;

    public DeskActions(DeskState state, DeskTools tools, DeskAgentRunner runner)
    {
        _s = state;
        _tools = tools;
        _runner = runner;
    }

    private static ToolCtx Sophie(string? recId) =>
        new("approval", recId is null ? $"{DeskSeed.Underwriter} (approval)" : $"{DeskSeed.Underwriter}'s approval · plan {recId}");

    private static ToolCtx Grace => new("rules", $"{DeskSeed.RulesOwner} ({DeskSeed.RulesOwnerRole})");

    // ── Item 1: insurability increase ───────────────────────────────────────

    /// <summary>Approves the increase; with <paramref name="shareNote"/> also shares the exposure note (the agent's recommended action).</summary>
    public string? ApproveIncrease(bool shareNote, string? noteText = null)
    {
        var item = _s.Item(1);
        if (item is null) return "The case doesn't have its decision items yet.";
        if (item.Decided) return null;
        var gio = DeskRules.EvaluateGio(DeskRules.GioCap);
        if (!gio.Eligible) return "The option's conditions aren't all met — the increase can't be approved under the option.";

        var rec = _s.Rec("item1");
        var ctx = Sophie(rec?.Id);
        _tools.Evaluate(DeskRules.GioSet, null, null, null, ctx);
        if (shareNote && !_s.ExposureShared)
            ShareNote(noteText ?? _s.NoteDraft ?? DeskOffline.ExposureNote(_s), rec?.Id, ctx);
        _s.RecordDecision(new ItemDecision(1, "Approved", rec?.As<ActionPayload>()?.Recommendation ?? "Approve the increase.", true, null,
            DeskSeed.Underwriter, DateTimeOffset.UtcNow, false, rec?.Id));
        _s.LogTool("dataverse_update", "dataverse.update(UW item 1 → approved)", "approved", null, null, "approval", ctx.Actor);
        return null;
    }

    public void ShareExposureNote(string? text = null)
    {
        if (_s.ExposureShared) return;
        var rec = _s.Rec("link");
        ShareNote(text ?? _s.NoteDraft ?? DeskOffline.ExposureNote(_s), rec?.Id, Sophie(rec?.Id));
    }

    private void ShareNote(string text, string? recId, ToolCtx ctx)
    {
        var note = _s.AddNote(DeskSeed.ApplicationNumber, text.Trim(), DeskSeed.Underwriter, recId);
        _s.LogTool("dataverse_create", $"dataverse.create(note → {DeskSeed.ApplicationNumber})", note.Id, null, null, "approval", ctx.Actor);
        if (recId is not null)
            _s.UpdateRec(recId, r => r.Status == "Proposed" ? r with { Status = "Accepted", DecidedBy = DeskSeed.Underwriter, DecidedAt = DateTimeOffset.UtcNow, DecisionNote = "Exposure note shared" } : r);
    }

    public void SaveNoteDraft(string text) => _s.SetNoteDraft(text);

    // ── Item 2: exclusion review ────────────────────────────────────────────

    public string? DecideExclusion(string outcome, string? reason)
    {
        var item = _s.Item(2);
        if (item is null) return "The case doesn't have its decision items yet.";
        var rec = _s.Rec("item2");
        var ai = rec?.As<ChainPayload>()?.Outcome ?? "Remove exclusion";
        var agrees = outcome.Equals(ai, StringComparison.OrdinalIgnoreCase);
        if (!agrees && string.IsNullOrWhiteSpace(reason)) return "Say why you disagree — the reason is stored against the AI recommendation.";
        _s.RecordDecision(new ItemDecision(2, outcome, ai, agrees, agrees ? null : reason!.Trim(), DeskSeed.Underwriter, DateTimeOffset.UtcNow, false, rec?.Id));
        _s.LogTool("dataverse_update", $"dataverse.update(UW item 2 → {outcome.ToLowerInvariant()})", agrees ? "agrees with AI" : "overrides AI", null, null, "approval", Sophie(rec?.Id).Actor);
        return null;
    }

    // ── Item 3: loading review ──────────────────────────────────────────────

    public string? DecideLoading(string outcome, string? reason, bool reviewTask)
    {
        var item = _s.Item(3);
        if (item is null) return "The case doesn't have its decision items yet.";
        var rec = _s.Rec("item3");
        var ai = rec?.As<LoadingPayload>()?.Suggestion ?? "Remove loading";
        var agrees = outcome.Equals(ai, StringComparison.OrdinalIgnoreCase);
        if (!agrees && string.IsNullOrWhiteSpace(reason)) return "An override reason is required — it's stored against the AI recommendation, with you as the approver.";
        _s.RecordDecision(new ItemDecision(3, outcome, ai, agrees, agrees ? null : reason!.Trim(), DeskSeed.Underwriter, DateTimeOffset.UtcNow, reviewTask, rec?.Id));
        _s.LogTool("dataverse_update", $"dataverse.update(UW item 3 → {outcome.ToLowerInvariant()})", agrees ? "agrees with AI" : "overrides AI · reason stored", null, null, "approval", Sophie(rec?.Id).Actor);
        if (reviewTask)
            _s.LogTool("dataverse_create", $"dataverse.create(review task · {DeskSeed.ReviewMonth})", "task created; adviser to be told", null, null, "approval", Sophie(rec?.Id).Actor);
        return null;
    }

    // ── Close ───────────────────────────────────────────────────────────────

    public string? SendVariation(bool live)
    {
        if (_s.Items().Count < DeskSeed.RequestLines.Count || _s.Items().Any(i => !i.Decided))
            return "Decide every item first — a person decides each one before the admin system changes.";
        if (_s.Variation is not null) return null;
        _runner.Start("close", live);
        return null;
    }

    public void DraftLetter(bool live) => _runner.Start("letter", live);

    // ── Rules studio ────────────────────────────────────────────────────────

    public void CreateDraft(bool live)
    {
        if (_s.Draft is not null) return;
        var draft = DeskRules.Align(DeskRules.FinNorthvaleLive, DeskRules.FinCaldova, 49);
        _s.CreateDraft(draft, DeskSeed.RulesOwner);
        _s.LogTool("rules_createDraft", $"rules.createDraft(FIN-NV {draft.Version} · align 18–49 with FIN-CL {DeskRules.FinCaldova.Version})", "draft created", null, null, "rules", Grace.Actor);
        _tools.RunTests(Grace);
        _tools.Simulate(Grace);
        _runner.Start("changenote", live);
    }

    public void SetMultiple(string band, int multiple)
    {
        if (_s.Draft is null || _s.RuleStatus != "Draft") return;
        _s.SetDraftMultiple(band, multiple);
        _s.LogTool("rules_updateDraft", $"rules.updateDraft(FIN-NV {_s.Draft.Version} · {band} → {multiple} ×)", "row updated", null, null, "rules", Grace.Actor);
        _tools.RunTests(Grace);
        _tools.Simulate(Grace);
    }

    public void RunTests() => _tools.RunTests(Grace);

    public void Simulate() => _tools.Simulate(Grace);

    public string? SendForReview()
    {
        if (_s.Tests is not { AllPass: true }) return "Every test must pass before the change goes to compliance.";
        if (_s.Simulation is null) return "Run the impact simulation first.";
        if (!_s.SendForReview()) return "The draft can't be sent for review in its current state.";
        _s.LogTool("rules_submit", $"rules.submit(FIN-NV {_s.Draft!.Version} → compliance review)", "in review", null, null, "rules", Grace.Actor);
        return null;
    }

    public string? ApproveAsCompliance()
    {
        if (!_s.ApproveRuleChange(DeskSeed.ComplianceReviewer)) return "Nothing is waiting for compliance review.";
        _s.LogTool("rules_approve", $"rules.approve(FIN-NV {_s.Draft!.Version} · effective {DeskFmt.ShortYear(DeskSeed.ProposedEffective)})", "approved · not live until effective",
            null, null, "rules", $"{DeskSeed.ComplianceReviewer} ({DeskSeed.ComplianceRole})");
        return null;
    }

    public void ReturnToDraft() => _s.ReturnRuleChange();

    /// <summary>The rules owner edits the change note the rules assistant drafted.</summary>
    public void EditChangeNote(string text)
    {
        if (_s.Draft is null || _s.RuleStatus != "Draft" || string.IsNullOrWhiteSpace(text)) return;
        _s.SetChangeNote(text.Trim());
        _s.LogTool("rules_updateNote", $"rules.updateNote(FIN-NV {_s.Draft.Version})", "change note edited", null, null, "rules", Grace.Actor);
    }
}
