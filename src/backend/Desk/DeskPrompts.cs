using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CaldovaUnderwriting.App.Desk;

/// <summary>
/// The desk's agent tasks: "screen", "intake", "link", "item{n}" (the
/// reasoning agent on decision item n), "similar{n}" (similar decisions for a
/// judgement item), "letter", "close" and "changenote".
/// </summary>
public static class DeskTasks
{
    public static int? ItemOf(string task)
    {
        var m = Regex.Match(task, @"^(?:item|similar)(\d+)$");
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    public static bool IsTask(DeskScenario sc, string task) =>
        task is "screen" or "intake" or "link" or "letter" or "close" or "changenote" ||
        (ItemOf(task) is { } n && sc.ItemOrNull(n) is { } item && (task.StartsWith("item", StringComparison.Ordinal) || !item.Contractual));

    /// <summary>The agent that does a task, the decision item it's about and its title.</summary>
    public static (string Agent, int? Item, string Title) Info(DeskScenario sc, string task)
    {
        switch (task)
        {
            case "screen": return ("screen", null, "Genetic screen of every document");
            case "intake": return ("intake", null, "Split the request into decision items");
            case "link": return ("link", null, "Find linked records across both books");
            case "letter": return ("issue", null, "Draft the adviser letter");
            case "close": return ("issue", null, "Send the variation and draft the adviser letter");
            case "changenote": return ("rules", null, "Draft the change note");
        }
        var n = ItemOf(task) ?? throw new ArgumentException($"Unknown desk task '{task}'.");
        if (task.StartsWith("similar", StringComparison.Ordinal)) return ("similar", n, $"Find similar decisions for item {n}");
        return ("reasoning", n, sc.Item(n).Contractual ? $"Recommend an action on item {n}" : $"Reason from the evidence to the manual on item {n}");
    }

    /// <summary>The agent work in by the time the underwriter starts her morning, in order.</summary>
    public static IReadOnlyList<string> Morning(DeskScenario sc) =>
        ["screen", "intake", "link", .. sc.Items.SelectMany(i => i.Contractual ? new[] { $"item{i.N}" } : [$"similar{i.N}", $"item{i.N}"])];
}

/// <summary>
/// What each desk task asks its agent to do, the MCP tool calls the task uses
/// (replayed offline, or run for the agent when MCP isn't connected), and the
/// prompt sent to the Foundry agent.
/// </summary>
public static class DeskPrompts
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool IsRulesTask(string task) => task == "changenote";

    private static (string Label, Func<DeskTools, ToolCtx, object> Call) P(string label, Func<DeskTools, ToolCtx, object> call) => (label, call);

