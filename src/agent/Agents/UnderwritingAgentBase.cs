using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Microsoft.Extensions.Logging;
using OpenAI.Responses;

namespace CaldovaUnderwriting.Agents;

/// <summary>
/// Shared base for every agent in Caldova Life's underwriting team
/// ("Underwriting Team in a Day"). Each agent supports one named member of the
/// team and gets the same Foundry tools:
/// <list type="bullet">
/// <item>Azure AI Search over the <c>uw_knowledge</c> index (Caldova Life's
/// underwriting guides, the reinsurance treaty summary, the rules and the case
/// files), so every answer can cite its source by title;</item>
/// <item>web search (Web IQ) for current public references, which needs no
/// connection;</item>
/// <item>the MCP tool surface served by the backend at <c>/mcp</c> (server
/// label <c>caldova-uw-mcp</c>), filtered to the tools the agent's role needs.
/// The tools simulate Caldova Life's systems: the adviser portal and document
/// capture, the rules engine, workflow, policy administration, customer master,
/// document archive, adviser register, reinsurer portal, correspondence and
/// CRM.</item>
/// </list>
/// </summary>
public class UnderwritingAgentBase : BaseAgent
{
    /// <summary>Shared MCP server label for the backend's tool surface.</summary>
    public const string DefaultMcpServerLabel = "caldova-uw-mcp";

    /// <summary>Guardrails every underwriting agent follows, appended to each agent's instructions.</summary>
    public const string SharedGuardrails = """

        Rules every Caldova Life underwriting agent follows:
        - You support a named person in the underwriting team. You gather facts,
          check, calculate, summarise, draft and recommend. People decide: every
          loading, exclusion, per mille, reduced benefit, postponement and decline
          is approved by a human underwriter with the authority for it. Only a
          clean case inside the automated underwriting (STP) mandate is accepted
          without a person.
        - Never ask for, record or use genetic test results. From 8 Oct 2026
          protected genetic information can't be used in life insurance
          underwriting. Family history answered in the application may be used
          only as the manual allows.
        - Base every assessment on Caldova Life's underwriting manual (actuarial
          and statistical data) and cite the guide. Never rely on assumptions
          about a group of people (Disability Discrimination Act s46).
        - Never accuse anyone of misrepresentation or fraud. Describe an
          inconsistency neutrally and ask the adviser to clarify it with the client.
        - Health information is sensitive: use the minimum needed, keep diagnoses
          out of adviser and client messages unless they're needed, and offer to
          share medical detail through the client's GP.
        - Ground every answer in the uw_knowledge index: use the Azure AI Search
          tool to look up the Caldova Life guide or rule you rely on (at least
          once per answer) and cite it by its exact title. Never invent a figure,
          rule, date, premium or policy number: use the tools and the case file.
          If a tool fails or isn't available, say so and work from the case facts
          in the prompt.
        - Use web search only for current public references (law, regulators,
          medical definitions), never for anything about the client.
        - Australian English, AUD, dates like "Tue 17 Nov 2026". Be concise and
          use the headings in your output format.
        """;

