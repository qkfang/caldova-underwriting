using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CaldovaUnderwriting.App.Desk;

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

    /// <summary>The tool calls a task makes, in order. Offline replays use them; so does the prompt prefetch when MCP isn't connected.</summary>
    public static IReadOnlyList<(string Label, Func<DeskTools, ToolCtx, object> Call)> ToolPlan(string task) => task switch
    {
        "screen" =>
        [
            ("documents_list", (t, c) => t.ListDocuments(DeskSeed.CaseNumber, c)),
            .. DeskSeed.Documents.Select(d => ($"screen_genetic {d.FileName}", (Func<DeskTools, ToolCtx, object>)((t, c) => t.ScreenGenetic(d.Id, c)))),
        ],
        "intake" =>
        [
            ("dataverse_query uw_case", (t, c) => t.Query("uw_case", null, c)),
            ("documents_list", (t, c) => t.ListDocuments(DeskSeed.CaseNumber, c)),
            .. DeskSeed.RequestLines.Select(l => ($"dataverse_create item {l.N}", (Func<DeskTools, ToolCtx, object>)((t, c) => t.Create("uw_request_item", l.N, l.Title, l.Kind, l.Basis, null, c)))),
        ],
        "link" =>
        [
            ("dataverse_search", (t, c) => t.Search("Aisha Khan", c)),
            ("dataverse_query application", (t, c) => t.Query("application", "same life", c)),
            ("dataverse_query group_cover", (t, c) => t.Query("group_cover", "same life", c)),
            ("dataverse_query claims", (t, c) => t.Query("claims", "same life", c)),
            ("rules_evaluate guidelines", (t, c) => t.Evaluate("guidelines", null, null, null, c)),
            ("documents_list", (t, c) => t.ListDocuments(DeskSeed.CaseNumber, c)),
        ],
        "item1" =>
        [
            ("rules_evaluate GIO", (t, c) => t.Evaluate(DeskRules.GioSet, null, null, null, c)),
            ("rules_evaluate guidelines", (t, c) => t.Evaluate("guidelines", null, null, null, c)),
            ("dataverse_query application", (t, c) => t.Query("application", "linked", c)),
        ],
        "item2" =>
        [
            ("screen_genetic specialist.pdf", (t, c) => t.ScreenGenetic("DOC-SPEC", c)),
            ("documents_read gp-report.pdf", (t, c) => t.ReadDocument("DOC-GP", c)),
            ("documents_read physio-discharge-2019.pdf", (t, c) => t.ReadDocument("DOC-PHYSIO", c)),
            ("documents_read specialist.pdf", (t, c) => t.ReadDocument("DOC-SPEC", c)),
            ("dataverse_query claims", (t, c) => t.Query("claims", "same life", c)),
            ("manual_lookup MSK-07", (t, c) => t.LookupRule("NV-2012 · MSK-07", c)),
            ("manual_lookup MSK-04", (t, c) => t.LookupRule("CL-2023 · MSK-04", c)),
            ("dataverse_searchDecisions", (t, c) => t.SearchDecisions("lumbar exclusion review", c)),
            ("dataverse_create ai_recommendation", (t, c) => t.Create("ai_recommendation", null, null, null, null, "Remove lumbar spine exclusion", c)),
        ],
        "item3" =>
        [
            ("documents_read gp-report.pdf", (t, c) => t.ReadDocument("DOC-GP", c)),
            ("documents_read specialist.pdf", (t, c) => t.ReadDocument("DOC-SPEC", c)),
            ("rules_evaluate BUILD", (t, c) => t.Evaluate("BUILD", null, null, null, c)),
            ("manual_lookup BUILD-NV-02", (t, c) => t.LookupRule("BUILD-NV-02", c)),
            ("manual_lookup CL-2023 · BUILD-01", (t, c) => t.LookupRule("CL-2023 · BUILD-01", c)),
        ],
        "similar2" =>
        [
            ("dataverse_searchDecisions", (t, c) => t.SearchDecisions("lumbar exclusion review", c)),
            ("manual_lookup MSK-07", (t, c) => t.LookupRule("NV-2012 · MSK-07", c)),
        ],
        "letter" =>
        [
            ("dataverse_query decisions", (t, c) => t.Query("decision", null, c)),
            ("admin_getPolicy", (t, c) => t.GetPolicy(DeskSeed.PolicyNumber, c)),
        ],
        "close" =>
        [
            ("admin_sendVariation", (t, c) => t.SendVariation(DeskSeed.CaseNumber, c)),
            ("dataverse_query decisions", (t, c) => t.Query("decision", null, c)),
        ],
        "changenote" =>
        [
            ("rules_getRuleSet FIN-NV", (t, c) => t.GetRuleSet("FIN-NV", c)),
            ("rules_runTests", (t, c) => t.RunTests(c)),
            ("rules_simulate", (t, c) => t.Simulate(c)),
        ],
        _ => [],
    };

    public static string TaskText(string task, DeskState s) => task switch
    {
        "screen" =>
            "Screen every document on the case for genetic test content before anyone reads it. List the documents (documents_list) and run screen_genetic on each one. " +
            "Don't read any document. Report what was withheld.",
        "intake" =>
            "A request has just arrived. Read it (dataverse_query with table \"uw_case\"; documents_list) and split it into decision items, one per request line. " +
            "Create each item with dataverse_create (table \"uw_request_item\", with n, title, kind and basis). Mark each item contractual (a right the policy gives, decided by its conditions) " +
            "or judgement (an underwriting decision on evidence).",
        "link" =>
            "Find everything in both books connected to the life insured (dataverse_search; dataverse_query for \"application\", \"group_cover\" and \"claims\"), get the total life cover on her life " +
            "from the rules engine (rules_evaluate with ruleSet \"guidelines\") and check the documents' screening status (documents_list). Tell Sophie what she needs to know — what's linked, " +
            "why it matters and when it doesn't — and the suggested next step, and draft an exposure note for the linked application's underwriter.",
        "item1" =>
            $"Decision item 1: increase life cover +{DeskFmt.Money(DeskRules.GioCap)} under the guaranteed insurability option. Run the rules engine (rules_evaluate with ruleSet \"{DeskRules.GioSet}\", " +
            "then ruleSet \"guidelines\"). Recommend the action (the \"action\" format) and list the exact tool calls the desk will make if Sophie approves, chosen from: " +
            $"rules.evaluate({DeskRules.GioSet}, {DeskRules.GioVersion}); dataverse.create(note → {DeskSeed.ApplicationNumber}); dataverse.update(UW item 1 → approved).",
        "item2" =>
            "Decision item 2: remove the lumbar spine exclusion. Confirm the genetic screen (screen_genetic on specialist.pdf), read the screened evidence (documents_read on gp-report.pdf, " +
            "physio-discharge-2019.pdf and specialist.pdf), the claim summary (dataverse_query \"claims\"), look up the manual rule in both books (manual_lookup \"NV-2012 · MSK-07\" and \"CL-2023 · MSK-04\"), " +
            "search similar past decisions (dataverse_searchDecisions \"lumbar exclusion review\") and record your recommendation (dataverse_create, table \"ai_recommendation\"). " +
            "Use the \"evidence chain\" format: evidence → findings → manual rule → suggested outcome, and what would change the answer.",
        "item3" =>
            "Decision item 3: review the +50% build loading applied in 2012. Read the screened GP report and specialist letter (documents_read), run the rules engine (rules_evaluate ruleSet \"BUILD\"), " +
            "look up \"BUILD-NV-02\" and \"CL-2023 · BUILD-01\" (manual_lookup), and suggest an outcome with what would change it (the \"loading\" format).",
        "similar2" =>
            "Find comparable past decisions across both books for decision item 2, the lumbar spine exclusion review (dataverse_searchDecisions \"lumbar exclusion review\"), " +
            "and explain how such cases usually go and the outliers.",
        "letter" =>
            $"Every item on the case is decided. Draft the letter to the adviser, {DeskSeed.Moretti.Name} ({DeskSeed.Moretti.Practice}), explaining each decision in plain English " +
            "(dataverse_query \"decision\"; admin_getPolicy). Don't send anything, and don't state premiums.",
        "close" =>
            "Every item on the case is decided and Sophie has asked you to close it. Send the variation to the Northvale admin system with admin_sendVariation, then draft the letter to the adviser, " +
            $"{DeskSeed.Moretti.Name}, explaining each decision in plain English (dataverse_query \"decision\"). Don't state premiums.",
        "changenote" =>
            $"{DeskSeed.RulesOwner} ({DeskSeed.RulesOwnerRole}) has drafted version {s.Draft?.Version ?? "v3.1"} of the Northvale financial guideline FIN-NV to align ages 18–49 with Caldova Life. " +
            "Read it (rules_getRuleSet \"FIN-NV\"), run the tests (rules_runTests) and the impact simulation (rules_simulate), then draft the change note for compliance, a version for advisers, " +
            "and the edge cases you'd add to the tests.",
        _ => "Help with the case.",
    };

    public static string Build(string task, DeskRun run, DeskState s, DeskTools tools, bool mcpConnected)
    {
        var sb = new StringBuilder();
        if (IsRulesTask(task))
            sb.AppendLine($"Caldova Group rules studio — financial underwriting guideline FIN-NV (Northvale Life). You work under {DeskSeed.RulesOwner}'s permissions ({DeskTools.GraceRole}).");
        else
            sb.AppendLine($"Caldova Group underwriting desk — case {DeskSeed.CaseNumber}: a Northvale Life alteration request for {DeskSeed.Aisha.Name}, received {DeskFmt.Date(DeskSeed.Received)} " +
                          $"from {DeskSeed.Moretti.Name} ({DeskSeed.Moretti.Practice}). You work under {DeskSeed.Underwriter}'s permissions ({DeskTools.SophieRole}).");
        sb.AppendLine($"Your run id is {run.Id}. Pass runId=\"{run.Id}\" on every tool call so the desk can show your work.");
        sb.AppendLine();
        sb.AppendLine("Task: " + TaskText(task, s));

        if (!mcpConnected)
        {
            sb.AppendLine();
            sb.AppendLine("MCP isn't connected in this environment, so the desk ran your tools for you. Their results, in order:");
            var ctx = ToolCtx.Agent(run.AgentKey, run.Id, "prefetch");
            foreach (var (label, call) in ToolPlan(task))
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
