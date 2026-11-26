using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using CaldovaUnderwriting.App.Desk;

namespace CaldovaUnderwriting.App.Mcp;

/// <summary>
/// The underwriting desk's MCP tools, on the same server as the workbench's
/// (label <c>caldova-uw-mcp</c>, at <c>/mcp</c>). They stand in for the Dataverse
/// MCP server and the custom MCP servers a headless CRM would use: the rules
/// engine, the document store and genetic screen, the policy admin system and
/// the rules studio. Every call is security-trimmed to the case's underwriter
/// (or the rules owner), logged, and shown on the desk's screens against the
/// agent run named by <c>runId</c>.
/// </summary>
[McpServerToolType]
public class DeskMcpTools
{
    private readonly DeskTools _tools;

    public DeskMcpTools(DeskTools tools) => _tools = tools;

    private const string RunIdHelp = "Your run id from the prompt (e.g. R-4201), so the desk can show this call against your work";

    private static string J(object o) => JsonSerializer.Serialize(o, UnderwritingMcpTools.JsonOpts);

    [McpServerTool(Name = "dataverse_search"),
     Description("Search both books (Northvale Life and Caldova Life) for every record connected to a person: policies, applications, group cover, claims, advisers, employers and related people. Results follow the underwriter's security role — a restricted record shows that it exists, not what's in it.")]
    public string Search(
        [Description("Who or what to search for, e.g. 'Aisha Khan' or a policy or application number")] string query,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.Search(query, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "dataverse_query"),
     Description("Read rows from a desk table for case UW-2026-10277: uw_case (the request, its lines and documents), uw_request_item, policy, application, group_cover, claims (summary only — the medical file is restricted), disclosure, decision, ai_recommendation, note, treaty or contact.")]
    public string Query(
        [Description("Table name, e.g. 'uw_case', 'application', 'claims'")] string table,
        [Description("Optional filter, e.g. 'same life'")] string? filter = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.Query(table, filter, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "dataverse_create"),
     Description("Create a row. Agents may create 'uw_request_item' rows (intake: n 1–3 matching the request lines, with title, kind 'contractual' or 'judgement', and basis) and 'ai_recommendation' rows (your recommendation's record id). Notes to other cases and status changes happen only when the underwriter approves.")]
    public string Create(
        [Description("'uw_request_item' or 'ai_recommendation'")] string table,
        [Description("Item number (uw_request_item)")] int? n = null,
        [Description("Item title (uw_request_item)")] string? title = null,
        [Description("'contractual' or 'judgement' (uw_request_item)")] string? kind = null,
        [Description("What the decision rests on (uw_request_item)")] string? basis = null,
        [Description("One-line summary (ai_recommendation)")] string? summary = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.Create(table, n, title, kind, basis, summary, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "dataverse_searchDecisions"),
     Description("Search past underwriting decisions across both books for comparable cases (e.g. 'lumbar exclusion review' or 'build loading review'): how many, how they went, and each one's summary.")]
    public string SearchDecisions(
        [Description("What kind of decision, e.g. 'lumbar exclusion review'")] string topic,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.SearchDecisions(topic, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "documents_list"),
     Description("List the documents on the case with their pages, source and genetic-screen status (no content).")]
    public string ListDocuments(
        [Description("Case number, e.g. UW-2026-10277")] string? caseNumber = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.ListDocuments(caseNumber, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "documents_read"),
     Description("Read a document's screened working copy, page by page (refused until the genetic screen has run). Withheld passages show as [Passage withheld]. Cite pages as 'GP p.1', 'physio p.1', 'specialist p.1'.")]
    public string ReadDocument(
        [Description("Document id or file name, e.g. 'gp-report.pdf', 'physio-discharge-2019.pdf', 'specialist.pdf'")] string documentId,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.ReadDocument(documentId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "screen_genetic"),
     Description("Screen a document for predictive genetic test content before anyone reads it. Removes such passages from the working copy, logs the redaction and keeps the original in the secured store. Returns only what was withheld (page and category), never the content.")]
    public string ScreenGenetic(
        [Description("Document id or file name, e.g. 'specialist.pdf'")] string documentId,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.ScreenGenetic(documentId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "manual_lookup"),
     Description("Look up a rule in either book's underwriting manual or the policy terms, e.g. 'NV-2012 · MSK-07', 'CL-2023 · MSK-04', 'BUILD-NV-02', 'CL-2023 · BUILD-01', 'GIO-01', 'FIN-NV-03', 'EXP-01', 'TRT-NV-2012'.")]
    public string LookupRule(
        [Description("Rule id")] string ruleId,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.LookupRule(ruleId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_evaluate"),
     Description("Run the rules engine (rules as versioned data) on case UW-2026-10277. ruleSet 'NV-GIO-2012' evaluates the guaranteed insurability option (contractual); 'guidelines' evaluates total life cover across both books (EXP-01), the Northvale financial guideline (FIN-NV-03) and the treaty (TRT-NV-2012); 'MSK' and 'BUILD' evaluate the back and build rules. The engine produces every figure — quote them, never calculate your own.")]
    public string Evaluate(
        [Description("'NV-GIO-2012', 'guidelines', 'MSK' or 'BUILD'")] string ruleSet,
        [Description("What-if: count the pending Caldova Life application (default true)")] bool? countPending = null,
        [Description("What-if: count group cover at 50% (default false)")] bool? groupAt50 = null,
        [Description("What-if: increase requested in dollars (default 500000)")] decimal? increase = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.Evaluate(ruleSet, countPending, groupAt50, increase, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_getRuleSet"),
     Description("Read a rule set's versions as stored in the Rule Version table: for 'FIN-NV' the live version, the draft and Caldova Life's FIN-CL for comparison; otherwise the rule set's rules.")]
    public string GetRuleSet(
        [Description("Rule set id, e.g. 'FIN-NV', 'NV-GIO-2012', 'MSK'")] string ruleSetId,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.GetRuleSet(ruleSetId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_runTests"),
     Description("Run the stored test cases for the draft financial guideline (existing cases plus edge cases suggested by AI and reviewed by the rules owner) and report passes and failures.")]
    public string RunTests([Description(RunIdHelp)] string? runId = null) =>
        J(_tools.RunTests(ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_simulate"),
     Description("Simulate the draft against live data: re-run the last 12 months' decisions and every open Northvale case, and list the open cases whose result would change.")]
    public string Simulate([Description(RunIdHelp)] string? runId = null) =>
        J(_tools.Simulate(ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "admin_getPolicy"),
     Description("Read the policy from the Northvale policy admin system: benefits, sums insured, terms (loadings, exclusions) and the insurability option.")]
    public string GetPolicy(
        [Description("Policy number, e.g. NV-LT-2012-118843")] string? policyNumber = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.GetPolicy(policyNumber, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "admin_sendVariation"),
     Description("Send the variation for case UW-2026-10277 to the Northvale policy admin system and store the disclosure answers as data. Refused unless a person has decided every item.")]
    public string SendVariation(
        [Description("Case number, e.g. UW-2026-10277")] string? caseNumber = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.SendVariation(caseNumber, ToolCtx.Mcp(runId)));
}
