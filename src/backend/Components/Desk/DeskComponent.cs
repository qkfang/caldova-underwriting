using System.Net;
using System.Text.RegularExpressions;
using CaldovaUnderwriting.App.Api;
using CaldovaUnderwriting.App.Desk;
using Microsoft.AspNetCore.Components;

namespace CaldovaUnderwriting.App.Components.Desk;

/// <summary>
/// Base for the desk's interactive screens and panels. The desk's state is
/// shared (agents work in the background, other people act on the case), so
/// every screen re-renders when it changes.
/// </summary>
public abstract class DeskComponent : ComponentBase, IDisposable
{
    [Inject] protected DeskState S { get; set; } = default!;
    [Inject] protected DeskActions Act { get; set; } = default!;
    [Inject] protected DeskAgentRunner Runner { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    private int _queued;
    private bool _subscribed;

    /// <summary>A message for the person (e.g. why an action was refused).</summary>
    protected string? Toast { get; set; }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender && !_subscribed)
        {
            S.Changed += OnStateChanged;
            _subscribed = true;
        }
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

    /// <summary>Shows the result of an action: null means it worked.</summary>
    protected void Report(string? refusal) => Toast = refusal;

    protected bool Live => Runner.LiveAvailable;

    protected bool Running(string task) => S.ActiveRun(task) is not null;

    protected static MarkupString Inline(string? text) => DeskText.Inline(text);

    public virtual void Dispose()
    {
        if (_subscribed) S.Changed -= OnStateChanged;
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
}
