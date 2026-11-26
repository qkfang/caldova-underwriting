using System.Collections.Concurrent;

namespace CaldovaUnderwriting.App.Services;

public record ApprovalRecord(string Approver, string Action, string Note, DateTimeOffset At, string Via)
{
    public bool Approved => Action == "approved";
}

public record IssueRecord(string Kind, IReadOnlyList<string> PolicyNumbers, DateOnly Effective, string Summary);

public record LetterRecord(string Id, string CaseNumber, string Type, string Recipient, string Title, string Markdown, DateTimeOffset Created)
{
    public string Url => $"/letters/{Id}";
}

public record ChaseRecord(string RequirementId, string Channel, string Note, DateTimeOffset At);

public record FacultativeRecord(string Reference, string Decision, string Conditions, string Underwriter, DateOnly Submitted, DateOnly Responded);

/// <summary>The mutable state of one case across the simulated systems.</summary>
public class CaseState
{
    public CaseState(string caseNumber) => CaseNumber = caseNumber;

    public string CaseNumber { get; }
    public string Status { get; set; } = "Lodged";
    public bool WorkflowOpened { get; set; }
    public ApprovalRecord? Approval { get; set; }
    public IssueRecord? Issue { get; set; }
    public FacultativeRecord? Facultative { get; set; }
    public List<ChaseRecord> Chases { get; } = new();
    public List<LetterRecord> Letters { get; } = new();
    public List<string> CrmNotes { get; } = new();
}

/// <summary>In-memory state for every case; reset when the workbench reruns a case.</summary>
public class CaseStateStore
{
    private readonly ConcurrentDictionary<string, CaseState> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, LetterRecord> _letters = new(StringComparer.OrdinalIgnoreCase);

    public CaseState Get(string caseNumber) => _states.GetOrAdd(caseNumber, n => new CaseState(n));

    public CaseState Reset(string caseNumber)
    {
        if (_states.TryGetValue(caseNumber, out var old))
            foreach (var l in old.Letters) _letters.TryRemove(l.Id, out _);
        var fresh = new CaseState(caseNumber);
        _states[caseNumber] = fresh;
        return fresh;
    }

    public void AddLetter(LetterRecord letter)
    {
        var state = Get(letter.CaseNumber);
        lock (state.Letters)
        {
            state.Letters.RemoveAll(l => l.Type == letter.Type && l.Recipient == letter.Recipient);
            state.Letters.Add(letter);
        }
        _letters[letter.Id] = letter;
    }

    public LetterRecord? Letter(string id) => _letters.TryGetValue(id, out var l) ? l : null;
}
