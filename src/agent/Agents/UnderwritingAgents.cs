using Azure.AI.Projects;
using Microsoft.Extensions.Logging;

namespace CaldovaUnderwriting.Agents;

/// <summary>
/// Settings needed to publish and run the underwriting agents. Read from
/// <c>appsettings.json</c> or environment variables by the CLI and the backend.
/// </summary>
public record UnderwritingAgentSettings(
    string DeploymentName,
    string? SearchConnectionId,
    string? SearchIndexName,
    bool WebSearch,
    string? McpServerUri);

/// <summary>
/// Creates (and so publishes, as a Foundry agent version) any of the
/// underwriting agents by key — the team's nine (<c>intake</c>, <c>evidence</c>,
/// <c>medical</c>, <c>financial</c>, <c>reinsurance</c>, <c>decision</c>,
/// <c>issue</c>, <c>quality</c>, <c>team-leader</c>) and the underwriting desk's
/// five (<c>link</c>, <c>screen</c>, <c>reasoning</c>, <c>similar</c>,
/// <c>rules</c>). Foundry agent names (e.g. <c>uw-intake-agent</c>) are
/// accepted as aliases.
/// </summary>
public static class UnderwritingAgents
{
    public static UnderwritingAgentBase Create(
        AIProjectClient client, string keyOrAgentId, UnderwritingAgentSettings s, ILoggerFactory? loggerFactory = null)
    {
        var profile = AgentProfiles.Find(keyOrAgentId)
            ?? throw new ArgumentException($"Unknown underwriting agent '{keyOrAgentId}'.", nameof(keyOrAgentId));
        var logger = loggerFactory?.CreateLogger(profile.AgentId);
        var (d, c, i, w, m) = (s.DeploymentName, s.SearchConnectionId, s.SearchIndexName, s.WebSearch, s.McpServerUri);

        return profile.Key switch
        {
            "intake" => new IntakeAgent(client, d, c, i, w, m, logger),
            "evidence" => new EvidenceAgent(client, d, c, i, w, m, logger),
            "medical" => new MedicalUnderwritingAgent(client, d, c, i, w, m, logger),
            "financial" => new FinancialUnderwritingAgent(client, d, c, i, w, m, logger),
            "reinsurance" => new ReinsuranceAgent(client, d, c, i, w, m, logger),
            "decision" => new DecisionAgent(client, d, c, i, w, m, logger),
            "issue" => new PolicyIssueAgent(client, d, c, i, w, m, logger),
            "quality" => new QualityAgent(client, d, c, i, w, m, logger),
            "team-leader" => new TeamLeaderAgent(client, d, c, i, w, m, logger),
            "link" => new LinkFindingAgent(client, d, c, i, w, m, logger),
            "screen" => new GeneticScreenAgent(client, d, c, i, w, m, logger),
            "reasoning" => new EvidenceReasoningAgent(client, d, c, i, w, m, logger),
            "similar" => new SimilarDecisionsAgent(client, d, c, i, w, m, logger),
            "rules" => new RulesAssistantAgent(client, d, c, i, w, m, logger),
            _ => throw new ArgumentException($"Unknown underwriting agent '{keyOrAgentId}'.", nameof(keyOrAgentId)),
        };
    }

    /// <summary>The system instructions an agent is published with (its own instructions plus the shared guardrails).</summary>
    public static string InstructionsFor(string key) => (AgentProfiles.Find(key)?.Key switch
    {
        "intake" => IntakeAgent.Instructions,
        "evidence" => EvidenceAgent.Instructions,
        "medical" => MedicalUnderwritingAgent.Instructions,
        "financial" => FinancialUnderwritingAgent.Instructions,
        "reinsurance" => ReinsuranceAgent.Instructions,
        "decision" => DecisionAgent.Instructions,
        "issue" => PolicyIssueAgent.Instructions,
        "quality" => QualityAgent.Instructions,
        "team-leader" => TeamLeaderAgent.Instructions,
        "link" => LinkFindingAgent.Instructions,
        "screen" => GeneticScreenAgent.Instructions,
        "reasoning" => EvidenceReasoningAgent.Instructions,
        "similar" => SimilarDecisionsAgent.Instructions,
        "rules" => RulesAssistantAgent.Instructions,
        _ => string.Empty,
    }) + UnderwritingAgentBase.SharedGuardrails;
}
