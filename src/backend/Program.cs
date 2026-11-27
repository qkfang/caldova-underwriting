using CaldovaUnderwriting.App.Api;
using CaldovaUnderwriting.App.Components;
using CaldovaUnderwriting.App.Mcp;
using CaldovaUnderwriting.App.Services;

// Underwriting Team in a Day — the Caldova Life underwriting workbench.
// Hosts the agent console (/), the Underwriting Workbench (/workbench) where the
// agent team works a case end to end, the underwriting desk (/desk: Northvale
// Life alterations and reinstatements with the Caldova Life book in view — the
// case list, customers, customer 360, relationship map, decision logic, AI
// reasoning, decisions and the rules studio), one page per agent (/agents/{key}), the
// architecture view (/architecture), the APIs behind them, the generated
// letters (/letters/{id}) and the MCP server the Foundry agents call (/mcp).

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var agentOptions = new UnderwritingAgentOptions
{
    ProjectEndpoint = builder.Configuration["AZURE_AI_PROJECT_ENDPOINT"],
    ModelDeploymentName = builder.Configuration["AZURE_AI_MODEL_DEPLOYMENT_NAME"],
    TenantId = builder.Configuration["AZURE_TENANT_ID"],
    SearchConnectionId = builder.Configuration["AZURE_AI_SEARCH_CONNECTION_ID"],
    SearchIndexName = builder.Configuration["AZURE_AI_SEARCH_INDEX_NAME"],
    WebSearchEnabled = !string.Equals(builder.Configuration["AZURE_AI_WEB_SEARCH_ENABLED"], "false", StringComparison.OrdinalIgnoreCase),
    // Must be publicly reachable (the deployed app or a dev tunnel): Foundry
    // calls the MCP server from the cloud.
    AppMcpUrl = builder.Configuration["APP_MCP_URL"],
    ForceOffline = string.Equals(builder.Configuration["UW_FORCE_OFFLINE"], "true", StringComparison.OrdinalIgnoreCase),
};
builder.Services.AddSingleton(agentOptions);
builder.Services.AddSingleton<UnderwritingAgentFactory>();

// Simulated Caldova Life systems, the audit trail, and the workbench.
builder.Services.AddSingleton<IntegrationLog>();
builder.Services.AddSingleton<CaseStateStore>();
builder.Services.AddSingleton<CaldovaSystems>();
builder.Services.AddSingleton<WorkbenchService>();

// The underwriting desk: each case's Dataverse-shaped tables (in memory), the
// rules engine, the desk's MCP tools, the agents that show their working and
// each case's workflow.
builder.Services.AddSingleton<CaldovaUnderwriting.App.Desk.DeskHub>();
builder.Services.AddSingleton<CaldovaUnderwriting.App.Desk.DeskTools>();
builder.Services.AddSingleton<CaldovaUnderwriting.App.Desk.DeskAgentRunner>();
builder.Services.AddSingleton<CaldovaUnderwriting.App.Desk.DeskActions>();
builder.Services.AddSingleton<CaldovaUnderwriting.App.Desk.DeskWalkthrough>();

// MCP server (label caldova-uw-mcp) with the tools the agents call.
builder.Services.AddMcpServer()
    .WithHttpTransport(options => { options.Stateless = true; })
    .WithTools<UnderwritingMcpTools>()
    .WithTools<DeskMcpTools>();
builder.Services.AddCors();

var app = builder.Build();

// Every case starts where it stood at the start of the day: the agents' first results in, and the
// reviews and decisions people made before today.
app.Services.GetRequiredService<CaldovaUnderwriting.App.Desk.DeskWalkthrough>().ResetAllStartOfDay();

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.UseCors(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());

// Foundry and browser MCP clients don't always send the Accept header the
// streamable HTTP transport expects.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/mcp"))
    {
        var accept = context.Request.Headers.Accept.ToString();
        if (string.IsNullOrEmpty(accept) || !accept.Contains("text/event-stream"))
            context.Request.Headers.Accept = "application/json, text/event-stream";
    }
    await next();
});
app.MapMcp("/mcp");

if (app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
            return Task.CompletedTask;
        });
        await next();
    });
}

app.UseStaticFiles();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapMarkdownEndpoints();
app.MapAgentMetadataEndpoints(agentOptions);
app.MapAgentEndpoints();
app.MapWorkbenchEndpoints();
app.MapLetterEndpoints();

app.Run();
