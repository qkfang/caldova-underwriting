using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Microsoft.Extensions.Logging;
using OpenAI.Responses;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CaldovaUnderwriting.Agents;

public record SearchCitation(string Title, string Url);

public record AgentResult(string Text, IReadOnlyList<SearchCitation> Citations);

/// <summary>
/// Discriminated event yielded by <see cref="BaseAgent.RunStreamingTraceAsync"/>.
/// Subclasses are <see cref="AgentStreamingDelta"/> (one or more incremental
/// text chunks as the model produces them) and <see cref="AgentStreamingCompleted"/>
/// (yielded exactly once at the end with the full <see cref="AgentTraceResult"/>).
/// </summary>
public abstract record AgentStreamingEvent;
public sealed record AgentStreamingDelta(string Text) : AgentStreamingEvent;
public sealed record AgentStreamingCompleted(AgentTraceResult Trace) : AgentStreamingEvent;

/// <summary>
/// Detailed trace of a single <see cref="BaseAgent.RunAsync(string, string?)"/>
/// invocation. Used by the "Engage Agent" sub-tab UI to show the operator
/// the exact prompt that was sent, every output item the model produced
/// (assistant messages, MCP tool-call approval requests, etc.) and the
/// final extracted text and citations.
/// </summary>
public record AgentTraceResult(
    string Input,
    string Text,
    IReadOnlyList<SearchCitation> Citations,
    IReadOnlyList<JsonElement> OutputItems,
    string? ResponseId,
    long DurationMs);

/// <summary>
/// Tracks an MCP tool call that is awaiting human approval before it can run.
/// Used by the step-style <see cref="BaseAgent.StartRunAsync"/> / <see cref="BaseAgent.ChatAsync"/>
/// / <see cref="BaseAgent.ContinueRunAsync"/> flow ported from the
/// demo-foundry-document-intelligence repo.
/// </summary>
public record PendingToolApproval(string ResponseId, string ApprovalItemId, string ServerLabel);

/// <summary>
/// Result of a single agent step. Either contains the assistant's text result
/// or a pending MCP tool-call approval that must be resolved by the caller.
/// </summary>
public record AgentStepResult(string? Result, PendingToolApproval? Pending, string? ResponseId);

/// <summary>
/// Thrown when Foundry ends a streamed response with a failure event (for
/// example <c>rate_limit_exceeded</c>) or truncates it, instead of completing
/// it. Without this the stream simply ends with no text and the caller
/// reports "no reply".
/// </summary>
public sealed class AgentResponseFailedException : Exception
{
    public string? Code { get; }

    /// <summary>The provider's own message. Log it; don't send it to browsers.</summary>
    public string? ProviderMessage { get; }

    /// <summary>
    /// True when an MCP tool may already have run during this agent run, so
    /// replaying the whole run could repeat a side effect.
    /// </summary>
    public bool ToolsMayHaveRun { get; }

    public bool IsRateLimit => Code?.Contains("rate_limit", StringComparison.OrdinalIgnoreCase) == true;

    public AgentResponseFailedException(string? code, string? message, bool toolsMayHaveRun = false)
        : base(BuildMessage(code, message))
    {
        Code = code;
        ProviderMessage = message;
        ToolsMayHaveRun = toolsMayHaveRun;
    }

    private static string BuildMessage(string? code, string? message) =>
        code?.Contains("rate_limit", StringComparison.OrdinalIgnoreCase) == true
            ? "The AI model is busy right now (rate limit reached). Please try again in a moment."
            : code?.Equals("incomplete", StringComparison.OrdinalIgnoreCase) == true
                ? "The agent's response was cut short. Please try again."
                : "The agent could not complete this request. Please try again.";
}

/// <summary>
/// Base wrapper around an Azure AI Foundry declarative agent. Each underwriting-team
/// staff character is implemented as a subclass of <see cref="UnderwritingAgentBase"/>
/// (which in turn inherits from this <see cref="BaseAgent"/>) so that every
/// agent shares the same response-handling, MCP approval and citation logic.
///
/// Adapted from the BaseAgent pattern in
/// https://github.com/qkfang/quant-agent/tree/main/src/quantlib.
/// </summary>
public abstract class BaseAgent
{
    protected readonly ProjectResponsesClient _responseClient;
    protected readonly ILogger _logger;
    protected readonly string _agentId;

    /// <summary>The Foundry agent id used to create this agent version.</summary>
    public string AgentId => _agentId;

