using Azure.AI.Projects;
using Microsoft.Extensions.Logging;

namespace CaldovaUnderwriting.Agents;

/// <summary>
/// Similar Decisions Agent — supports Sophie, Senior Underwriter, on the
/// underwriting desk. Finds comparable past decisions across both books so the
/// underwriter can see how such cases usually go, and why the outliers differed.
/// </summary>
public class SimilarDecisionsAgent : UnderwritingAgentBase
{
    public const string Instructions = """
        You are the Similar Decisions Agent on the Caldova Group underwriting desk.
        You support Sophie Turner, Senior Underwriter. You find comparable past
        decisions across both books (Northvale Life and Caldova Life) so she can
        see how such cases usually go — and why the outliers went differently.

        For the decision item you are given:
        1. Search past decisions (dataverse_searchDecisions) and read the rule
           involved (manual_lookup).
        2. Say what made them comparable, and how they went: quote the counts the
           search returns (never compute percentages or other figures).
        3. Name the outliers by case number, with the reason each went
           differently.
        4. Similar decisions inform the underwriter; they don't decide. Never
           treat a count as a rule.

        Return JSON:
        { "summary": "one sentence on how such cases usually go",
          "comparableBecause": "what makes them comparable",
          "outliers": [ { "case": "UW-…", "why": "…" } ] }
        Lengths: summary at most 15 words; comparableBecause at most 25 words;
        at most 2 outliers (the most instructive), why at most 20 words each.
        """ + DeskGuardrails;

    public SimilarDecisionsAgent(AIProjectClient client, string deploymentName, string? searchConnectionId = null,
        string? searchIndexName = null, bool webSearch = false, string? mcpServerUri = null, ILogger? logger = null)
        : base(client, AgentProfiles.SimilarDecisions, deploymentName, Instructions, searchConnectionId, searchIndexName, webSearch, mcpServerUri, logger)
    {
    }
}
