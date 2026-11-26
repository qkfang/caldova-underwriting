using CaldovaUnderwriting.Agents;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Api;

/// <summary>
/// Read-only agent metadata for the "Agent Prompt &amp; Tools" tab: the system
/// instructions each agent is published with and the tools it has in this
/// environment. Works without Foundry (the instructions are constants).
/// </summary>
public static class AgentMetadataApi
{
    public const string SearchToolDescription =
        "Azure AI Search — uw_knowledge: Caldova Life's underwriting guides, the Southern Cross Re treaty summary, the rules and the case files";

    public const string WebSearchToolDescription =
        "Web search — Web IQ: current public references (law, regulators, medical definitions), never client details";

    public static void MapAgentMetadataEndpoints(this WebApplication app, UnderwritingAgentOptions options)
    {
        app.MapGet("/agents/{key}/metadata", (string key) =>
        {
            var p = AgentProfiles.Find(key);
            if (p is null) return Results.NotFound(new { error = $"Unknown agent '{key}'." });

            var mcpTools = p.McpTools.Select(t => $"MCP · {t}").ToArray();
            var defaultTools = new[] { SearchToolDescription, WebSearchToolDescription }.Concat(mcpTools).ToArray();
            var configured = new List<string>();
            if (!string.IsNullOrWhiteSpace(options.SearchConnectionId) && !string.IsNullOrWhiteSpace(options.SearchIndexName))
                configured.Add($"Azure AI Search — index '{options.SearchIndexName}'");
            if (options.WebSearchEnabled) configured.Add("Web search — Web IQ");
            if (options.McpConfigured) configured.AddRange(mcpTools);

            return Results.Ok(new
            {
                roleId = p.Key,
                name = p.Persona,
                role = p.Role,
                department = p.Department,
                agentId = p.AgentId,
                agentName = p.Name,
                modelDeployment = options.ModelDeploymentName ?? string.Empty,
                instructions = UnderwritingAgents.InstructionsFor(p.Key),
                defaultTools,
                configuredTools = options.IsConfigured ? configured : [],
                mcpTools = p.McpTools,
                mcpConfigured = options.McpConfigured,
                isConfigured = options.IsConfigured,
            });
        });
    }
}
