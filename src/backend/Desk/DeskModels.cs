using System.Globalization;

namespace CaldovaUnderwriting.App.Desk;

// The underwriting desk ("one desk for two books"). Records shaped like the
// core data model of a headless CRM on Dataverse: people and cover, the
// underwriting case and its decision items, evidence, disclosure answers,
// decisions, redactions, rules as data and AI recommendations. Everything is
// fictional and simulated in memory.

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
    decimal Income, int CustomerSince, int HeightCm, decimal WeightKg, bool Restricted = false, string? Relationship = null);

public record DeskAdviser(string Id, string Name, string Practice, string Relationship);

public record DeskEmployer(string Id, string Name, int Since);

/// <summary>A term on a benefit, e.g. "+50% loading · BMI" (kind loading) or "Exclusion · lumbar spine" (kind exclusion).</summary>
public record TermTag(string Text, string Kind);

public record DeskBenefit(string Name, decimal SumInsured, IReadOnlyList<TermTag> Terms);

public record DeskPolicy(
    string Number, string Book, string Product, string Status, DateOnly Issued, string AdviserId, string InsuredId,
    IReadOnlyList<DeskBenefit> Benefits, string GioLimit, string GioTerms, string TreatyId, IReadOnlyList<string> BeneficiaryIds);

public record DeskApplication(
    string Number, string Book, string PersonId, decimal Life, string Status, string Route, DateOnly Lodged, string AdviserId, string TreatyId);

public record DeskGroupCover(string Id, string Book, string Fund, string PersonId, decimal DeathTpd, string Extra, int MemberSince, string EmployerId);

public record DeskClaim(string Id, string Book, string Type, int Year, string Status, string Duration, string Cause, string Visibility, string Summary);

public record DeskTreaty(string Id, string Name, string Book, string Reinsurer, decimal Retention, decimal AutoLimit, string Version);

public record DocPage(int Number, string Text);

/// <summary>A document on the case. Pages hold the original text, which stays in the secured store; tools only ever return the screened working copy.</summary>
public record DeskDocument(
    string Id, string FileName, string Title, string ShortName, string Type, string Source, DateOnly Received,
    IReadOnlyList<DocPage> Pages, bool Medical, string Summary);

/// <summary>One line of the adviser's request, split by intake into a decision item.</summary>
public record RequestLine(int N, string Title, string Kind, string Basis, string RuleSet, string Short);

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

public record LinkPayload(
    IReadOnlyList<TaggedLine> NeedToKnow, string LinkFound, string Suggested,
    IReadOnlyList<string> WhyItMatters, IReadOnlyList<string> WhyNot, string ExposureNote);

public record ActionPayload(string Recommendation, IReadOnlyList<CitedLine> Reasons, IReadOnlyList<string> PlannedCalls, string Confidence);

public record ChainEvidence(string DocumentId, string Label, string Note, bool Restricted);

public record ChainRule(string Rule, string Text);

public record ChainPayload(
    IReadOnlyList<ChainEvidence> Evidence, IReadOnlyList<CitedLine> Findings, ChainRule Manual, ChainRule? AlsoChecked,
    string Outcome, string Confidence, IReadOnlyList<string> WouldChange, string NoneFound);

public record LoadingPayload(string Suggestion, IReadOnlyList<CitedLine> Reasons, IReadOnlyList<string> WouldChange, string Confidence, ChainRule? AlsoChecked);

public record SimilarOutlier(string Case, string Why);

public record SimilarPayload(string Summary, string ComparableBecause, IReadOnlyList<SimilarOutlier> Outliers);

public record LetterPayload(string Markdown, string? VariationId);

public record ChangeNotePayload(string ChangeNote, string AdviserVersion, IReadOnlyList<string> EdgeCases, string ImpactSummary);

// ── Runtime records ──────────────────────────────────────────────────────────

/// <summary>A person's decision on a decision item, stored against the AI recommendation it agreed with or overrode.</summary>
public record ItemDecision(int N, string Outcome, string AiSuggestion, bool AgreesWithAi, string? Reason, string By, DateTimeOffset At, bool ReviewTask, string? AiRecommendationId);

public record DeskNote(string Id, string To, string Text, string By, DateTimeOffset At, string? AiRecommendationId);

public record Redaction(string AuditId, string DocumentId, string DocumentTitle, string FileName, int Page, string Category, int Passages, DateTimeOffset At, string By);

/// <summary>One MCP tool call (or a system call made on a person's approval), shown on screen and kept for audit.</summary>
public record ToolCall(long Seq, DateTimeOffset At, string Tool, string Display, string Result, string? RunId, string? AgentKey, string Mode, string Actor, bool Ok = true);

/// <summary>A rules engine run: which rule set and version, when, and the result.</summary>
public record EngineRunRecord(DateTimeOffset At, string RuleSet, string Version, string Summary, string By);

public record VariationRecord(string Id, DateTimeOffset At, string Summary, IReadOnlyList<string> Lines, string By);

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
    private static readonly CultureInfo Au = CultureInfo.GetCultureInfo("en-AU");
    private static readonly TimeZoneInfo Sydney = FindSydney();

    private static TimeZoneInfo FindSydney()
    {
        foreach (var id in new[] { "Australia/Sydney", "AUS Eastern Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        }
        return TimeZoneInfo.Utc;
    }

    public static string Money(decimal v) => v.ToString("$#,##0", Au);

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

    public static DateTimeOffset Local(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, Sydney);

    /// <summary>"25 Nov 14:05" in Sydney time.</summary>
    public static string Stamp(DateTimeOffset t) => Local(t).ToString("d MMM HH:mm", Au);

    public static string Time(DateTimeOffset t) => Local(t).ToString("HH:mm:ss", Au);
}