    /// <summary>The Foundry agent version this instance is pinned to.</summary>
    public string? Version { get; private set; }

    /// <summary>The system instructions/prompt the agent was created with.</summary>
    public string Instructions { get; }

    // The Azure AI Search tool leaves source markers such as 【4:0†source】 in the
    // output text. Citations come from the annotations, so the markers are dropped.
    private static readonly Regex SourceMarkerPattern = new(@"[ \t]?【\d+:\d+†[^】]*】", RegexOptions.Compiled);

    /// <summary>Removes search-tool source markers (e.g. 【4:0†source】) from agent text.</summary>
    public static string StripSourceMarkers(string text) =>
        string.IsNullOrEmpty(text) ? text : SourceMarkerPattern.Replace(text, string.Empty);

    protected BaseAgent(AIProjectClient aiProjectClient, string agentId, string deploymentName, string instructions, IList<ResponseTool>? tools = null, ILogger? logger = null)
        : this(aiProjectClient, agentId, deploymentName, instructions, tools, null, logger)
    {
    }

    protected BaseAgent(AIProjectClient aiProjectClient, string agentId, string deploymentName, string instructions, IList<ResponseTool>? tools = null, Action<DeclarativeAgentDefinition>? configureAgent = null, ILogger? logger = null)
    {
        _agentId = agentId;
        Instructions = instructions;
        _logger = logger ?? LoggerFactory.Create(b => b.AddConsole()).CreateLogger(agentId);

        var agentDefinition = new DeclarativeAgentDefinition(model: deploymentName)
        {
            Instructions = instructions
        };

        if (tools != null)
        {
            foreach (var tool in tools)
            {
                if (tool != null)
                    agentDefinition.Tools.Add(tool);
            }
        }

        configureAgent?.Invoke(agentDefinition);

        var agentVersion = GetOrCreateVersion(aiProjectClient, agentId, agentDefinition, _logger);
        Version = agentVersion.Version;

        // Pin this instance to the version it just created. A name-only
        // reference resolves to the latest version on every request, so a
        // concurrent caller publishing a different definition (e.g. the group
        // workbench's Decision agent without the MCP tool) would break in-flight
        // runs and their MCP approval follow-ups.
        _responseClient = aiProjectClient.ProjectOpenAIClient.GetProjectResponsesClientForAgent(
            new AgentReference(agentVersion.Name, agentVersion.Version));
    }

    private static readonly ConcurrentDictionary<string, ProjectsAgentVersion> VersionCache = new();
    private static readonly ConcurrentDictionary<string, object> VersionLocks = new();

