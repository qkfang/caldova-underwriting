using System.Collections.Concurrent;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// The Caldova Life systems the underwriting workbench integrates with. They are
/// simulated in this app (in memory) with the generic roles a life insurer's
/// landscape has; see docs/architecture.md.
/// </summary>
public static class Systems
{
    public const string AdviserPortal = "Adviser portal";
    public const string DocumentCapture = "Document capture (AI/OCR)";
    public const string RulesEngine = "Rules engine";
    public const string Workflow = "Workflow (BPM)";
    public const string PolicyAdmin = "Policy admin (PAS)";
    public const string CustomerMaster = "Customer master (MDM)";
    public const string Archive = "Document archive";
    public const string AdviserRegister = "Adviser register";
    public const string Reinsurer = "Reinsurer portal";
    public const string Correspondence = "Correspondence";
    public const string Crm = "CRM";
    public const string EventHub = "Event hub";
    public const string DataPlatform = "Data platform";
    public const string Workbench = "Underwriting workbench";

    public static readonly IReadOnlyList<(string Name, string Icon, string Role)> Catalog =
    [
        (AdviserPortal, "🖥️", "E-applications, alterations and underwriting follow-ups with advisers"),
        (DocumentCapture, "🧾", "Reads scanned mail and email attachments (AI/OCR), indexes them and opens cases"),
        (RulesEngine, "⚙️", "Automated underwriting: STP accept or refer, with the evidence each referral needs"),
        (Workflow, "🗂️", "Cases, tasks, follow-ups and service-level clocks"),
        (PolicyAdmin, "🏛️", "Policies in force, new business issue and alterations"),
        (CustomerMaster, "👤", "Single customer view: match and merge, cover across retail and group"),
        (Archive, "🗄️", "Applications, medical and financial evidence, letters"),
        (AdviserRegister, "🪪", "Adviser registration, authorisations and remuneration"),
        (Reinsurer, "🌐", "Facultative referrals to Southern Cross Re"),
        (Correspondence, "✉️", "Letters, emails and SMS from approved templates"),
        (Crm, "💬", "Case status for the contact centre, complaints"),
        (EventHub, "📡", "Publishes underwriting events for downstream systems"),
        (DataPlatform, "📊", "Reporting: STP rate, cycle times, quality results"),
        (Workbench, "🧠", "Foundry agents and their checks (treaty, authority)"),
    ];

    public static string Icon(string system) => Catalog.FirstOrDefault(s => s.Name == system).Icon ?? "🔗";
}

/// <summary>One system interaction, by an agent (through MCP) or by the workflow.</summary>
public record IntegrationEvent(
    long Seq,
    DateTimeOffset At,
    string CaseNumber,
    string System,
    string Operation,
    string Summary,
    string Actor,
    string Kind)
{
    public string Icon => Systems.Icon(System);
}

/// <summary>
/// Audit trail of every system interaction, per case. The workbench streams new
/// entries to the browser as they happen, so you can watch the agents (through
/// their MCP tool calls) and the workflow touch each system.
/// </summary>
public class IntegrationLog
{
    private long _seq;
    private readonly ConcurrentDictionary<string, List<IntegrationEvent>> _byCase = new(StringComparer.OrdinalIgnoreCase);

    public event Action<IntegrationEvent>? Logged;

    public IntegrationEvent Log(string caseNumber, string system, string operation, string summary, string actor = "Workflow", string kind = "read")
    {
        var e = new IntegrationEvent(Interlocked.Increment(ref _seq), DateTimeOffset.UtcNow, caseNumber, system, operation, summary, actor, kind);
        var list = _byCase.GetOrAdd(caseNumber, _ => new List<IntegrationEvent>());
        lock (list) list.Add(e);
        Logged?.Invoke(e);
        return e;
    }

    public IReadOnlyList<IntegrationEvent> ForCase(string caseNumber)
    {
        if (!_byCase.TryGetValue(caseNumber, out var list)) return [];
        lock (list) return list.ToList();
    }

    public void Reset(string caseNumber)
    {
        if (_byCase.TryGetValue(caseNumber, out var list))
            lock (list) list.Clear();
    }
}
