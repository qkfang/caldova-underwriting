using System.Text.Json;
using System.Text.RegularExpressions;
using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// The case plan: which specialists work the case, in what order, and who
/// approves. Tessa's agent proposes it (JSON); the workbench then applies
/// guardrails from the rules so a plan can never skip a required step (for
/// example STP without the rules engine's acceptance, or a facultative case
/// without the reinsurance check).
/// </summary>
public record WorkbenchPlan(
    string Route,
    List<string> Specialists,
    string Priority,
    string Approver,
    List<string> Reasons,
    string Source)
{
    private static readonly string[] Order = ["evidence", "medical", "financial", "reinsurance"];

    public bool Stp => Route == "stp";

    public static WorkbenchPlan Deterministic(UwCase c)
    {
        var rules = UnderwritingManual.RunRulesEngine(c);
        var rec = UnderwritingManual.Recommend(c);
        if (rules.Stp)
            return new("stp", [], "standard", rec.Authority.Approver, ["Inside the STP mandate"], "Rules");

        var specialists = new List<string>();
        if (c.Evidence.Count > 0) specialists.Add("evidence");
        if (c.Impairments.Any(i => i.Code != "smoker") || c.Documents.Any(d => d.Type is "GP report" or "Pathology" or "Medical examination"))
            specialists.Add("medical");
        if (c.Covers.Any(cv => cv.IsIncomeProtection || cv.Purpose != "Personal") || c.Life.SelfEmployed || c.Impairments.Any(i => i.Code == "motor-sport"))
            specialists.Add("financial");
        if (UnderwritingManual.CheckTreaty(c).FacultativeRequired) specialists.Add("reinsurance");
        var priority = c.Business is not null || c.IsIncrease ? "high" : "standard";
        return new("referral", specialists, priority, rec.Authority.Approver, rules.ReferralReasons.ToList(), "Rules");
    }

    /// <summary>Parses the JSON plan from the Team Leader agent's reply (a ```json block or the first object).</summary>
    public static WorkbenchPlan? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var m = Regex.Match(text, @"```(?:json)?\s*(\{.*?\})\s*```", RegexOptions.Singleline);
        var json = m.Success ? m.Groups[1].Value : Regex.Match(text, @"\{.*?\}", RegexOptions.Singleline).Value;
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string Str(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            List<string> Arr(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim().ToLowerInvariant()).ToList()
                : [];
            var route = Str("route").ToLowerInvariant();
            if (route is not ("stp" or "referral")) return null;
            return new(route, Arr("specialists").Where(s => Order.Contains(s)).Distinct().ToList(),
                Str("priority") is { Length: > 0 } p ? p : "standard", Str("approver"), Arr("reasons"), "Tessa's agent");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Applies the rules' guardrails to the agent's plan and records what was corrected.</summary>
    public static (WorkbenchPlan Plan, List<string> Corrections) Guard(WorkbenchPlan? proposed, UwCase c)
    {
        var required = Deterministic(c);
        var corrections = new List<string>();
        if (proposed is null)
            return (required with { Source = "Rules (Tessa's plan couldn't be read)" }, ["Used the rules' plan"]);

        if (proposed.Route != required.Route)
            corrections.Add(required.Stp
                ? "Route set to STP: the rules engine accepted the case inside the mandate"
                : "Route set to referral: only the rules engine can accept a case straight through");

        var specialists = new List<string>(proposed.Specialists);
        foreach (var s in required.Specialists.Where(s => !specialists.Contains(s)))
        {
            specialists.Add(s);
            corrections.Add($"Added {s}: required by the rules");
        }
        if (required.Stp) specialists.Clear();
        specialists = Order.Where(specialists.Contains).ToList();

        if (!string.Equals(proposed.Approver, required.Approver, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(proposed.Approver))
            corrections.Add($"Approver set to {required.Approver} by the authority matrix");

        return (new WorkbenchPlan(required.Route, specialists, proposed.Priority, required.Approver,
            proposed.Reasons.Count > 0 ? proposed.Reasons : required.Reasons,
            corrections.Count == 0 ? "Tessa's agent" : "Tessa's agent + rule guardrails"), corrections);
    }
}