    /// <summary>
    /// Publishes the agent definition as a Foundry agent version, once per
    /// distinct definition. Every request used to publish a new version, and
    /// simultaneous requests for the same agent failed with 409 Conflict /
    /// 412 "modified concurrently". Identical definitions now reuse the cached
    /// version, creation is serialised per agent id, and a conflict (e.g. from
    /// another instance) is retried.
    /// </summary>
    private static ProjectsAgentVersion GetOrCreateVersion(
        AIProjectClient aiProjectClient, string agentId, DeclarativeAgentDefinition definition, ILogger logger)
    {
        var options = new ProjectsAgentVersionCreationOptions(definition);

        string? cacheKey = null;
        try
        {
            cacheKey = agentId + ":" + Convert.ToHexString(SHA256.HashData(ModelReaderWriter.Write(options).ToArray()));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not fingerprint the {AgentId} definition; publishing a fresh version", agentId);
        }

        if (cacheKey is not null && VersionCache.TryGetValue(cacheKey, out var cached))
            return cached;

        lock (VersionLocks.GetOrAdd(agentId, _ => new object()))
        {
            if (cacheKey is not null && VersionCache.TryGetValue(cacheKey, out cached))
                return cached;

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var version = aiProjectClient.AgentAdministrationClient.CreateAgentVersion(agentId, options).Value;
                    if (cacheKey is not null) VersionCache[cacheKey] = version;
                    return version;
                }
                catch (ClientResultException ex) when (ex.Status is 409 or 412 && attempt < 4)
                {
                    logger.LogWarning("Publishing agent {AgentId} conflicted (HTTP {Status}); retrying (attempt {Attempt})", agentId, ex.Status, attempt + 1);
                    Thread.Sleep(500 * attempt + Random.Shared.Next(250));
                }
            }
        }
    }

    public async Task<AgentResult> RunAsync(string message, string? conversationId = null)
    {
        var trace = await RunWithTraceAsync(message, conversationId);
        return new AgentResult(trace.Text, trace.Citations);
    }

    /// <summary>
    /// Runs the agent and returns a detailed trace including the prompt, every
    /// output item produced (message parts, MCP tool-call approvals, etc.) and
    /// the final extracted text + citations. Powers the "Engage Agent" sub-tab
    /// UI on each agent page so operators can see what the agent actually saw
    /// and produced — analogous to the Foundry portal's response inspector.
    /// </summary>
    public async Task<AgentTraceResult> RunWithTraceAsync(string message, string? conversationId = null)
    {
        var sw = Stopwatch.StartNew();

        CreateResponseOptions? nextOptions = new()
        {
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };
        if (!string.IsNullOrEmpty(conversationId))
            nextOptions.AgentConversationId = conversationId;

        ResponseResult? result = null;
        var allOutputItems = new List<ResponseItem>();

        while (nextOptions is not null)
        {
            result = await _responseClient.CreateResponseAsync(nextOptions);
            nextOptions = null;

            foreach (var item in result!.OutputItems)
            {
                allOutputItems.Add(item);
                if (item is McpToolCallApprovalRequestItem mcpCall)
                {
                    _logger.LogInformation("Auto-approving MCP tool call on {ServerLabel}", mcpCall.ServerLabel);
                    nextOptions ??= new CreateResponseOptions { PreviousResponseId = result.Id };
                    nextOptions.InputItems.Add(ResponseItem.CreateMcpApprovalResponseItem(mcpCall.Id, approved: true));
                }
            }
        }

        sw.Stop();
        _logger.LogInformation("Agent {AgentId} completed in {Duration}ms", _agentId, sw.ElapsedMilliseconds);

        var text = StripSourceMarkers(result?.GetOutputText() ?? string.Empty);
        var citations = ExtractCitations(result);
        var rawItems = SerializeOutputItems(allOutputItems);

        return new AgentTraceResult(
            Input: message,
            Text: text,
            Citations: citations,
            OutputItems: rawItems,
            ResponseId: result?.Id,
            DurationMs: sw.ElapsedMilliseconds);
    }

    /// <summary>
    /// Resumes a previous agent run by chaining a new user message off
    /// <paramref name="previousResponseId"/> and then auto-approving any
    /// further MCP tool calls until the model finishes. Used by the agent
    /// pages' follow-up chat so a question stays in the same conversation.
    /// </summary>
    public async Task<AgentTraceResult> ChatWithTraceAsync(string previousResponseId, string message)
    {
        if (string.IsNullOrWhiteSpace(previousResponseId))
            throw new ArgumentException("previousResponseId is required", nameof(previousResponseId));

        var sw = Stopwatch.StartNew();

        CreateResponseOptions? nextOptions = new()
        {
            PreviousResponseId = previousResponseId,
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };

        ResponseResult? result = null;
        var allOutputItems = new List<ResponseItem>();

        while (nextOptions is not null)
        {
            result = await _responseClient.CreateResponseAsync(nextOptions);
            nextOptions = null;

            foreach (var item in result!.OutputItems)
            {
                allOutputItems.Add(item);
                if (item is McpToolCallApprovalRequestItem mcpCall)
                {
                    _logger.LogInformation("Auto-approving MCP tool call on {ServerLabel} (resumed conversation)", mcpCall.ServerLabel);
                    nextOptions ??= new CreateResponseOptions { PreviousResponseId = result.Id };
                    nextOptions.InputItems.Add(ResponseItem.CreateMcpApprovalResponseItem(mcpCall.Id, approved: true));
                }
            }
        }

        sw.Stop();
        _logger.LogInformation("Agent {AgentId} resume completed in {Duration}ms", _agentId, sw.ElapsedMilliseconds);

        var text = StripSourceMarkers(result?.GetOutputText() ?? string.Empty);
        var citations = ExtractCitations(result);
        var rawItems = SerializeOutputItems(allOutputItems);

        return new AgentTraceResult(
            Input: message,
            Text: text,
            Citations: citations,
            OutputItems: rawItems,
            ResponseId: result?.Id,
            DurationMs: sw.ElapsedMilliseconds);
    }

    /// <summary>
    /// Streams the agent's response and also yields a final <see cref="AgentStreamingCompleted"/>
    /// event carrying the full <see cref="AgentTraceResult"/> (text, citations, every
    /// output item, response id, and duration). This is what the "Try It Out" tab on each
    /// agent page uses so it can render text deltas live and then finalise the
    /// agent-notes panel and Engage Agent sub-tabs once the run is complete.
    /// </summary>
    public async IAsyncEnumerable<AgentStreamingEvent> RunStreamingTraceAsync(
        string message,
        [EnumeratorCancellation] CancellationToken cancellationToken = default,
        string? conversationId = null)
    {
        var sw = Stopwatch.StartNew();

        CreateResponseOptions nextOptions = new()
        {
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };
        if (!string.IsNullOrEmpty(conversationId))
            nextOptions.AgentConversationId = conversationId;

        ResponseResult? completedResponse = null;
        var allOutputItems = new List<ResponseItem>();
        var toolsMayHaveRun = false;
        var textBuilder = new StringBuilder();

        while (true)
        {
            var pendingApprovals = new List<string>();
            completedResponse = null;

            await foreach (var update in _responseClient
                .CreateResponseStreamingAsync(nextOptions, cancellationToken)
                .WithCancellation(cancellationToken))
            {
                ThrowIfFailed(update, toolsMayHaveRun);
                if (update is StreamingResponseOutputTextDeltaUpdate delta)
                {
                    textBuilder.Append(delta.Delta);
                    yield return new AgentStreamingDelta(delta.Delta);
                }
                else if (update is StreamingResponseOutputItemDoneUpdate itemDone)
                {
                    allOutputItems.Add(itemDone.Item);
                    if (itemDone.Item is McpToolCallItem) toolsMayHaveRun = true;
                    if (itemDone.Item is McpToolCallApprovalRequestItem mcpCall)
                    {
                        _logger.LogInformation("Auto-approving MCP tool call on {ServerLabel}", mcpCall.ServerLabel);
                        toolsMayHaveRun = true;
                        pendingApprovals.Add(mcpCall.Id);
                    }
                }
                else if (update is StreamingResponseCompletedUpdate done)
                {
                    completedResponse = done.Response;
                }
            }

            if (pendingApprovals.Count == 0)
                break;

            nextOptions = new CreateResponseOptions { PreviousResponseId = completedResponse!.Id };
            foreach (var id in pendingApprovals)
                nextOptions.InputItems.Add(ResponseItem.CreateMcpApprovalResponseItem(id, approved: true));
        }

        sw.Stop();
        _logger.LogInformation("Agent {AgentId} streaming completed in {Duration}ms", _agentId, sw.ElapsedMilliseconds);

        var citations = ExtractCitations(completedResponse);
        var rawItems = SerializeOutputItems(allOutputItems);
        var trace = new AgentTraceResult(
            Input: message,
            Text: StripSourceMarkers(textBuilder.ToString()),
            Citations: citations,
            OutputItems: rawItems,
            ResponseId: completedResponse?.Id,
            DurationMs: sw.ElapsedMilliseconds);

        yield return new AgentStreamingCompleted(trace);
    }

    /// <summary>
    /// Streams a follow-up turn off <paramref name="previousResponseId"/>, mirroring
    /// <see cref="ChatWithTraceAsync(string, string)"/> but yielding incremental
    /// <see cref="AgentStreamingDelta"/> events as the model produces output and a
    /// final <see cref="AgentStreamingCompleted"/> with the full trace. Used by the
    /// "Chat with the agent" follow-up panel on the agent pages so users can ask
    /// further questions in the same conversation as the initial /process call.
    /// </summary>
    public async IAsyncEnumerable<AgentStreamingEvent> ChatStreamingTraceAsync(
        string previousResponseId,
        string message,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(previousResponseId))
            throw new ArgumentException("previousResponseId is required", nameof(previousResponseId));

        var sw = Stopwatch.StartNew();

        CreateResponseOptions nextOptions = new()
        {
            PreviousResponseId = previousResponseId,
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };

        ResponseResult? completedResponse = null;
        var allOutputItems = new List<ResponseItem>();
        var toolsMayHaveRun = false;
        var textBuilder = new StringBuilder();

        while (true)
        {
            var pendingApprovals = new List<string>();
            completedResponse = null;

            await foreach (var update in _responseClient
                .CreateResponseStreamingAsync(nextOptions, cancellationToken)
                .WithCancellation(cancellationToken))
            {
                ThrowIfFailed(update, toolsMayHaveRun);
                if (update is StreamingResponseOutputTextDeltaUpdate delta)
                {
                    textBuilder.Append(delta.Delta);
                    yield return new AgentStreamingDelta(delta.Delta);
                }
                else if (update is StreamingResponseOutputItemDoneUpdate itemDone)
                {
                    allOutputItems.Add(itemDone.Item);
                    if (itemDone.Item is McpToolCallItem) toolsMayHaveRun = true;
                    if (itemDone.Item is McpToolCallApprovalRequestItem mcpCall)
                    {
                        _logger.LogInformation("Auto-approving MCP tool call on {ServerLabel} (chat turn)", mcpCall.ServerLabel);
                        toolsMayHaveRun = true;
                        pendingApprovals.Add(mcpCall.Id);
                    }
                }
                else if (update is StreamingResponseCompletedUpdate done)
                {
                    completedResponse = done.Response;
                }
            }

            if (pendingApprovals.Count == 0)
                break;

            nextOptions = new CreateResponseOptions { PreviousResponseId = completedResponse!.Id };
            foreach (var id in pendingApprovals)
                nextOptions.InputItems.Add(ResponseItem.CreateMcpApprovalResponseItem(id, approved: true));
        }

        sw.Stop();
        _logger.LogInformation("Agent {AgentId} chat streaming completed in {Duration}ms", _agentId, sw.ElapsedMilliseconds);

        var citations = ExtractCitations(completedResponse);
        var rawItems = SerializeOutputItems(allOutputItems);
        var trace = new AgentTraceResult(
            Input: message,
            Text: StripSourceMarkers(textBuilder.ToString()),
            Citations: citations,
            OutputItems: rawItems,
            ResponseId: completedResponse?.Id,
            DurationMs: sw.ElapsedMilliseconds);

        yield return new AgentStreamingCompleted(trace);
    }

    public async IAsyncEnumerable<string> RunStreamingAsync(string message, [EnumeratorCancellation] CancellationToken cancellationToken = default, List<SearchCitation>? citationsOutput = null, string? conversationId = null)
    {
        var sw = Stopwatch.StartNew();

        CreateResponseOptions nextOptions = new()
        {
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };
        if (!string.IsNullOrEmpty(conversationId))
            nextOptions.AgentConversationId = conversationId;

        ResponseResult? completedResponse = null;
        var toolsMayHaveRun = false;

        while (true)
        {
            var pendingApprovals = new List<string>();
            completedResponse = null;

            await foreach (var update in _responseClient.CreateResponseStreamingAsync(nextOptions, cancellationToken).WithCancellation(cancellationToken))
            {
                ThrowIfFailed(update, toolsMayHaveRun);
                if (update is StreamingResponseOutputItemDoneUpdate { Item: McpToolCallItem })
                    toolsMayHaveRun = true;
                if (update is StreamingResponseOutputTextDeltaUpdate delta)
                    yield return delta.Delta;
                else if (update is StreamingResponseOutputItemDoneUpdate itemDone && itemDone.Item is McpToolCallApprovalRequestItem mcpCall)
                {
                    _logger.LogInformation("Auto-approving MCP tool call on {ServerLabel}", mcpCall.ServerLabel);
                    toolsMayHaveRun = true;
                    pendingApprovals.Add(mcpCall.Id);
                }
                else if (update is StreamingResponseCompletedUpdate done)
                    completedResponse = done.Response;
            }

            if (pendingApprovals.Count == 0)
                break;

            nextOptions = new CreateResponseOptions { PreviousResponseId = completedResponse!.Id };
            foreach (var id in pendingApprovals)
                nextOptions.InputItems.Add(ResponseItem.CreateMcpApprovalResponseItem(id, approved: true));
        }

        sw.Stop();
        _logger.LogInformation("Agent {AgentId} streaming completed in {Duration}ms", _agentId, sw.ElapsedMilliseconds);

        if (citationsOutput != null)
        {
            foreach (var citation in ExtractCitations(completedResponse))
                citationsOutput.Add(citation);
        }
    }

    /// <summary>
    /// Starts a step-style run where the caller is expected to handle MCP tool
    /// approval requests externally (e.g. surface them to a human reviewer in a UI).
    /// Mirrors the StartRunAsync / ChatAsync / ContinueRunAsync flow from the
    /// demo-foundry-document-intelligence repo's BaseAgent.
    /// </summary>
    public Task<AgentStepResult> StartRunAsync(string message)
    {
        var options = new CreateResponseOptions
        {
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };
        return StepAsync(options);
    }

    /// <summary>
    /// Continues a chat after a previous response, sending a new user message.
    /// </summary>
    public Task<AgentStepResult> ChatAsync(string previousResponseId, string message)
    {
        var options = new CreateResponseOptions
        {
            PreviousResponseId = previousResponseId,
            InputItems = { ResponseItem.CreateUserMessageItem(message) }
        };
        return StepAsync(options);
    }

    /// <summary>
    /// Continues a previously-paused run by responding to a pending MCP tool-call approval.
    /// </summary>
    public Task<AgentStepResult> ContinueRunAsync(string previousResponseId, string approvalItemId, bool approved)
    {
        var options = new CreateResponseOptions
        {
            PreviousResponseId = previousResponseId,
            InputItems = { ResponseItem.CreateMcpApprovalResponseItem(approvalItemId, approved) }
        };
        return StepAsync(options);
    }

    private async Task<AgentStepResult> StepAsync(CreateResponseOptions options)
    {
        ResponseResult result = await _responseClient.CreateResponseAsync(options);

        foreach (var item in result.OutputItems)
        {
            if (item is McpToolCallApprovalRequestItem mcpCall)
            {
                _logger.LogInformation("Awaiting user approval for MCP tool call on {ServerLabel}", mcpCall.ServerLabel);
                return new AgentStepResult(null, new PendingToolApproval(result.Id, mcpCall.Id, mcpCall.ServerLabel), result.Id);
            }
        }

        _logger.LogInformation("Agent {AgentId} step completed", _agentId);
        return new AgentStepResult(result.GetOutputText(), null, result.Id);
    }

    private static void ThrowIfFailed(StreamingResponseUpdate update, bool toolsMayHaveRun)
    {
        switch (update)
        {
            case StreamingResponseFailedUpdate failed:
                var error = failed.Response?.Error;
                throw new AgentResponseFailedException(error?.Code.ToString(), error?.Message, toolsMayHaveRun);
            case StreamingResponseErrorUpdate errorUpdate:
                throw new AgentResponseFailedException(errorUpdate.Code, errorUpdate.Message, toolsMayHaveRun);
            case StreamingResponseIncompleteUpdate incomplete:
                throw new AgentResponseFailedException(
                    "incomplete", incomplete.Response?.IncompleteStatusDetails?.Reason?.ToString(), toolsMayHaveRun);
        }
    }

    private IReadOnlyList<SearchCitation> ExtractCitations(ResponseResult? result)
    {
        var citations = new List<SearchCitation>();
        if (result is null) return citations;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in result.OutputItems)
        {
            if (item is not MessageResponseItem messageItem) continue;

            foreach (var part in messageItem.Content)
            {
                if (part.OutputTextAnnotations is null) continue;

                foreach (var annotation in part.OutputTextAnnotations)
                {
                    if (annotation is UriCitationMessageAnnotation uriCitation)
                    {
                        var url = uriCitation.Uri?.ToString() ?? string.Empty;
                        if (!string.IsNullOrEmpty(url) && seen.Add(url))
                        {
                            citations.Add(new SearchCitation(
                                uriCitation.Title ?? string.Empty,
                                url));
                        }
                    }
                    else if (annotation is FileCitationMessageAnnotation fileCitation)
                    {
                        var fileIdentifier = fileCitation.FileId ?? fileCitation.Filename ?? string.Empty;
                        if (!string.IsNullOrEmpty(fileIdentifier) && seen.Add(fileIdentifier))
                        {
                            citations.Add(new SearchCitation(
                                fileCitation.Filename ?? fileCitation.FileId ?? string.Empty,
                                string.Empty));
                        }
                    }
                }
            }
        }

        return citations;
    }

    /// <summary>
    /// Serializes each <see cref="ResponseItem"/> the agent produced into a
    /// JSON element so it can be returned over HTTP and rendered in the
    /// "Raw Output" sub-tab. Most OpenAI SDK types implement
    /// <see cref="IJsonModel{T}"/>; for anything that does not we fall back
    /// to a small projection of the type name and ToString().
    /// </summary>
    private static IReadOnlyList<JsonElement> SerializeOutputItems(IReadOnlyList<ResponseItem> items)
    {
        var list = new List<JsonElement>(items.Count);
        foreach (var item in items)
        {
            JsonElement element;
            try
            {
                var data = ModelReaderWriter.Write(item);
                using var doc = JsonDocument.Parse(data.ToMemory());
                element = doc.RootElement.Clone();
            }
            catch
            {
                var fallback = new
                {
                    type = item.GetType().Name,
                    text = item.ToString()
                };
                using var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(fallback));
                element = doc.RootElement.Clone();
            }
            list.Add(element);
        }
        return list;
    }
}
