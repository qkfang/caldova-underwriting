using System.Text.Json;
using CaldovaUnderwriting.App.Models;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Api;

internal record WorkbenchStartRequest(string? CaseNumber, bool Offline);

internal record WorkbenchDecisionRequest(string? Action, string? Note);

/// <summary>
/// Endpoints behind the Underwriting Workbench page: the case list and case
/// detail, starting a run, the Server-Sent Events stream of the run (agent
/// steps, streamed text, the plan, system interactions, the approval gate and
/// the outcome) and the human decision at the gate.
/// </summary>
public static class WorkbenchApi
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static void MapWorkbenchEndpoints(this WebApplication app)
    {
        app.MapGet("/api/cases", () => Results.Ok(ScenarioCases.All.Select(c => Summary(c))));

        app.MapGet("/api/cases/{caseNumber}", (string caseNumber) =>
        {
            var c = ScenarioCases.Find(caseNumber);
            if (c is null) return Results.NotFound(new { error = $"Case '{caseNumber}' not found." });
            var rules = UnderwritingManual.RunRulesEngine(c);
            return Results.Ok(new
            {
                summary = Summary(c),
                life = new
                {
                    c.Life.Name, c.Life.Age, c.Life.Gender, c.Life.State, c.Life.Occupation, c.Life.Employment,
                    income = Fmt.Money(c.Life.AnnualIncome), bmi = c.Life.Bmi, c.Life.SmokerStatus, c.Life.Pursuits,
                },
                adviser = $"{c.Adviser.Name}, {c.Adviser.Practice}",
                c.PolicyOwner,
                covers = c.Covers.Select(cv => new { cv.Cover, amount = Fmt.Amount(cv), cv.Terms, existing = cv.ExistingAmount > 0 ? Fmt.Amount(cv.Cover, cv.ExistingAmount) : null }),
                disclosures = c.Disclosures.Where(d => d.Answer != "No").Select(d => new { d.Topic, d.Answer, d.Detail }),
                existing = c.ExistingPolicies.Select(p => new { p.PolicyNumber, p.Product, p.Status }),
                evidence = c.Evidence.Count,
                documents = c.Documents.Count,
                path = rules.Stp ? "STP" : "Referred",
                c.Story,
                c.Flow,
            });
        });

        app.MapGet("/api/systems", () => Results.Ok(Systems.Catalog.Select(s => new { s.Name, s.Icon, s.Role })));

        app.MapPost("/workbench/start", (WorkbenchStartRequest request, WorkbenchService workbench) =>
        {
            var c = ScenarioCases.Find(request.CaseNumber);
            if (c is null) return Results.BadRequest(new { error = "Pick a case." });
            var session = workbench.Start(c, request.Offline);
            return Results.Ok(new { sessionId = session.Id, mode = session.Mode, caseNumber = c.CaseNumber });
        });

        app.MapGet("/workbench/stream/{sessionId}", async (HttpContext ctx, string sessionId, int? from, WorkbenchService workbench) =>
        {
            var session = workbench.Get(sessionId);
            if (session is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                await ctx.Response.WriteAsJsonAsync(new { error = $"Session '{sessionId}' not found." });
                return;
            }

            ctx.Response.Headers.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers["X-Accel-Buffering"] = "no";
            await ctx.Response.Body.FlushAsync();

            var index = Math.Max(0, from ?? 0);
            var ct = ctx.RequestAborted;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var batch = await session.ReadFromAsync(index, ct).WaitAsync(TimeSpan.FromSeconds(15), ct)
                        .ContinueWith(t => t.IsCompletedSuccessfully ? t.Result : (IReadOnlyList<WorkbenchEvent>)[], ct);
                    if (batch.Count == 0)
                    {
                        if (session.Completed) break;
                        await ctx.Response.WriteAsync(": keep-alive\n\n", ct);
                        await ctx.Response.Body.FlushAsync(ct);
                        continue;
                    }
                    foreach (var e in batch)
                    {
                        var json = JsonSerializer.Serialize(new { index = e.Index, kind = e.Kind, data = e.Data }, JsonOptions);
                        await ctx.Response.WriteAsync($"id: {e.Index}\nevent: {e.Kind}\ndata: {json}\n\n", ct);
                        index = e.Index + 1;
                    }
                    await ctx.Response.Body.FlushAsync(ct);
                    if (batch[^1].Kind == "done") break;
                }
            }
            catch (OperationCanceledException)
            {
                // Browser went away.
            }
        });

        app.MapPost("/workbench/{sessionId}/decision", (string sessionId, WorkbenchDecisionRequest request, WorkbenchService workbench) =>
        {
            var action = (request.Action ?? "").Trim().ToLowerInvariant();
            if (action is not ("approve" or "return"))
                return Results.BadRequest(new { error = "action must be 'approve' or 'return'" });
            return workbench.Decide(sessionId, action, request.Note)
                ? Results.Ok(new { recorded = true })
                : Results.Conflict(new { error = "There's no decision waiting on this run." });
        });
    }

    private static object Summary(UwCase c) => new
    {
        c.Key, c.CaseNumber, c.Title, c.ShortTitle, c.Icon, c.Accent, c.RequestType, c.Channel,
        lodged = Fmt.Date(c.Lodged), lifeInsured = c.Life.Name, age = c.Life.Age, occupation = c.Life.Occupation,
        adviser = c.Adviser.Name,
        outcome = c.Expected.Label, outcomeKind = c.Expected.Kind, outcomeSummary = c.Expected.Summary,
        covers = string.Join(" · ", c.Covers.Select(cv => $"{cv.Cover.Split(' ')[0]} {Fmt.Amount(cv)}")),
    };
}