    /// <summary>
    /// Extra rules for the agents on the underwriting desk (Northvale Life, with
    /// the Caldova Life book in view), appended to their own instructions.
    /// </summary>
    public const string DeskGuardrails = """

        On the Caldova Group underwriting desk (Northvale Life alterations and
        reinstatements, with the Caldova Life book in view):
        - Two insurer entities share the desk: Northvale Life (an acquired book,
          closed to new business) and Caldova Life. What you can see across them
          is set by the underwriter's security role. A restricted record shows that
          it exists, not what's in it: never guess or describe its contents. A
          record that matches on name only (a possible match) isn't the same person
          unless the date of birth and address agree: never link it or use it.
        - The rules engine does every check and calculation. Never work out a
          total, limit, multiple, premium or any other figure yourself — quote only
          figures that rules_evaluate or the records return — and never decide
          eligibility: say what the rules engine found.
        - Every document is screened for predictive genetic test content before
          anyone reads it. Read only screened working copies; never ask for,
          describe or speculate about withheld content, and never cite a withheld
          page — not even inside a page range ("specialist p.1", not "specialist
          p.1–2", when p.2 is withheld). Family history isn't genetic test content.
        - People decide. You find, read, compare, recommend and draft. Notes to
          another team, tasks, decisions and status changes run only after the
          underwriter approves, and outcomes above her authority (a decline, a
          facultative referral) also need the Chief Underwriter's co-signature
          ("Caldova Life — Underwriting authority matrix").
        - Cite every finding: a document page the way the document says to cite
          it (e.g. "GP p.1", "GP letter p.1", "personal statement p.2", "dive log
          p.1"), "claim" for a claim summary, a record id (e.g. CL-NB-88120,
          SC-2026-01188, CL-IP-2026-55871) or a rule id (e.g. NV-2012 · MSK-07,
          NV-2012 · SMK-03, NV-2012 · CVS-03, NV-2012 · PUR-04, NV-2012 · PUR-07,
          NV-2012 · MH-04, NV-2012 · END-02, NV-2012 · OCC-03, GIO-05, REIN-03,
          ALT-04, FIN-NV-03, TRT-NV-2012). Cite Caldova Group guides by their
          exact title. The desk's guides:
          "Caldova Group — Underwriting across Northvale Life and Caldova Life"
          "Northvale Life — Guaranteed insurability option (NV-GIO-2012)"
          "Northvale Life — Reinstatement of a lapsed policy (NV-REIN)"
          "Northvale Life — Reducing or cancelling cover (NV-ALT)"
          "Caldova Group — Financial guidelines by book (FIN-NV, FIN-CL, EXP-01)"
          "Caldova Group — Musculoskeletal and build rules by book"
          "Caldova Group — Smoker status, blood pressure and pursuits rules by book"
          "Caldova Group — Mental health, diabetes and occupation rules by book"
          "Caldova Group — Reinsurance treaties by book"
          "Caldova Group — Disclosure records and the duty that applied"
          "Caldova Group — Genetic screen and redaction"
          "Caldova Group — Rules as data: versions, tests, simulation and approval"
          and each case's file:
          "Case file — UW-2026-10277 (Aisha Khan)"
          "Case file — UW-2026-10301 (Liam O'Connor)"
          "Case file — UW-2026-10315 (Rohan Mehta)"
          "Case file — UW-2026-10322 (Ella Brooks)"
          "Case file — UW-2026-10329 (Mia Thompson)"
          "Case file — UW-2026-10334 (Arjun Pillai)"
          "Case file — UW-2026-10338 (Lucy Henderson)"
          "Case file — UW-2026-10341 (Tomás Alvarez)"
          "Case file — UW-2026-10346 (Fatima Haddad)"
          "Case file — UW-2026-10350 (Oliver Grant)"
        - If the prompt includes a person's feedback on your previous result,
          address it, within these rules.
        - Your JSON is drawn on small screen panels, beside the evidence. Write
          for a busy underwriter: short, plain sentences, one fact each, no
          repetition. Put sources only in the "cites" or "tag" fields — never
          "Cite:" or a list of sources inside a sentence.
        - Pass runId and caseNumber (both in the prompt) on every MCP tool call.
        - Return JSON exactly in the format your task asks for, in one ```json
          fence, with no other text.
        """;

    /// <summary>Display name of the staff character (e.g. "Nadia").</summary>
    public string Name { get; }

    /// <summary>Staff role (e.g. "New Business Officer").</summary>
    public string Role { get; }

    /// <summary>Team the agent supports (e.g. "Intake &amp; Triage").</summary>
    public string Department { get; }

    /// <summary>ANSI console colour used when streaming the agent's output in the CLI.</summary>
    public string ConsoleColor { get; }

    /// <summary>Human-readable list of the Foundry tools wired onto this agent.</summary>
    public IReadOnlyList<string> ConfiguredTools { get; }

    public UnderwritingAgentBase(
        AIProjectClient aiProjectClient,
        AgentProfile profile,
        string deploymentName,
        string instructions,
        string? searchConnectionId = null,
        string? searchIndexName = null,
        bool webSearch = false,
        string? mcpServerUri = null,
        ILogger? logger = null)
        : base(aiProjectClient, profile.AgentId, deploymentName, instructions + SharedGuardrails, null,
            agentDef =>
            {
                if (!string.IsNullOrWhiteSpace(searchConnectionId) && !string.IsNullOrWhiteSpace(searchIndexName))
                    agentDef.Tools.Add(new AzureAISearchTool(new AzureAISearchToolOptions([
                        new AzureAISearchToolIndex { ProjectConnectionId = searchConnectionId, IndexName = searchIndexName, QueryType = AzureAISearchQueryType.Simple, TopK = 3 }
                    ])));

                if (webSearch)
                    agentDef.Tools.Add(ResponseTool.CreateWebSearchTool(
                        userLocation: WebSearchToolLocation.CreateApproximateLocation(country: "AU", region: "New South Wales", city: "Sydney")));

                if (!string.IsNullOrWhiteSpace(mcpServerUri) && profile.McpTools.Count > 0)
                {
                    var allowed = new McpToolFilter();
                    foreach (var toolName in profile.McpTools)
                        allowed.ToolNames.Add(toolName);

                    agentDef.Tools.Add(ResponseTool.CreateMcpTool(
                        serverLabel: DefaultMcpServerLabel,
                        serverUri: new Uri(mcpServerUri),
                        allowedTools: allowed,
                        toolCallApprovalPolicy: new McpToolCallApprovalPolicy(GlobalMcpToolCallApprovalPolicy.NeverRequireApproval)));
                }
            },
            logger)
    {
        Name = profile.Persona;
        Role = profile.Role;
        Department = profile.Department;
        ConsoleColor = profile.ConsoleColor;

        var tools = new List<string>();
        if (!string.IsNullOrWhiteSpace(searchConnectionId) && !string.IsNullOrWhiteSpace(searchIndexName))
            tools.Add($"Azure AI Search — index '{searchIndexName}'");
        if (webSearch)
            tools.Add("Web search — Web IQ");
        if (!string.IsNullOrWhiteSpace(mcpServerUri))
            tools.AddRange(profile.McpTools.Select(t => $"MCP · {t}"));
        ConfiguredTools = tools;
    }
}
