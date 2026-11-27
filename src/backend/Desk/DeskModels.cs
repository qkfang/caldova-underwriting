using System.Globalization;

namespace CaldovaUnderwriting.App.Desk;

// The underwriting desk: Northvale Life alterations and reinstatements, with
// the Caldova Life book in view. Records shaped like the core data model of a
// headless CRM on Dataverse: people and cover, the underwriting case and its
// decision items, evidence, disclosure answers, decisions, redactions, rules
// as data and AI recommendations. Everything is fictional and held in memory.

public static class Books
{
    /// <summary>The acquired book (closed to new business): Northvale Life policies, manual and treaty.</summary>
    public const string Northvale = "Northvale Life";

    /// <summary>The open book: Caldova Life new business, group cover and claims.</summary>
    public const string Caldova = "Caldova Life";

    public const string Group = "Caldova Group";
}

public record DeskPerson(
    string Id, string Name, string Initials, DateOnly DateOfBirth, string Suburb, string State, string Occupation,
    decimal Income, int CustomerSince, int HeightCm, decimal WeightKg, bool Restricted = false, string? Relationship = null,
    string He = "they", string His = "their")
{
    public string First => Name.Split(' ')[0];

    public string Him => He switch { "he" => "him", "she" => "her", _ => "them" };
}

public record DeskAdviser(string Id, string Name, string Practice, string Relationship, string Book = Books.Northvale);

public record DeskEmployer(string Id, string Name, int Since, string Kind = "Employer");

/// <summary>A term on a benefit, e.g. "+50% loading · BMI" (kind loading), "Exclusion · lumbar spine" (kind exclusion) or "Smoker rates" (kind rates).</summary>
public record TermTag(string Text, string Kind);

public record DeskBenefit(string Name, decimal SumInsured, IReadOnlyList<TermTag> Terms);

public record DeskPolicy(
    string Number, string Book, string Product, string Status, DateOnly Issued, string AdviserId, string InsuredId,
    IReadOnlyList<DeskBenefit> Benefits, string GioLimit, string GioTerms, string TreatyId, IReadOnlyList<string> BeneficiaryIds,
    string? StatusNote = null)
{
    public decimal Life => Benefits.FirstOrDefault(b => b.Name == "Life")?.SumInsured ?? 0m;
    public bool InForce => Status.Equals("In force", StringComparison.OrdinalIgnoreCase);

    /// <summary>The policy with one benefit's terms changed.</summary>
    public DeskPolicy WithTerms(Func<DeskBenefit, bool> which, Func<IReadOnlyList<TermTag>, IEnumerable<TermTag>> change) =>
        this with { Benefits = Benefits.Select(b => which(b) ? b with { Terms = change(b.Terms).ToList() } : b).ToList() };
}

public record DeskApplication(
    string Number, string Book, string PersonId, decimal Life, string Status, string Route, DateOnly Lodged, string AdviserId, string TreatyId,
    string? Cover = null)
{
    /// <summary>What the application asks for: "Life $750,000", or its cover when it isn't life cover (e.g. "Trauma $200,000").</summary>
    public string CoverText => Cover ?? $"Life {DeskFmt.Money(Life)}";

    public string CoverCompact => Cover ?? $"Life {DeskFmt.Compact(Life)}";
}

public record DeskGroupCover(string Id, string Book, string Fund, string PersonId, decimal DeathTpd, string Extra, int MemberSince, string EmployerId);