    /// <summary>The tool calls a task makes, in order. Offline replays use them; so does the prompt prefetch when MCP isn't connected.</summary>
    public static IReadOnlyList<(string Label, Func<DeskTools, ToolCtx, object> Call)> ToolPlan(DeskState s, string task)
    {
        var sc = s.Sc;
        var plan = new List<(string, Func<DeskTools, ToolCtx, object>)>();
        switch (task)
        {
            case "screen":
                plan.Add(P("documents_list", (t, c) => t.ListDocuments(s, sc.CaseNumber, c)));
                plan.AddRange(sc.Documents.Select(d => P($"screen_genetic {d.FileName}", (t, c) => t.ScreenGenetic(s, d.Id, c))));
                return plan;
            case "intake":
                plan.Add(P("dataverse_query uw_case", (t, c) => t.Query(s, "uw_case", null, c)));
                plan.Add(P("documents_list", (t, c) => t.ListDocuments(s, sc.CaseNumber, c)));
                plan.AddRange(sc.Items.Select(i => P($"dataverse_create item {i.N}",
                    (t, c) => t.Create(s, "uw_request_item", i.N, i.Title, i.Contractual ? "contractual" : "judgement", i.Basis, null, c))));
                return plan;
            case "link":
                plan.Add(P("dataverse_search", (t, c) => t.Search(s, sc.Person.Name, c)));
                plan.Add(P("dataverse_query application", (t, c) => t.Query(s, "application", "same life", c)));
                plan.Add(P("dataverse_query group_cover", (t, c) => t.Query(s, "group_cover", "same life", c)));
                plan.Add(P("dataverse_query claims", (t, c) => t.Query(s, "claims", "same life", c)));
                if (sc.OtherPolicies.Count > 0) plan.Add(P("dataverse_query other_policy", (t, c) => t.Query(s, "other_policy", "same life", c)));
                plan.Add(P("rules_evaluate guidelines", (t, c) => t.Evaluate(s, "guidelines", null, null, null, c)));
                plan.Add(P("documents_list", (t, c) => t.ListDocuments(s, sc.CaseNumber, c)));
                return plan;
            case "letter":
                plan.Add(P("dataverse_query decisions", (t, c) => t.Query(s, "decision", null, c)));
                plan.Add(P("admin_getPolicy", (t, c) => t.GetPolicy(s, sc.Policy.Number, c)));
                return plan;
            case "close":
                plan.Add(P("admin_sendVariation", (t, c) => t.SendVariation(s, sc.CaseNumber, c)));
                plan.Add(P("dataverse_query decisions", (t, c) => t.Query(s, "decision", null, c)));
                return plan;
            case "changenote":
                plan.Add(P("rules_getRuleSet FIN-NV", (t, c) => t.GetRuleSet(s, "FIN-NV", c)));
                plan.Add(P("rules_runTests", (t, c) => t.RunTests(s, c)));
                plan.Add(P("rules_simulate", (t, c) => t.Simulate(s, c)));
                return plan;
        }

        if (DeskTasks.ItemOf(task) is not { } n || sc.ItemOrNull(n) is not { } item) return plan;
        var topic = item.Topic.Length > 0 ? DeskSeed.Topic(item.Topic).Query : item.Title;
        if (task.StartsWith("similar", StringComparison.Ordinal))
        {
            plan.Add(P("dataverse_searchDecisions", (t, c) => t.SearchDecisions(s, topic, c)));
            if (item.Rules.Count > 0) plan.Add(P($"manual_lookup {item.Rules[0]}", (t, c) => t.LookupRule(s, item.Rules[0], c)));
            return plan;
        }
        if (item.Contractual)
        {
            plan.Add(P($"rules_evaluate {item.RuleSet}", (t, c) => t.Evaluate(s, item.RuleSet, null, null, null, c)));
            plan.Add(P("rules_evaluate guidelines", (t, c) => t.Evaluate(s, "guidelines", null, null, null, c)));
            if (sc.Applications.Count > 0) plan.Add(P("dataverse_query application", (t, c) => t.Query(s, "application", "linked", c)));
            if (sc.Claims.Any(x => x.Open)) plan.Add(P("dataverse_query claims", (t, c) => t.Query(s, "claims", "same life", c)));
            if (item.RuleSet == DeskRules.ReinSet) plan.Add(P("admin_getPolicy", (t, c) => t.GetPolicy(s, sc.Policy.Number, c)));
            return plan;
        }

        var genetic = DeskTools.GeneticPages(sc).Select(g => g.DocumentId).ToHashSet();
        foreach (var id in item.Documents.Where(d => genetic.Contains(d) || !s.IsScreened(d)))
            plan.Add(P($"screen_genetic {sc.Document(id).FileName}", (t, c) => t.ScreenGenetic(s, id, c)));
        foreach (var id in item.Documents)
            plan.Add(P($"documents_read {sc.Document(id).FileName}", (t, c) => t.ReadDocument(s, id, c)));
        if (item.ReadsClaims) plan.Add(P("dataverse_query claims", (t, c) => t.Query(s, "claims", "same life", c)));
        if (sc.OtherPolicies.Any(o => o.DecisionCase is not null)) plan.Add(P("dataverse_query other_policy", (t, c) => t.Query(s, "other_policy", "same condition", c)));
        plan.Add(P($"rules_evaluate {item.RuleSet}", (t, c) => t.Evaluate(s, item.RuleSet, null, null, null, c)));
        plan.AddRange(item.Rules.Select(r => P($"manual_lookup {r}", (t, c) => t.LookupRule(s, r, c))));
        plan.Add(P("dataverse_searchDecisions", (t, c) => t.SearchDecisions(s, topic, c)));
        plan.Add(P("dataverse_create ai_recommendation", (t, c) => t.Create(s, "ai_recommendation", null, null, null, null, item.Short, c)));
        return plan;
    }

    private static string Options(ScenarioItem item) => string.Join(" | ", item.Options.Select(o => $"\"{o.Outcome}\""));

