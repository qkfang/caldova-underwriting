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
