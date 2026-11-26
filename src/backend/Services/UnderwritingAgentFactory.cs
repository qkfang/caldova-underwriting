using Azure.AI.Projects;
using Azure.Identity;
using CaldovaUnderwriting.Agents;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// Foundry configuration for the backend, read from appsettings.json or
/// environment variables (the same keys the agent CLI uses).
/// </summary>
public class UnderwritingAgentOptions
{
    public string? ProjectEndpoint { get; set; }
    public string? ModelDeploymentName { get; set; }
    public string? TenantId { get; set; }
    public string? SearchConnectionId { get; set; }
    public string? SearchIndexName { get; set; }

    /// <summary>Web search (Web IQ) needs no connection; on unless AZURE_AI_WEB_SEARCH_ENABLED is false.</summary>
    public bool WebSearchEnabled { get; set; } = true;

    /// <summary>
    /// Public base URL of this app's MCP server (the deployed web app or a dev
    /// tunnel). Foundry calls <c>{AppMcpUrl}/mcp</c> from the cloud, so localhost
    /// won't work; when unset the agents run without MCP tools and the workbench
    /// gives them the system results in the prompt instead.
    /// </summary>
    public string? AppMcpUrl { get; set; }

    /// <summary>Set to true to always use the offline narratives (no Foundry calls).</summary>
    public bool ForceOffline { get; set; }

    public bool IsConfigured =>
        !ForceOffline && !string.IsNullOrWhiteSpace(ProjectEndpoint) && !string.IsNullOrWhiteSpace(ModelDeploymentName);

    public bool McpConfigured => !string.IsNullOrWhiteSpace(AppMcpUrl);

    public string? McpServerUri => McpConfigured ? $"{AppMcpUrl!.TrimEnd('/')}/mcp" : null;
}

/// <summary>
/// Creates the underwriting agents from <c>src/agent</c> for the backend.
/// Creating an agent publishes its definition as a Foundry agent version (once
/// per distinct definition; see BaseAgent). If Foundry can't be reached the
/// factory stops trying for a few minutes so pages fall back to offline at once.
/// </summary>
public class UnderwritingAgentFactory
{
    private static readonly TimeSpan UnreachableWindow = TimeSpan.FromMinutes(5);

    private readonly UnderwritingAgentOptions _options;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<UnderwritingAgentFactory> _logger;
    private readonly Lazy<AIProjectClient> _client;
    private long _unreachableUntilTicks;

    public UnderwritingAgentFactory(UnderwritingAgentOptions options, ILoggerFactory loggerFactory)
    {
        _options = options;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<UnderwritingAgentFactory>();
        _client = new Lazy<AIProjectClient>(CreateClient);
    }

    public bool IsConfigured => _options.IsConfigured;

    public UnderwritingAgentOptions Options => _options;

    public UnderwritingAgentBase Create(string key)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Foundry isn't configured: set AZURE_AI_PROJECT_ENDPOINT and AZURE_AI_MODEL_DEPLOYMENT_NAME.");

        var until = new DateTimeOffset(Interlocked.Read(ref _unreachableUntilTicks), TimeSpan.Zero);
        if (DateTimeOffset.UtcNow < until)
            throw new InvalidOperationException($"Foundry is unreachable — retrying after {until.ToLocalTime():HH:mm}");

        if (Uri.TryCreate(_options.ProjectEndpoint, UriKind.Absolute, out var endpoint) && HostCannotBeResolved(endpoint))
        {
            MarkUnreachable();
            throw new InvalidOperationException($"Foundry is unreachable — {endpoint.Host} can't be found");
        }

        try
        {
            return UnderwritingAgents.Create(_client.Value, key, new UnderwritingAgentSettings(
                _options.ModelDeploymentName!, _options.SearchConnectionId, _options.SearchIndexName,
                _options.WebSearchEnabled, _options.McpServerUri), _loggerFactory);
        }
        catch (Exception ex) when (IsConnectivityFailure(ex))
        {
            MarkUnreachable();
            throw;
        }
    }

    private void MarkUnreachable()
    {
        Interlocked.Exchange(ref _unreachableUntilTicks, DateTimeOffset.UtcNow.Add(UnreachableWindow).UtcTicks);
        _logger.LogWarning("Foundry project {Endpoint} couldn't be reached; using offline narratives for {Minutes} minutes",
            _options.ProjectEndpoint, UnreachableWindow.TotalMinutes);
    }

    private static bool HostCannotBeResolved(Uri endpoint)
    {
        try
        {
            var proxy = HttpClient.DefaultProxy.GetProxy(endpoint);
            if (proxy is not null && proxy != endpoint) return false;
            System.Net.Dns.GetHostAddresses(endpoint.DnsSafeHost);
            return false;
        }
        catch (System.Net.Sockets.SocketException ex) when (ex.SocketErrorCode == System.Net.Sockets.SocketError.HostNotFound)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsConnectivityFailure(Exception ex) => ex switch
    {
        HttpRequestException or System.Net.Sockets.SocketException => true,
        AuthenticationFailedException or CredentialUnavailableException => true,
        AggregateException agg => agg.InnerExceptions.Any(IsConnectivityFailure),
        _ => ex.InnerException is not null && IsConnectivityFailure(ex.InnerException),
    };

    private AIProjectClient CreateClient()
    {
        var credentialOptions = new DefaultAzureCredentialOptions
        {
            ExcludeVisualStudioCredential = true,
            ExcludeVisualStudioCodeCredential = true,
        };
        if (!string.IsNullOrWhiteSpace(_options.TenantId))
            credentialOptions.TenantId = _options.TenantId;
        return new AIProjectClient(new Uri(_options.ProjectEndpoint!), new DefaultAzureCredential(credentialOptions));
    }
}
