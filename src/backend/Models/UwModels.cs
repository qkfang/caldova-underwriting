using System.Globalization;

namespace CaldovaUnderwriting.App.Models;

/// <summary>An adviser on Caldova Life's adviser register.</summary>
public record Adviser(
    string Id,
    string Name,
    string Practice,
    string Email,
    bool Registered,
    string RegistrationNote,
    string CommissionBasis);

/// <summary>The person whose life is insured, as captured on the application.</summary>
public record LifeInsured(
    string Name,
    string Gender,
    DateOnly DateOfBirth,
    int Age,
    string State,
    string Occupation,
    string Duties,
    string Employment,
    decimal AnnualIncome,
    decimal? PriorYearIncome,
    string IncomeBasis,
    int HeightCm,
    int WeightKg,
    string SmokerStatus,
    bool Smoker,
    int AlcoholStdDrinksPerWeek,
    string Pursuits,
    string Travel)
{
    public double Bmi => Math.Round(WeightKg / Math.Pow(HeightCm / 100.0, 2), 1);
    public bool SelfEmployed => Employment.StartsWith("Self-employed", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Business facts used for buy-sell and key person cover.</summary>
public record BusinessFacts(
    string Company,
    decimal Valuation,
    DateOnly ValuationDate,
    string Valuer,
    decimal OwnershipPct,
    decimal RemunerationPackage,
    string KeyPersonRole);

/// <summary>
/// One cover on the application. <c>Amount</c> is the sum insured (or the
/// monthly benefit for income protection) being applied for; for an increase it
/// is the new total and <c>ExistingAmount</c> the amount in force today.
/// </summary>
public record CoverRequest(
    string Cover,
    decimal Amount,
    string Terms,
    string Ownership,
    string Purpose = "Personal",
    decimal ExistingAmount = 0)
{
    public bool IsIncomeProtection => Cover.Contains("Income protection", StringComparison.OrdinalIgnoreCase);
    public bool IsIncrease => ExistingAmount > 0;
    public string Benefit => Cover switch
    {
        var c when c.Contains("TPD", StringComparison.OrdinalIgnoreCase) => "TPD",
        var c when c.Contains("Trauma", StringComparison.OrdinalIgnoreCase) => "Trauma",
        var c when c.Contains("Income protection", StringComparison.OrdinalIgnoreCase) => "IP",
        _ => "Life",
    };
}

/// <summary>A question on the application and the client's answer.</summary>
public record Disclosure(string Topic, string Question, string Answer, string Detail);

/// <summary>
/// A health or lifestyle fact the manual rates, with the values the rating
/// tables need (for example average blood pressure or months symptom-free).
/// </summary>
public record ImpairmentFact(
    string Code,
    string Label,
    string Facts,
    string Source,
    IReadOnlyDictionary<string, double>? Values = null)
{
    public double Value(string key, double fallback = 0) =>
        Values is not null && Values.TryGetValue(key, out var v) ? v : fallback;
}

public record ExistingCover(string Cover, decimal Amount);

/// <summary>A policy already in force on the life (from the customer master and policy admin).</summary>
public record ExistingPolicy(
    string PolicyNumber,
    string Product,
    string Owner,
    string Status,
    DateOnly Since,
    IReadOnlyList<ExistingCover> Covers,
    bool AlteredByThisCase = false);

/// <summary>A document in the archive, with the fields document capture (AI/OCR) extracted.</summary>
public record EvidenceDocument(
    string Id,
    string Type,
    string Title,
    string Channel,
    string Provider,
    DateOnly Received,
    IReadOnlyList<KeyValuePair<string, string>> Fields,
    string Summary,
    string ExtractionConfidence = "98%");

public record FollowUpNote(DateOnly Date, string Who, string Note);

/// <summary>An evidence requirement on the case and its follow-up history.</summary>
public record EvidenceItem(
    string Id,
    string Requirement,
    string Trigger,
    string Provider,
    DateOnly Ordered,
    DateOnly? Received,
    string? DocumentId,
    IReadOnlyList<FollowUpNote> FollowUps);

/// <summary>The reinsurer's answer to a facultative referral.</summary>
public record ReinsuranceResponse(
    string Reference,
    DateOnly Submitted,
    DateOnly Responded,
    string Underwriter,
    string Decision,
    string Conditions);

/// <summary>Where the scenario ends, used for the console's case list.</summary>
public record ScenarioOutcome(
    string Label,
    string Kind,
    string Summary,
    DateOnly DecisionDate,
    string Approver);

/// <summary>
/// One underwriting case: the application and everything the team needs to
/// underwrite it end to end. All people, businesses and figures are fictional.
/// </summary>
public record UwCase(
    string Key,
    string CaseNumber,
    string Title,
    string ShortTitle,
    string Icon,
    string Accent,
    string RequestType,
    string Channel,
    DateTime Lodged,
    DateOnly Signed,
    Adviser Adviser,
    LifeInsured Life,
    string PolicyOwner,
    string ScvId,
    string MdmMatch,
    BusinessFacts? Business,
    IReadOnlyList<CoverRequest> Covers,
    IReadOnlyList<Disclosure> Disclosures,
    IReadOnlyList<ImpairmentFact> Impairments,
    IReadOnlyList<ExistingPolicy> ExistingPolicies,
    IReadOnlyList<EvidenceDocument> Documents,
    IReadOnlyList<EvidenceItem> Evidence,
    ReinsuranceResponse? Reinsurance,
    decimal StandardAnnualPremium,
    decimal ProposedAnnualPremium,
    string NewPolicyNumber,
    string Story,
    string Flow,
    ScenarioOutcome Expected,
    IReadOnlyList<string> Clarifications)
{
    public bool IsIncrease => RequestType.StartsWith("Increase", StringComparison.OrdinalIgnoreCase);
    public bool IsPaper => Channel.StartsWith("Paper", StringComparison.OrdinalIgnoreCase);
    public string ClientName => Life.Name;
    public EvidenceDocument? Document(string id) => Documents.FirstOrDefault(d => d.Id == id);
}

/// <summary>Formatting helpers (Australian conventions).</summary>
public static class Fmt
{
    private static readonly CultureInfo Au = CultureInfo.GetCultureInfo("en-AU");

    public static string Money(decimal v) => v.ToString("$#,##0", Au);
    public static string Money2(decimal v) => v.ToString("$#,##0.00", Au);
    public static string Date(DateOnly d) => d.ToString("ddd d MMM yyyy", Au);
    public static string Date(DateTime d) => d.ToString("ddd d MMM yyyy, h:mm tt", Au);
    public static string Short(DateOnly d) => d.ToString("d MMM", Au);
    public static string Amount(CoverRequest c) => c.IsIncomeProtection ? $"{Money(c.Amount)} a month" : Money(c.Amount);
    public static string Amount(string cover, decimal amount) =>
        cover.Contains("Income protection", StringComparison.OrdinalIgnoreCase) ? $"{Money(amount)} a month" : Money(amount);
}
