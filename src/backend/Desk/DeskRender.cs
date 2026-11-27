using System.Text;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// An AI recommendation from the desk as Markdown, for places outside the
/// desk's own screens (the agent pages' "Try it").
/// </summary>
public static class DeskRender
{
    /// <summary>The desk task an agent does when someone tries it on a scenario's case.</summary>
    public static string? TaskFor(DeskScenario sc, string agentKey) => agentKey switch
    {
        "screen" => "screen",
        "intake" => "intake",
        "link" => "link",
        "reasoning" => $"item{(sc.Items.FirstOrDefault(i => !i.Contractual) ?? sc.Items[0]).N}",
        "similar" => sc.Items.FirstOrDefault(i => !i.Contractual) is { } j ? $"similar{j.N}" : null,
        "issue" => "letter",
        "rules" => "changenote",
        _ => null,
    };

    /// <summary>Where the task's result is shown on the desk.</summary>
    public static string ScreenFor(DeskScenario sc, string task)
    {
        if (DeskTasks.ItemOf(task) is { } n) return $"/desk/cases/{sc.CaseNumber}/items/{n}";
        return task switch
        {
            "screen" or "intake" => $"/desk/cases/{sc.CaseNumber}",
            "link" => $"/desk/customers/{sc.Person.Id}",
            "letter" or "close" => $"/desk/cases/{sc.CaseNumber}/letter",
            "changenote" => "/desk/rules",
            _ => $"/desk/run/{sc.Key}",
        };
    }

    public static string Markdown(DeskScenario sc, AiRec rec)
    {
        var sb = new StringBuilder();
        static string Cites(IReadOnlyList<string> c) => c.Count == 0 ? "" : $" _({string.Join(", ", c)})_";
        switch (rec.Payload)
        {
            case ScreenPayload p:
                sb.AppendLine(p.Banner).AppendLine();
                foreach (var d in p.Documents)
                    sb.AppendLine($"- **{d.Title}** — {(d.Redactions == 0 ? "clear" : $"{DeskFmt.Plural(d.Redactions, "passage")} withheld (p.{string.Join(", p.", d.Pages)}, {d.Category})")}");
                break;
            case IntakePayload p:
                foreach (var i in p.Items) sb.AppendLine($"{i.N}. **{i.Title}** — {i.Kind}: {i.Basis} (rule set {i.RuleSet})");
                sb.AppendLine().AppendLine(p.Note);
                break;
            case LinkPayload p:
                sb.AppendLine("**What you need to know**").AppendLine();
                foreach (var l in p.NeedToKnow) sb.AppendLine($"- {l.Text}{(l.Tag is { } t ? $" _({t})_" : "")}");
                sb.AppendLine().AppendLine($"**Link found:** {p.LinkFound}").AppendLine();
                sb.AppendLine($"**Suggested:** {p.Suggested}").AppendLine();
                sb.AppendLine("**Why it matters**").AppendLine();
                foreach (var w in p.WhyItMatters) sb.AppendLine($"- {w}");
                sb.AppendLine().AppendLine("**Why it doesn't change the decisions**").AppendLine();
                foreach (var w in p.WhyNot) sb.AppendLine($"- {w}");
                if (sc.NoteTo is { } to && !string.IsNullOrWhiteSpace(p.Note))
                    sb.AppendLine().AppendLine($"**{to.Label} for {to.Audience} (draft, shared only when Sophie approves)**").AppendLine().AppendLine($"> {p.Note}");
                break;
            case ActionPayload p:
                sb.AppendLine($"**Recommended action:** {p.Recommendation} _(confidence: {p.Confidence})_").AppendLine();
                foreach (var r in p.Reasons) sb.AppendLine($"- {r.Text}{Cites(r.Cites)}");
                sb.AppendLine().AppendLine("**On Sophie's approval the desk will run**").AppendLine();
                foreach (var c in p.PlannedCalls) sb.AppendLine($"- `{c}`");
                break;
            case ChainPayload p:
                sb.AppendLine("**Evidence (screened)**").AppendLine();
                foreach (var e in p.Evidence) sb.AppendLine($"- {e.Label} — {e.Note}{(e.Restricted ? " _(restricted)_" : "")}");
                sb.AppendLine().AppendLine("**Findings**").AppendLine();
                foreach (var f in p.Findings) sb.AppendLine($"- {f.Text}{Cites(f.Cites)}");
                sb.AppendLine().AppendLine($"**Underwriting manual:** {p.Manual.Rule} — {p.Manual.Text}");
                if (p.AlsoChecked is { } also) sb.AppendLine().AppendLine($"**Also checked:** {also.Rule} {also.Text}");
                sb.AppendLine().AppendLine($"**Suggested outcome:** {p.Outcome} _(confidence: {p.Confidence})_").AppendLine();
                sb.AppendLine("**What would change this**").AppendLine();
                foreach (var w in p.WouldChange) sb.AppendLine($"- {w}");
                sb.AppendLine().AppendLine(p.NoneFound);
                break;
            case SimilarPayload p:
                sb.AppendLine($"**{p.Summary}**").AppendLine().AppendLine($"Comparable because: {p.ComparableBecause}").AppendLine();
                foreach (var o in p.Outliers) sb.AppendLine($"- **{o.Case}** — {o.Why}");
                break;
            case LetterPayload p:
                sb.AppendLine(p.Markdown);
                break;
            case ChangeNotePayload p:
                sb.AppendLine("**Change note for compliance**").AppendLine().AppendLine($"> {p.ChangeNote}").AppendLine();
                sb.AppendLine("**Version for advisers**").AppendLine().AppendLine(p.AdviserVersion).AppendLine();
                sb.AppendLine($"**Impact:** {p.ImpactSummary}").AppendLine();
                sb.AppendLine("**Edge cases to test**").AppendLine();
                foreach (var e in p.EdgeCases) sb.AppendLine($"- {e}");
                break;
            default:
                sb.AppendLine(rec.RawText);
                break;
        }
        if (rec.GuardNotes.Count > 0)
        {
            sb.AppendLine().AppendLine("**Guardrail corrections**").AppendLine();
            foreach (var n in rec.GuardNotes) sb.AppendLine($"- {n}");
        }
        sb.AppendLine().AppendLine($"_Recommendation {rec.Id} on {sc.CaseNumber} · {(rec.Mode == "live" ? rec.Model.Replace(" (Foundry)", "") : "rules engine")} · {rec.PromptVersion} · [see it on the desk]({ScreenFor(sc, rec.Task)})_");
        return sb.ToString();
    }
}
