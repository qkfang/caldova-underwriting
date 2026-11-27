using System.Net;
using System.Text.RegularExpressions;
using CaldovaUnderwriting.App.Api;
using CaldovaUnderwriting.App.Desk;
using Microsoft.AspNetCore.Components;

namespace CaldovaUnderwriting.App.Components.Desk;

/// <summary>
/// Base for the desk's interactive screens and panels. Each screen shows one
/// case: a page finds it from its route, and its panels get it as a cascading
/// value. The desk's state is shared (agents work in the background, other
/// people act on the case), so every screen re-renders when its case changes
/// — or, for screens that list every case, when any does.
/// </summary>
public abstract class DeskComponent : ComponentBase, IDisposable
{
    [Inject] protected DeskHub Hub { get; set; } = default!;
    [Inject] protected DeskActions Act { get; set; } = default!;
    [Inject] protected DeskAgentRunner Runner { get; set; } = default!;
    [Inject] protected DeskWalkthrough Walk { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    /// <summary>The scenario of the page this panel sits on.</summary>
    [CascadingParameter] public DeskState? Cascaded { get; set; }

    /// <summary>The scenario a page found from its route.</summary>
    protected DeskState? Found { get; set; }

    protected DeskState S => Cascaded ?? Found ?? Hub.Active;

    protected DeskScenario Sc => S.Sc;

    /// <summary>Screens that show every scenario re-render when any of them changes.</summary>
    protected virtual bool WatchAll => false;

    private DeskState? _watching;
    private bool _watchingAll;
    private int _queued;

    /// <summary>A message for the person (e.g. why an action was refused).</summary>
    protected string? Toast { get; set; }

    protected override void OnAfterRender(bool firstRender) => Watch();

    private void Watch()
    {
        if (WatchAll)
        {
            if (_watchingAll) return;
            Hub.Changed += OnStateChanged;
            _watchingAll = true;
            return;
        }
        var s = S;
        if (ReferenceEquals(s, _watching)) return;
        if (_watching is not null) _watching.Changed -= OnStateChanged;
        s.Changed += OnStateChanged;
        _watching = s;
    }

    private void OnStateChanged()
    {
        if (Interlocked.Exchange(ref _queued, 1) == 1) return;
        _ = InvokeAsync(async () =>
        {
            await Task.Delay(120);
            Volatile.Write(ref _queued, 0);
            try { StateHasChanged(); }
            catch (ObjectDisposedException) { }
        });
    }

    /// <summary>Finds the page's scenario from a route value (case number, person, policy or key) and makes it the active one.</summary>
    protected void FindScenario(string? routeValue)
    {
        Found = Hub.Find(routeValue);
        if (Found is not null) Hub.SetActive(Found.Key);
    }

    /// <summary>Shows the result of an action: null means it worked.</summary>
    protected void Report(string? refusal) => Toast = refusal;

    protected bool Live => Runner.LiveAvailable;

    protected bool Running(string task) => S.ActiveRun(task) is not null;

    protected static MarkupString Inline(string? text) => DeskText.Inline(text);

    protected string CaseHref => $"desk/cases/{Sc.CaseNumber}";

    protected string PersonHref => $"desk/customers/{Sc.Person.Id}";

    protected string MapHref => $"desk/customers/{Sc.Person.Id}/map";

    protected string RunHref(string? step = null) => $"desk/run/{Sc.Key}{(step is null ? "" : $"?step={step}")}";

    /// <summary>The workflow step a task's result belongs to.</summary>
    protected static string StepFor(string task) => task switch
    {
        "letter" or "close" => "close",
        "changenote" => "rules",
        _ => task,
    };

    public virtual void Dispose()
    {
        if (_watching is not null) _watching.Changed -= OnStateChanged;
        if (_watchingAll) Hub.Changed -= OnStateChanged;
        GC.SuppressFinalize(this);
    }
}

/// <summary>Text helpers for agent output on the desk.</summary>
public static partial class DeskText
{
    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    /// <summary>HTML-encoded text with **bold** spans.</summary>
    public static MarkupString Inline(string? text) =>
        new(Bold().Replace(WebUtility.HtmlEncode(text ?? ""), "<strong>$1</strong>"));

