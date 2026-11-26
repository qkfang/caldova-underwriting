using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using CaldovaUnderwriting.Agents;

// Underwriting Team in a Day — Caldova Life — .NET 10 Foundry agents
//
// Each member of Caldova Life's underwriting team is supported by a Microsoft
// Foundry declarative agent, and five more agents work beside Sophie and Grace
// on the underwriting desk (link-finding, genetic screen, evidence reasoning,
// similar decisions and the rules assistant). This console host publishes the
// agents to the Foundry project and lets you run any one of them from the
// command line.
//
// Usage:
//   dotnet run -- --publish                       Publish all the agents (the team's nine and the desk's five) as Foundry agent versions
//   dotnet run -- --intake      "Triage UW-20261116-NB001"
//   dotnet run -- --evidence    "What evidence is outstanding on UW-20261117-NB002, and what has the GP report told us?"
//   dotnet run -- --medical     "Rate Sarah Mitchell's hypertension and BMI on UW-20261117-NB002"
//   dotnet run -- --financial   "Check Ryan Walsh's income protection benefit on UW-20261119-NB004"
//   dotnet run -- --reinsurance "Is David Okafor's increase on UW-20261118-ALT003 inside the treaty?"
//   dotnet run -- --decision    "Recommend a decision for UW-20261117-NB002"
//   dotnet run -- --issue       "Has UW-20261116-NB001 been approved, and what letter goes to the adviser?"
//   dotnet run -- --quality     "QA review of UW-20261120-NB005"
//   dotnet run -- --team-leader "Plan UW-20261119-NB004 after intake"
//   dotnet run -- --link        "What is linked to Aisha Khan across both books on UW-2026-10277?"
//   dotnet run -- --rules       "What would aligning FIN-NV ages 18–49 with Caldova Life change?"
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var endpoint = config["AZURE_AI_PROJECT_ENDPOINT"];
if (string.IsNullOrWhiteSpace(endpoint))
    throw new InvalidOperationException("AZURE_AI_PROJECT_ENDPOINT is not set.");

var deploymentName = config["AZURE_AI_MODEL_DEPLOYMENT_NAME"];
if (string.IsNullOrWhiteSpace(deploymentName))
    throw new InvalidOperationException("AZURE_AI_MODEL_DEPLOYMENT_NAME is not set.");

var credentialOptions = new DefaultAzureCredentialOptions
{
    ExcludeVisualStudioCredential = true,
    ExcludeVisualStudioCodeCredential = true
};
if (!string.IsNullOrWhiteSpace(config["AZURE_TENANT_ID"]))
    credentialOptions.TenantId = config["AZURE_TENANT_ID"];

AIProjectClient client = new(new Uri(endpoint), new DefaultAzureCredential(credentialOptions));
using var loggerFactory = LoggerFactory.Create(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));

// APP_MCP_URL is the public base URL of the backend (the deployed web app or a
// dev tunnel): Foundry calls its /mcp endpoint from the cloud, so localhost
// won't work. When it's unset the agents are published without MCP tools.
var appMcpUrl = config["APP_MCP_URL"];
var settings = new UnderwritingAgentSettings(
    DeploymentName: deploymentName,
    SearchConnectionId: config["AZURE_AI_SEARCH_CONNECTION_ID"],
    SearchIndexName: config["AZURE_AI_SEARCH_INDEX_NAME"],
    WebSearch: !string.Equals(config["AZURE_AI_WEB_SEARCH_ENABLED"], "false", StringComparison.OrdinalIgnoreCase),
    McpServerUri: string.IsNullOrWhiteSpace(appMcpUrl) ? null : $"{appMcpUrl.TrimEnd('/')}/mcp");

string? flag = args.Length > 0 ? args[0] : null;

if (flag == "--publish")
{
    Console.WriteLine($"Publishing the Caldova Life underwriting agents to {endpoint}");
    Console.WriteLine($"Model: {deploymentName} · AI Search index: {settings.SearchIndexName ?? "(none)"} · MCP: {settings.McpServerUri ?? "(none)"}");
    foreach (var profile in AgentProfiles.All)
    {
        var agent = UnderwritingAgents.Create(client, profile.Key, settings, loggerFactory);
        Console.WriteLine($"{profile.ConsoleColor}  ✓ {profile.AgentId,-24}\u001b[0m {profile.Persona} — {profile.Role} · tools: {string.Join(", ", agent.ConfiguredTools)}");
    }
    Console.WriteLine("Done. The agents are listed in the Foundry portal under Agents.");
    return;
}

var key = flag?.TrimStart('-');
var profileForFlag = AgentProfiles.Find(key);
if (profileForFlag is null)
{
    PrintUsage();
    return;
}

string request = args.Length > 1 ? string.Join(" ", args.Skip(1)) : "Walk me through how you would handle this case.";
var selected = UnderwritingAgents.Create(client, profileForFlag.Key, settings, loggerFactory);

Console.WriteLine($"{selected.ConsoleColor}--- {selected.Name} ({selected.Role}) — {selected.Department} ---\u001b[0m");
Console.WriteLine($"Request: {request}");
Console.WriteLine();

await foreach (var chunk in selected.RunStreamingAsync(request))
    Console.Write(chunk);
Console.WriteLine();

static void PrintUsage()
{
    Console.WriteLine("Underwriting Team in a Day — Caldova Life — Foundry agents");
    Console.WriteLine();
    Console.WriteLine("Usage:");
    Console.WriteLine($"  dotnet run -- --publish                      Publish all {AgentProfiles.All.Count} agents to the Foundry project");
    foreach (var p in AgentProfiles.All)
        Console.WriteLine($"  dotnet run -- --{p.Key,-13} \"<message>\"   {p.Persona,-6} — {p.Department}");
    Console.WriteLine();
    Console.WriteLine("Agents gather facts, check, calculate and draft. People approve every non-standard term, postponement and decline.");
}