    public static string TaskText(DeskState s, string task)
    {
        var sc = s.Sc;
        var person = sc.Person;
        switch (task)
        {
            case "screen":
                return "Screen every document on the case for genetic test content before anyone reads it. List the documents (documents_list) and run screen_genetic on each one. " +
                       "Don't read any document. Report what was withheld.";
            case "intake":
                return $"A request has just arrived. Read it (dataverse_query with table \"uw_case\"; documents_list) and split it into decision items, one per request line ({sc.Items.Count} lines). " +
                       "Create each item with dataverse_create (table \"uw_request_item\", with n, title, kind and basis). Mark each item contractual (a right the policy gives — an insurability option, reinstatement — " +
                       "decided by its conditions) or judgement (an underwriting decision on evidence).";
            case "link":
                var tables = sc.OtherPolicies.Count > 0 ? "\"application\", \"group_cover\", \"claims\" and \"other_policy\"" : "\"application\", \"group_cover\" and \"claims\"";
                var note = sc.NoteTo is { } to
                    ? $"Draft a {to.Label.ToLowerInvariant()} for {to.Audience} on {to.Record} in the \"note\" field (shared only if Sophie approves)."
                    : "No other team needs a note on this case: leave \"note\" empty.";
                return $"Find everything in both books connected to the life insured, {person.Name} (dataverse_search; dataverse_query for {tables}), get the total life cover on {person.His} life " +
                       "from the rules engine (rules_evaluate with ruleSet \"guidelines\") and check the documents' screening status (documents_list). Tell Sophie what she needs to know — what's linked, " +
                       $"why it matters and when it doesn't, including any record that only looks linked — and the suggested next step. {note}";
            case "letter":
                return $"Every item on the case is decided. Draft the letter to the adviser, {sc.Adviser.Name} ({sc.Adviser.Practice}), explaining each decision in plain English " +
                       "(dataverse_query \"decision\"; admin_getPolicy). Don't send anything, and don't state premiums.";
            case "close":
                return "Every item on the case is decided and Sophie has asked you to close it. Send the variation to the Northvale admin system with admin_sendVariation, then draft the letter to the adviser, " +
                       $"{sc.Adviser.Name} ({sc.Adviser.Practice}), explaining each decision in plain English (dataverse_query \"decision\"). Include any follow-up or review task the decisions created. Don't state premiums.";
            case "changenote":
                return $"{People.Grace.Name} ({People.Grace.Role}) has drafted version {s.Studio.Draft?.Version ?? "v3.1"} of the Northvale financial guideline FIN-NV to align ages 18–49 with Caldova Life. " +
                       "Read it (rules_getRuleSet \"FIN-NV\"), run the tests (rules_runTests) and the impact simulation (rules_simulate), then draft the change note for compliance, a version for advisers, " +
                       "and the edge cases you'd add to the tests.";
        }

        if (DeskTasks.ItemOf(task) is not { } n || sc.ItemOrNull(n) is not { } item) return "Help with the case.";
        var topic = item.Topic.Length > 0 ? DeskSeed.Topic(item.Topic).Query : item.Title.ToLowerInvariant();
        if (task.StartsWith("similar", StringComparison.Ordinal))
            return $"Find comparable past decisions across both books for decision item {n}, {item.Title.ToLowerInvariant()} (dataverse_searchDecisions \"{topic}\"), " +
                   "and explain how such cases usually go and the outliers.";

        if (item.Contractual)
        {
            var calls = item.Options.SelectMany(o => o.Calls ?? []).Distinct().ToList();
            var extra = new List<string>();
            if (sc.Applications.Count > 0) extra.Add("the linked application (dataverse_query \"application\")");
            if (sc.Claims.Any(c => c.Open)) extra.Add("the open claim (dataverse_query \"claims\")");
            if (item.RuleSet == DeskRules.ReinSet) extra.Add("the policy (admin_getPolicy)");
            var chief = item.Options.Any(o => o.Authority == People.Helen.Level)
                ? $" Some outcomes need the {People.Helen.Role}'s co-signature ({string.Join("; ", item.Options.Where(o => o.Authority == People.Helen.Level).Select(o => $"\"{o.Outcome}\": {o.AuthorityWhy}"))}): say so in your reasons if it applies."
                : "";
            return $"Decision item {n}: {item.Title} — {item.Basis}. Run the rules engine (rules_evaluate with ruleSet \"{item.RuleSet}\", then ruleSet \"guidelines\")" +
                   $"{(extra.Count > 0 ? $" and read {string.Join(" and ", extra)}" : "")}. Recommend the action (the \"action\" format), with \"outcome\" set to exactly one of: {Options(item)}. " +
                   $"List the exact tool calls the desk will make if Sophie approves, chosen from: {string.Join("; ", calls)}.{chief}";
        }

        var files = item.Documents.Select(d => sc.Document(d).FileName).ToList();
        var genetic = DeskTools.GeneticPages(sc).Select(g => g.DocumentId).ToHashSet();
        var screenFirst = item.Documents.Where(genetic.Contains).Select(d => sc.Document(d).FileName).ToList();
        var parts = new List<string>();
        if (screenFirst.Count > 0) parts.Add($"confirm the genetic screen (screen_genetic on {string.Join(" and ", screenFirst)})");
        parts.Add($"read the screened evidence (documents_read on {string.Join(", ", files)})");
        if (item.ReadsClaims) parts.Add("the claim summary (dataverse_query \"claims\")");
        if (sc.OtherPolicies.Any(o => o.DecisionCase is not null)) parts.Add("the other book's decision on the same life (dataverse_query \"other_policy\")");
        parts.Add($"run the rules engine (rules_evaluate ruleSet \"{item.RuleSet}\")");
        parts.Add($"look up the manual rule in both books (manual_lookup {string.Join(" and ", item.Rules.Select(r => $"\"{r}\""))})");
        parts.Add($"search similar past decisions (dataverse_searchDecisions \"{topic}\")");
        parts.Add("record your recommendation (dataverse_create, table \"ai_recommendation\")");
        var chiefJ = item.Options.Where(o => o.Authority == People.Helen.Level).Select(o => $"\"{o.Outcome}\"").ToList();
        return $"Decision item {n}: {item.Title} — {item.Basis}. {char.ToUpperInvariant(parts[0][0])}{parts[0][1..]}, {string.Join(", ", parts.Skip(1))}. " +
               $"Use the \"evidence chain\" format: evidence → findings → manual rule → suggested outcome, and what would change the answer. Set \"outcome\" to exactly one of: {Options(item)}." +
               (chiefJ.Count > 0 ? $" {string.Join(" and ", chiefJ)} would need the {People.Helen.Role}'s co-signature." : "");
    }

    /// <summary>The prompt sent to the Foundry agent. Reviewer feedback, when a person returned the last result, goes in too.</summary>
    public static string Build(string task, DeskRun run, DeskState s, DeskTools tools, bool mcpConnected, string? feedback = null)
    {
        var sc = s.Sc;
        var sb = new StringBuilder();
        if (IsRulesTask(task))
            sb.AppendLine($"Caldova Group rules studio — financial underwriting guideline FIN-NV (Northvale Life). You work under {People.Grace.Name}'s permissions ({DeskTools.GraceRole}).");
        else
            sb.AppendLine($"Caldova Group underwriting desk — case {sc.CaseNumber}: a Northvale Life {sc.RequestType} for {sc.Person.Name}, received {DeskFmt.Date(sc.Received)} " +
                          $"from {sc.Adviser.Name} ({sc.Adviser.Practice}). You work under {People.Sophie.Name}'s permissions ({DeskTools.SophieRole}).");
        sb.AppendLine($"Your run id is {run.Id}. Pass runId=\"{run.Id}\" and caseNumber=\"{sc.CaseNumber}\" on every tool call so the desk can show your work.");
        sb.AppendLine();
        sb.AppendLine("Task: " + TaskText(s, task));
        if (!string.IsNullOrWhiteSpace(feedback))
        {
            sb.AppendLine();
            sb.AppendLine($"A person returned your previous result with this feedback — {feedback.Trim()}");
            sb.AppendLine("Address it in this result, and keep what was right. The guardrails still apply: quote only the rules engine's and the records' figures, and cite only screened pages.");
        }

        if (!mcpConnected)
        {
            sb.AppendLine();
            sb.AppendLine("MCP isn't connected in this environment, so the desk ran your tools for you. Their results, in order:");
            var ctx = ToolCtx.Agent(run.AgentKey, run.Id, "prefetch");
            foreach (var (label, call) in ToolPlan(s, task))
            {
                object result;
                try { result = call(tools, ctx); }
                catch (Exception ex) { result = new { error = ex.Message }; }
                sb.AppendLine($"### {label}");
                sb.AppendLine("```json");
                sb.AppendLine(JsonSerializer.Serialize(result, Json));
                sb.AppendLine("```");
            }
        }

        sb.AppendLine();
        sb.AppendLine(task is "letter" or "close"
            ? "Return the letter in Markdown, then one line: Sources: <titles>."
            : "Return only the JSON object described in your instructions for this task, in one ```json fence.");
        return sb.ToString();
    }
}