    /// <summary>Markdown (raw HTML disabled) for letters and notes.</summary>
    public static MarkupString Markdown(string? markdown) => new(MarkdownApi.ToHtml(markdown));

    public static string Plain(string? text) => Bold().Replace(text ?? "", "$1");

    /// <summary>"screen.genetic(specialist.pdf)" → ("screen.genetic", "(specialist.pdf)").</summary>
    public static (string Name, string Args) SplitCall(string display)
    {
        var i = display.IndexOf('(');
        return i <= 0 ? (display, "") : (display[..i], display[i..]);
    }

    public static string Ago(DateTimeOffset at) => DeskFmt.Stamp(at);

    /// <summary>"gpt-5.5 (Foundry)" → "gpt-5.5".</summary>
    public static string ModelName(string model) => model.Replace(" (Foundry)", "", StringComparison.Ordinal);

    /// <summary>Where an agent run ran: on Microsoft Foundry (a model call), or in the rules engine from the case's records.</summary>
    public static string RanOn(string mode) => mode == "live" ? "Microsoft Foundry" : "Rules engine";

    /// <summary>How a tool call was made, for the audit: by an agent through MCP, in an agent's tool plan, for an agent's prompt, or by a person or the workflow.</summary>
    public static string Via(string mode) => mode switch
    {
        "live" => "MCP",
        "offline" => "tool plan",
        "prefetch" => "for the prompt",
        "rules" => "rules studio",
        _ => mode,
    };

    public static string Cap(string s) => s.Length == 0 || char.IsUpper(s[0]) ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>"3 questions under the duty to take reasonable care", or the declaration that applied.</summary>
    public static string DisclosureLine(DeskScenario sc)
    {
        var d = sc.AlterationDisclosure;
        return IsReasonableCare(d)
            ? $"{DeskFmt.Plural(d.Questions, "question")} under the duty to take reasonable care"
            : $"{DeskFmt.Plural(d.Questions, "question")} · {d.Duty.ToLowerInvariant()}";
    }

    /// <summary>"reasonable care duty" or the declaration's own name, for the disclosure history.</summary>
    public static string DutyShort(DisclosureSet d) => IsReasonableCare(d) ? "reasonable care duty" : d.Duty.Split(" (")[0].ToLowerInvariant();

    private static bool IsReasonableCare(DisclosureSet d) => d.Duty.StartsWith("Reasonable care", StringComparison.OrdinalIgnoreCase);

    /// <summary>"Remove exclusion" → "remove".</summary>
    public static string Verb(string outcome) => outcome.Split(' ')[0].ToLowerInvariant();

    /// <summary>"NV-2012 · MSK-07" → "MSK-07".</summary>
    public static string RuleShort(string rule) => rule.Contains('·') ? rule.Split('·')[1].Trim() : rule;

    /// <summary>The first findings as one sentence: "Mechanical lumbar strain, 2011; one flare-up in 2019…".</summary>
    public static string Summary(ChainPayload c) =>
        string.Join("; ", c.Findings.Take(3).Select((f, i) => i == 0 || f.Text.Length < 2 || char.IsUpper(f.Text[1]) ? f.Text.TrimEnd('.') : char.ToLowerInvariant(f.Text[0]) + f.Text[1..].TrimEnd('.')));

    public static string Mark(string result) => result switch { "pass" => "✓", "warn" => "⚠", "fail" => "✕", _ => "" };

    public static string StateCss(StepState state) => state switch
    {
        StepState.Done => "done",
        StepState.Running => "running",
        StepState.Review or StepState.CoSign => "review",
        StepState.Returned => "returned",
        StepState.Locked => "locked",
        _ => "ready",
    };
}
