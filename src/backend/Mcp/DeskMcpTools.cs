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
/// the rules studio. Every call works on one scenario's case (found by the
/// <c>runId</c> in the agent's prompt, or its <c>caseNumber</c>), is
/// security-trimmed to the case's underwriter (or the rules owner), logged, and
/// shown on the desk's screens against the agent run.
/// </summary>
[McpServerToolType]
public class DeskMcpTools
{
    private readonly DeskTools _tools;
    private readonly DeskHub _hub;

    public DeskMcpTools(DeskTools tools, DeskHub hub)
    {
        _tools = tools;
        _hub = hub;
    }

    private const string RunIdHelp = "Your run id from the prompt (e.g. R-4201), so the desk can show this call against your work";
    private const string CaseHelp = "The case number from the prompt (e.g. UW-2026-10301)";

    private static string J(object o) => JsonSerializer.Serialize(o, UnderwritingMcpTools.JsonOpts);

    private DeskState S(string? runId, string? caseNumber) => _hub.ForCall(runId, caseNumber);

    [McpServerTool(Name = "dataverse_search"),
     Description("Search both books (Northvale Life and Caldova Life) for every record connected to a person: policies in either book, applications, group cover, claims, advisers, employers, related people and possible matches (same name, maybe not the same person). Results follow the underwriter's security role — a restricted record shows that it exists, not what's in it.")]
    public string Search(
        [Description("Who or what to search for: the life insured's name, or a policy or application number")] string query,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.Search(S(runId, caseNumber), query, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "dataverse_query"),
     Description("Read rows from a desk table for the case: uw_case (the request, its lines and documents), uw_request_item (with each item's outcomes), policy, other_policy (the life's policies in the other book, with their underwriting decisions), application, group_cover, claims (summary only — the medical file is restricted), disclosure, decision, ai_recommendation, note, task, treaty or contact.")]
    public string Query(
        [Description("Table name, e.g. 'uw_case', 'application', 'claims', 'other_policy'")] string table,
        [Description("Optional filter, e.g. 'same life'")] string? filter = null,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.Query(S(runId, caseNumber), table, filter, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "dataverse_create"),
     Description("Create a row. Agents may create 'uw_request_item' rows (intake: n matching the request lines, with title, kind 'contractual' or 'judgement', and basis) and 'ai_recommendation' rows (your recommendation's record id). Notes to other records, tasks and status changes happen only when a person approves.")]
    public string Create(
        [Description("'uw_request_item' or 'ai_recommendation'")] string table,
        [Description("Item number (uw_request_item)")] int? n = null,
        [Description("Item title (uw_request_item)")] string? title = null,
        [Description("'contractual' or 'judgement' (uw_request_item)")] string? kind = null,
        [Description("What the decision rests on (uw_request_item)")] string? basis = null,
        [Description("One-line summary (ai_recommendation)")] string? summary = null,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.Create(S(runId, caseNumber), table, n, title, kind, basis, summary, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "dataverse_searchDecisions"),
     Description("Search past underwriting decisions across both books for comparable cases (e.g. 'lumbar exclusion review', 'build loading review', 'smoker status review', 'treated blood pressure terms', 'diving exclusion review', 'aviation exclusion review', 'mental health exclusion review', 'diabetes loading review', 'occupation class change'): how many, how they went, and each one's summary.")]
    public string SearchDecisions(
        [Description("What kind of decision, e.g. 'lumbar exclusion review'")] string topic,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.SearchDecisions(S(runId, caseNumber), topic, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "documents_list"),
     Description("List the documents on the case with their pages, source and genetic-screen status (no content).")]
    public string ListDocuments(
        [Description(CaseHelp)] string? caseNumber = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.ListDocuments(S(runId, caseNumber), caseNumber, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "documents_read"),
     Description("Read a document's screened working copy, page by page (refused until the genetic screen has run). Withheld passages show as [Passage withheld]. Each document says how to cite it, e.g. 'GP p.1'.")]
    public string ReadDocument(
        [Description("Document id or file name from documents_list, e.g. 'DOC-GP' or 'gp-report.pdf'")] string documentId,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.ReadDocument(S(runId, caseNumber), documentId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "screen_genetic"),
     Description("Screen a document for predictive genetic test content before anyone reads it. Removes such passages from the working copy, logs the redaction and keeps the original in the secured store. Returns only what was withheld (page and category), never the content.")]
    public string ScreenGenetic(
        [Description("Document id or file name from documents_list")] string documentId,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.ScreenGenetic(S(runId, caseNumber), documentId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "manual_lookup"),
     Description("Look up a rule in either book's underwriting manual or the policy terms, e.g. 'NV-2012 · MSK-07', 'CL-2023 · MSK-04', 'BUILD-NV-02', 'NV-2012 · SMK-03', 'NV-2012 · CVS-03', 'NV-2012 · PUR-04', 'NV-2012 · PUR-07', 'NV-2012 · MH-04', 'NV-2012 · END-02', 'NV-2012 · OCC-03', 'GIO-05', 'REIN-03', 'ALT-04', 'FIN-NV-03', 'EXP-01', 'TRT-NV-2012'.")]
    public string LookupRule(
        [Description("Rule id")] string ruleId,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.LookupRule(S(runId, caseNumber), ruleId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_evaluate"),
     Description("Run the rules engine (rules as versioned data) on the case. ruleSet 'NV-GIO-2012' evaluates the guaranteed insurability option, 'NV-REIN' reinstatement of a lapsed policy and 'NV-ALT' reducing or cancelling cover (all contractual); 'guidelines' evaluates total life cover across both books (EXP-01), the Northvale financial guideline (FIN-NV-03) and the treaty (TRT-NV-2012); 'MSK', 'BUILD', 'SMK', 'CVS', 'PUR', 'MH', 'END' and 'OCC' evaluate the back, build, smoker-status, blood-pressure, pursuits (diving and private flying), mental health, diabetes and occupation-class rules in both books' manuals. The engine produces every figure — quote them, never calculate your own.")]
    public string Evaluate(
        [Description("'NV-GIO-2012', 'NV-REIN', 'NV-ALT', 'guidelines', 'MSK', 'BUILD', 'SMK', 'CVS', 'PUR', 'MH', 'END' or 'OCC'")] string ruleSet,
        [Description("What-if: count pending applications (default true)")] bool? countPending = null,
        [Description("What-if: count group cover at 50% (default false)")] bool? groupAt50 = null,
        [Description("What-if: the increase requested in dollars (default: the amount on the request)")] decimal? increase = null,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.Evaluate(S(runId, caseNumber), ruleSet, countPending, groupAt50, increase, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_getRuleSet"),
     Description("Read a rule set's versions as stored in the Rule Version table: for 'FIN-NV' the live version, the draft and Caldova Life's FIN-CL for comparison; otherwise the rule set's rules.")]
    public string GetRuleSet(
        [Description("Rule set id, e.g. 'FIN-NV', 'NV-GIO-2012', 'NV-REIN', 'NV-ALT', 'MSK', 'MH'")] string ruleSetId,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.GetRuleSet(S(runId, null), ruleSetId, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_runTests"),
     Description("Run the stored test cases for the draft financial guideline (existing cases plus edge cases suggested by AI and reviewed by the rules owner) and report passes and failures.")]
    public string RunTests([Description(RunIdHelp)] string? runId = null) =>
        J(_tools.RunTests(S(runId, null), ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "rules_simulate"),
     Description("Simulate the draft against live data: re-run the last 12 months' decisions and every open Northvale case, and list the open cases whose result would change.")]
    public string Simulate([Description(RunIdHelp)] string? runId = null) =>
        J(_tools.Simulate(S(runId, null), ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "admin_getPolicy"),
     Description("Read the policy from the Northvale policy admin system: status, benefits, sums insured, terms (loadings, exclusions, rates), the insurability option and any lapse.")]
    public string GetPolicy(
        [Description("Policy number from the prompt or the case")] string? policyNumber = null,
        [Description(RunIdHelp)] string? runId = null,
        [Description(CaseHelp)] string? caseNumber = null) =>
        J(_tools.GetPolicy(S(runId, caseNumber), policyNumber, ToolCtx.Mcp(runId)));

    [McpServerTool(Name = "admin_sendVariation"),
     Description("Send the case's variation to the Northvale policy admin system and store the disclosure answers as data. Refused unless a person with the authority has decided every item.")]
    public string SendVariation(
        [Description(CaseHelp)] string? caseNumber = null,
        [Description(RunIdHelp)] string? runId = null) =>
        J(_tools.SendVariation(S(runId, caseNumber), caseNumber, ToolCtx.Mcp(runId)));
}