public record DeskClaim(string Id, string Book, string Type, int Year, string Status, string Duration, string Cause, string Visibility, string Summary)
{
    public bool Open => Status.Equals("Open", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Another policy on the same life in the other book (for example income protection), with its underwriting decision.</summary>
public record OtherPolicy(string Number, string Book, string Product, string Cover, string Status, DateOnly Issued, string Terms, string Summary, string? DecisionCase = null);

/// <summary>A record that matched on name only and turned out to be someone else: shown so the underwriter can rule it out, never linked.</summary>
public record PossibleMatch(string Id, string Name, string Born, string Place, string Book, string Record, string Verdict);

public record DeskTreaty(string Id, string Name, string Book, string Reinsurer, decimal Retention, decimal AutoLimit, string Version);

public record DocPage(int Number, string Text);

/// <summary>
/// A document on the case. Pages hold the original text, which stays in the
/// secured store; tools only ever return the screened working copy. Agents
/// cite pages as "<see cref="Cite"/> p.N".
/// </summary>
public record DeskDocument(
    string Id, string FileName, string Title, string ShortName, string Type, string Source, DateOnly Received,
    IReadOnlyList<DocPage> Pages, bool Medical, string Summary, string Cite);

public record DisclosureAnswer(string Question, string Answer);

public record DisclosureSet(string Title, DateOnly Date, string Duty, int Questions, string Note, IReadOnlyList<DisclosureAnswer> Answers);

/// <summary>A past underwriting decision, searched for similar decisions.</summary>
public record PastDecision(string Case, int Year, string Book, string Topic, string Outcome, string Summary);

/// <summary>An open case in the Northvale book, re-run by the rules studio's impact simulation.</summary>
public record OpenCase(string Case, string Life, int Age, decimal Income, decimal TotalLife);

/// <summary>A financial underwriting decision from the last 12 months, re-run by the simulation.</summary>
public record PastFinancialDecision(string Case, int Age, decimal Income, decimal TotalLife);

/// <summary>A rules test case stored as data. Expected is "Within" or "Over" the guideline.</summary>
public record RuleTestCase(string Id, string Name, int Age, decimal Income, decimal SecondIncome, decimal Policies, decimal Group, decimal Pending, string Expected, string Origin);

// ── AI payloads (what each agent returns, as the screens draw it) ────────────

public record TaggedLine(string Text, string? Tag);

public record CitedLine(string Text, IReadOnlyList<string> Cites);

public record ScreenedDoc(string DocumentId, string Title, int Redactions, IReadOnlyList<int> Pages, string Category);

public record ScreenPayload(string Banner, IReadOnlyList<ScreenedDoc> Documents);

public record IntakeItem(int N, string Title, string Kind, string Basis, string RuleSet);

public record IntakePayload(IReadOnlyList<IntakeItem> Items, string Note);

/// <summary>What the link-finding agent found. <see cref="Note"/> is the note it drafts for a linked record (empty when none needs one).</summary>
public record LinkPayload(
    IReadOnlyList<TaggedLine> NeedToKnow, string LinkFound, string Suggested,
    IReadOnlyList<string> WhyItMatters, IReadOnlyList<string> WhyNot, string Note);

/// <summary>The reasoning agent's recommended action on a contractual item. <see cref="Outcome"/> is the item's option it recommends.</summary>
public record ActionPayload(string Recommendation, IReadOnlyList<CitedLine> Reasons, IReadOnlyList<string> PlannedCalls, string Confidence, string? Outcome = null);

public record ChainEvidence(string DocumentId, string Label, string Note, bool Restricted);

public record ChainRule(string Rule, string Text);

public record ChainPayload(
    IReadOnlyList<ChainEvidence> Evidence, IReadOnlyList<CitedLine> Findings, ChainRule Manual, ChainRule? AlsoChecked,
    string Outcome, string Confidence, IReadOnlyList<string> WouldChange, string NoneFound);

public record SimilarOutlier(string Case, string Why);

public record SimilarPayload(string Summary, string ComparableBecause, IReadOnlyList<SimilarOutlier> Outliers);

public record LetterPayload(string Markdown, string? VariationId);

public record ChangeNotePayload(string ChangeNote, string AdviserVersion, IReadOnlyList<string> EdgeCases, string ImpactSummary);

// ── Runtime records ──────────────────────────────────────────────────────────

/// <summary>
/// A person's decision on a decision item, stored against the AI recommendation
/// it agreed with or overrode. When the outcome is above the decider's
/// authority it waits for a co-signature (<see cref="CoSignNeeded"/>).
/// </summary>
public record ItemDecision(
    int N, string Outcome, string AiSuggestion, bool AgreesWithAi, string? Reason, string By, DateTimeOffset At, bool ReviewTask, string? AiRecommendationId,
    bool Scripted = false, string? CoSignNeeded = null, string? CoSignWhy = null, string? CoSignedBy = null, DateTimeOffset? CoSignedAt = null)
{
    public bool AwaitingCoSign => CoSignNeeded is not null && CoSignedBy is null;
}

public record DeskNote(string Id, string To, string Text, string By, DateTimeOffset At, string? AiRecommendationId);

/// <summary>A task created by a decision: a review, a follow-up or a facultative referral.</summary>
public record DeskTask(string Id, string Kind, string Text, string By, DateTimeOffset At, int? Item = null);

public record Redaction(string AuditId, string DocumentId, string DocumentTitle, string FileName, int Page, string Category, int Passages, DateTimeOffset At, string By);

/// <summary>One MCP tool call (or a system call made on a person's approval), shown on screen and kept for audit.</summary>
public record ToolCall(long Seq, DateTimeOffset At, string Tool, string Display, string Result, string? RunId, string? AgentKey, string Mode, string Actor, bool Ok = true);

/// <summary>A rules engine run: which rule set and version, when, and the result.</summary>
public record EngineRunRecord(DateTimeOffset At, string RuleSet, string Version, string Summary, string By);

public record VariationRecord(string Id, DateTimeOffset At, string Summary, IReadOnlyList<string> Lines, string By);

/// <summary>A person's review of one step of the scenario: what they chose, why, and whether it came from the scenario's script.</summary>
public record StepReview(string StepId, string By, string Role, string Choice, string? Reason, DateTimeOffset At, bool Scripted, string? RecId, string? Feedback = null)
{
    public bool Returned => Choice == ReviewChoices.Returned;
}

public static class ReviewChoices
{
    public const string Returned = "Returned to the agent";
    public const string Confirmed = "Confirmed";
    public const string Shared = "Note shared";
    public const string NotShared = "Not shared";
    public const string Approved = "Approved";
    public const string Sent = "Sent for compliance review";
}

/// <summary>Something that happened in an agent run (queued, retried, response received…), for the session timeline.</summary>
public record RunEvent(DateTimeOffset At, string Kind, string Text);

/// <summary>One item of a Foundry response: an MCP call, a knowledge search, a web search or the message.</summary>
public record SessionItem(string Type, string Label);

/// <summary>What the guardrails checked on an AI result: figures, citations and planned calls.</summary>
public record GuardReport(IReadOnlyList<string> Figures, IReadOnlyList<string> Cites, IReadOnlyList<string> Calls);

public enum DeskStart
{
    /// <summary>Before the adviser's request arrives: no case, no agent work.</summary>
    Fresh,

    /// <summary>The request has arrived and the agents have worked it (offline results); nothing decided yet.</summary>
    Morning,
}

/// <summary>Formatting for the desk: AUD, dates like "Tue 24 Nov 2026", Sydney time.</summary>
public static class DeskFmt
{
    private static readonly CultureInfo Au = AuCulture();
    private static readonly TimeZoneInfo Sydney = FindSydney();

    /// <summary>en-AU, with three-letter month abbreviations throughout ("Jun", "Jul", "Sep" rather than "June", "July", "Sept").</summary>
    private static CultureInfo AuCulture()
    {
        var c = (CultureInfo)CultureInfo.GetCultureInfo("en-AU").Clone();
        string[] months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec", ""];
        c.DateTimeFormat.AbbreviatedMonthNames = months;
        c.DateTimeFormat.AbbreviatedMonthGenitiveNames = months;
        return CultureInfo.ReadOnly(c);
    }

    private static TimeZoneInfo FindSydney()
    {
        foreach (var id in new[] { "Australia/Sydney", "AUS Eastern Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        }
        return TimeZoneInfo.Utc;
    }

    public static string Money(decimal v) => v == decimal.Truncate(v) ? v.ToString("$#,##0", Au) : v.ToString("$#,##0.00", Au);

    /// <summary>"$2.46m", "$1.4m", "$435k", "$500k".</summary>
    public static string Compact(decimal v)
    {
        var sign = v < 0 ? "-" : "";
        v = Math.Abs(v);
        if (v >= 1_000_000m)
            return sign + "$" + Math.Round(v / 1_000_000m, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture) + "m";
        if (v >= 1_000m)
            return sign + "$" + Math.Round(v / 1_000m, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "k";
        return sign + v.ToString("$#,##0", Au);
    }

    public static string Date(DateOnly d) => d.ToString("ddd d MMM yyyy", Au);

    public static string Short(DateOnly d) => d.ToString("d MMM", Au);

    public static string ShortYear(DateOnly d) => d.ToString("d MMM yyyy", Au);

    public static string Month(DateOnly d) => d.ToString("MMM yyyy", Au);

    public static DateTimeOffset Local(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, Sydney);

    /// <summary>"25 Nov 14:05" in Sydney time.</summary>
    public static string Stamp(DateTimeOffset t) => Local(t).ToString("d MMM HH:mm", Au);

    public static string Time(DateTimeOffset t) => Local(t).ToString("HH:mm:ss", Au);

    public static string Seconds(TimeSpan t) => t.TotalSeconds < 10 ? $"{t.TotalSeconds:0.0} s" : $"{t.TotalSeconds:0} s";

    public static string Plural(int n, string one, string? many = null) => $"{n} {(n == 1 ? one : many ?? one + "s")}";
}
