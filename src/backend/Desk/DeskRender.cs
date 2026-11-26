using System.Text;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// An AI recommendation from the desk as Markdown, for places outside the
/// desk's own screens (the agent pages' "Try it").
/// </summary>
public static class DeskRender
{
    /// <summary>The desk task an agent does when someone tries it on the desk case.</summary>
    public static string? TaskFor(string agentKey) => agentKey switch
    {
        "screen" => "screen",
        "intake" => "intake",
        "link" => "link",
        "reasoning" => "item2",
        "similar" => "similar2",
        "issue" => "letter",
        "rules" => "changenote",
        _ => null,
    };

    /// <summary>Where the task's result is shown on the desk.</summary>
    public static string ScreenFor(string task) => task switch
    {
        "screen" => $"/desk/cases/{DeskSeed.CaseNumber}",
        "intake" => $"/desk/cases/{DeskSeed.CaseNumber}",
        "link" => $"/desk/customers/{DeskSeed.Aisha.Id}",
        "item1" => $"/desk/cases/{DeskSeed.CaseNumber}/items/1",
        "item2" or "similar2" => $"/desk/cases/{DeskSeed.CaseNumber}/items/2",
        "item3" => $"/desk/cases/{DeskSeed.CaseNumber}/items/3",
        "letter" or "close" => $"/desk/cases/{DeskSeed.CaseNumber}/letter",
        "changenote" => "/desk/rules",
        _ => "/desk",
    };

    public static string Markdown(AiRec rec)
    {
        var sb = new StringBuilder();
        static string Cites(IReadOnlyList<string> c) => c.Count == 0 ? "" : $" _({string.Join(", ", c)})_";
        switch (rec.Payload)
        {
            case ScreenPayload p:
                sb.AppendLine(p.Banner).AppendLine();
                foreach (var d in p.Documents)
                    sb.AppendLine($"- **{d.Title}** — {(d.Redactions == 0 ? "clear" : $"{d.Redactions} passage withheld (p.{string.Join(", p.", d.Pages)}, {d.Category})")}");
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
                sb.AppendLine().AppendLine("**Why it doesn't change the increase**").AppendLine();
                foreach (var w in p.WhyNot) sb.AppendLine($"- {w}");
                sb.AppendLine().AppendLine("**Exposure note (draft, shared only when Sophie approves)**").AppendLine().AppendLine($"> {p.ExposureNote}");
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
            case LoadingPayload p:
                sb.AppendLine($"**Suggestion:** {p.Suggestion} _(confidence: {p.Confidence})_").AppendLine();
                foreach (var r in p.Reasons) sb.AppendLine($"- {r.Text}{Cites(r.Cites)}");
                if (p.AlsoChecked is { } also2) sb.AppendLine().AppendLine($"**Also checked:** {also2.Rule} {also2.Text}");
                sb.AppendLine().AppendLine("**What would change this**").AppendLine();
                foreach (var w in p.WouldChange) sb.AppendLine($"- {w}");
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
        sb.AppendLine().AppendLine($"_AI recommendation {rec.Id} · {(rec.Mode == "live" ? rec.Model : "offline replay")} · {rec.PromptVersion} · [see it on the desk]({ScreenFor(rec.Task)})_");
        return sb.ToString();
    }
}
