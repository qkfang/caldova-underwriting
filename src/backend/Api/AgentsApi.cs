using System.Text;
using System.Text.Json;
using CaldovaUnderwriting.Agents;
using CaldovaUnderwriting.App.Models;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Api;

internal record AgentProcessRequest(string? CaseNumber, string? Question);

/// <summary>
/// "Try it" endpoint behind every agent page: runs one agent on a case with an
/// optional question and streams the reply over Server-Sent Events
/// (<c>delta</c> per text chunk, then <c>done</c> with the full envelope). When
/// Foundry isn't configured or can't be reached, <c>done</c> carries the agent's
/// offline narrative for the case.
/// </summary>
public static class AgentsApi
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static void MapAgentEndpoints(this WebApplication app)
    {
        app.MapPost("/agents/{key}/process", async (HttpContext ctx, string key, AgentProcessRequest request,
            UnderwritingAgentFactory factory, CaldovaSystems systems, Desk.DeskAgentRunner desk, Desk.DeskHub hub, ILoggerFactory loggerFactory) =>
        {
            var logger = loggerFactory.CreateLogger("AgentsApi");
            var profile = AgentProfiles.Find(key);
            if (profile is null) { ctx.Response.StatusCode = 404; await ctx.Response.WriteAsJsonAsync(new { error = $"Unknown agent '{key}'." }); return; }
            var deskState = hub.Find(request.CaseNumber) ?? (AgentProfiles.IsDesk(profile) && string.IsNullOrWhiteSpace(request.CaseNumber) ? hub.Active : null);
            if (deskState is not null)
            {
                await RunOnDeskAsync(ctx, profile, desk, deskState);
                return;
            }
            var c = ScenarioCases.Find(request.CaseNumber);
            if (c is null) { ctx.Response.StatusCode = 400; await ctx.Response.WriteAsJsonAsync(new { error = "Pick a case." }); return; }

            var question = string.IsNullOrWhiteSpace(request.Question) ? DefaultQuestion(profile, c) : request.Question.Trim();
            var prompt = BuildPrompt(c, profile, question, factory.Options);

            ctx.Response.StatusCode = 200;
            ctx.Response.Headers.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers["X-Accel-Buffering"] = "no";
            var ct = ctx.RequestAborted;

            AgentTraceResult? trace = null;
            string? error = null;
            if (factory.IsConfigured)
            {
                try
                {
                    var agent = factory.Create(profile.Key);
                    await foreach (var ev in agent.RunStreamingTraceAsync(prompt, ct))
                    {
                        if (ev is AgentStreamingDelta d && !string.IsNullOrEmpty(d.Text))
                            await WriteAsync(ctx, "delta", new { text = d.Text }, ct);
                        else if (ev is AgentStreamingCompleted done)
                            trace = done.Trace;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "{Agent} try-it run failed; using the offline result", profile.AgentId);
                    error = ex.Message;
                    await WriteAsync(ctx, "error", new { message = ex.Message }, ct);
                }
            }

            object envelope;
            if (trace is not null && !string.IsNullOrWhiteSpace(trace.Text))
            {
                envelope = new
                {
                    mode = "live",
                    agentNotes = trace.Text,
                    agentInput = prompt,
                    agentRawOutput = new { text = trace.Text, citations = trace.Citations, outputItems = trace.OutputItems, responseId = trace.ResponseId, durationMs = trace.DurationMs },
                };
            }
            else
            {
                var notes = OfflineNarratives.For(profile.Key, c, systems.States.Get(c.CaseNumber));
                envelope = new
                {
                    mode = "offline",
                    agentNotes = notes,
                    agentInput = (string?)null,
                    agentRawOutput = (object?)null,
                    note = error is null ? "Microsoft Foundry isn't configured here — this result was built from the case's records and rules." : $"Model unavailable ({error}) — this result was built from the case's records and rules.",
                };
            }
            await WriteAsync(ctx, "done", envelope, ct);
        });
    }

    /// <summary>
    /// Runs the agent's task on the underwriting desk's case (live when Foundry
    /// is configured). The result is stored on the desk like any other run, so
    /// the desk's screens show it too.
    /// </summary>
    private static async Task RunOnDeskAsync(HttpContext ctx, AgentProfile profile, Desk.DeskAgentRunner desk, Desk.DeskState state)
    {
        var ct = ctx.RequestAborted;
        var task = Desk.DeskRender.TaskFor(state.Sc, profile.Key);
        if (task is "changenote") state = state.Hub.RulesState;
        ctx.Response.StatusCode = 200;
        ctx.Response.Headers.ContentType = "text/event-stream";
        ctx.Response.Headers.CacheControl = "no-cache";
        ctx.Response.Headers["X-Accel-Buffering"] = "no";

        string? refusal = task switch
        {
            null => $"{profile.Name} doesn't work on {state.Sc.CaseNumber}.",
            "changenote" when state.Studio.Draft is null => "Grace hasn't drafted a rule change yet. Open the rules studio (/desk/rules) and draft an alignment first.",
            "changenote" when state.Studio.RuleStatus != "Draft" => "The rule change is past drafting: it's with compliance or approved.",
            _ when !state.RequestArrived => $"The adviser's request on {state.Sc.CaseNumber} hasn't arrived on the desk yet. Step through it from /desk/run/{state.Key} first.",
            _ => null,
        };
        if (refusal is not null)
        {
            await WriteAsync(ctx, "done", new { mode = "offline", agentNotes = refusal, agentInput = (string?)null, agentRawOutput = (object?)null, note = refusal }, ct);
            return;
        }

        var rec = await desk.RunAsync(state, task!, live: true);
        if (rec is null)
        {
            // Already running on the desk: wait for that run to finish.
            for (var i = 0; i < 600 && state.ActiveRun(task!) is not null && !ct.IsCancellationRequested; i++)
                await Task.Delay(500, ct);
            rec = state.Rec(task!);
        }
        if (rec is null)
        {
            await WriteAsync(ctx, "done", new { mode = "offline", agentNotes = "No result.", note = "No result." }, ct);
            return;
        }

        var run = state.Runs().LastOrDefault(r => r.Id == rec.RunId);
        var envelope = new
        {
            mode = rec.Mode,
            agentNotes = Desk.DeskRender.Markdown(state.Sc, rec),
            agentInput = rec.Prompt,
            agentRawOutput = new
            {
                text = rec.RawText,
                citations = Array.Empty<object>(),
                responseId = rec.ResponseId,
                durationMs = rec.DurationMs,
                sources = rec.Sources,
                guardNotes = rec.GuardNotes,
                toolCalls = state.ToolCallsForRun(rec.RunId).Select(t => new { t.Display, t.Result, t.Mode, t.Actor, t.Ok }),
            },
            note = rec.Mode == "live"
                ? $"Stored on the desk as recommendation {rec.Id}."
                : run?.Note ?? $"Built by the rules engine from the case's records — stored on the desk as recommendation {rec.Id}.",
        };
        await WriteAsync(ctx, "done", envelope, ct);
    }

    public static string DefaultQuestion(AgentProfile p, UwCase c) => p.Key switch
    {
        "intake" => $"Triage {c.CaseNumber}.",
        "evidence" => $"What evidence does {c.CaseNumber} need, where is it up to, and what did it show?",
        "medical" => $"Assess the medical side of {c.CaseNumber} and propose terms per cover.",
        "financial" => $"Check the financial and occupation underwriting on {c.CaseNumber}.",
        "reinsurance" => $"Is {c.CaseNumber} inside the Southern Cross Re treaty? If not, what does the facultative referral need?",
        "decision" => $"Recommend a decision for {c.CaseNumber} and say who must approve it.",
        "issue" => $"What has been approved on {c.CaseNumber}, and what should be issued and sent? Don't issue anything that isn't approved.",
        "quality" => $"Review {c.CaseNumber} against the quality assurance framework.",
        "team-leader" => $"Plan {c.CaseNumber} after intake.",
        _ => $"Work on {c.CaseNumber}.",
    };

    private static string BuildPrompt(UwCase c, AgentProfile p, string question, UnderwritingAgentOptions options)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Request from {p.Persona}: {question}");
        sb.AppendLine();
        sb.AppendLine("Case file:");
        sb.AppendLine(CaseBrief.Application(c));
        if (!options.McpConfigured)
        {
            sb.AppendLine();
            sb.AppendLine(CaseBrief.SystemResults(c, p.Key));
        }
        sb.AppendLine();
        sb.AppendLine("Follow your output format. Be concise.");
        return sb.ToString();
    }

    private static async Task WriteAsync(HttpContext ctx, string eventName, object payload, CancellationToken ct)
    {
        if (ct.IsCancellationRequested) return;
        var json = JsonSerializer.Serialize(payload, JsonOptions).Replace("\r", string.Empty);
        var sb = new StringBuilder();
        sb.Append("event: ").Append(eventName).Append('\n');
        foreach (var line in json.Split('\n')) sb.Append("data: ").Append(line).Append('\n');
        sb.Append('\n');
        await ctx.Response.WriteAsync(sb.ToString(), ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}
