namespace CaldovaUnderwriting.App.Desk;

public enum ItemKind
{
    /// <summary>A right the policy gives (an insurability option, reinstatement, reducing or cancelling cover): decided by its conditions.</summary>
    Contractual,

    /// <summary>An underwriting judgement on evidence (an exclusion, a loading, smoker status, occupation, pursuits).</summary>
    Judgement,
}

/// <summary>A person at Caldova Group who reviews agents' work or decides.</summary>
public record Reviewer(string Name, string Role, string Initials, string Level = "")
{
    public string First => Name.Split(' ')[0];
}

/// <summary>The people on the desk, and the authority each holds (see "Caldova Life — Underwriting authority matrix").</summary>
public static class People
{
    public static readonly Reviewer Sophie = new("Sophie Turner", "Senior Underwriter", "ST", "Senior Underwriter");
    public static readonly Reviewer Helen = new("Helen Zhao", "Chief Underwriter", "HZ", "Chief Underwriter");
    public static readonly Reviewer Nadia = new("Nadia Rahman", "New Business Officer", "NR");
    public static readonly Reviewer Isla = new("Isla Bennett", "Policy Issue & Communications Officer", "IB");
    public static readonly Reviewer Quinn = new("Quinn Harper", "Underwriting Quality & Compliance Lead", "QH");
    public static readonly Reviewer Grace = new("Grace Liu", "Rules Owner", "GL");

    public static int Rank(string? level) => level switch { "Chief Underwriter" => 3, "Senior Underwriter" => 2, _ => 1 };
}

/// <summary>
/// One outcome a person can choose on a decision item, and what it means: the
/// adviser letter's paragraph, the variation lines and the change to the policy,
/// the authority it needs, the calls the desk runs when it's decided and any
/// follow-up task.
/// </summary>
public record ItemOption(
    string Outcome,
    string Letter,
    IReadOnlyList<string> Variation,
    Func<DeskPolicy, DeskPolicy>? Apply = null,
    string Authority = "Underwriter",
    string? AuthorityWhy = null,
    IReadOnlyList<string>? Calls = null,
    string? FollowUp = null,
    Func<DeskState, bool>? Available = null)
{
    public bool IsAvailable(DeskState s) => Available?.Invoke(s) ?? true;
}

/// <summary>What the scenario's reviewer does at a step (used to pre-fill the review, and by a scripted end-to-end run).</summary>
public record ScriptedReview(string Choice, string? Reason = null, bool ReviewTask = false, bool CoSign = false, string? Note = null);

/// <summary>A "measure, then, now" row on a decision item's card.</summary>
public record FactRow(string Label, string Then, string Now);

/// <summary>A row of the evidence timeline on the decisions screen.</summary>
public record TimelineRow(string What, string Source, string Tone = "");

// ── Facts the rules engine reads ────────────────────────────────────────────

public record GioFacts(string Event, string Verb, DateOnly EventDate, string Evidence, decimal Requested);

public record ReinstatementFacts(DateOnly LapsedOn, string LapseReason, decimal ArrearsPaid, DateOnly ArrearsPaidOn, DateOnly StatementSigned, bool ClaimEventSinceLapse);

public record MskFacts(int LastEpisodeYear, int LastEpisodeMonth, bool CurrentTreatment, bool ImagingSince, bool FullDuties);

public record BuildFacts(decimal WeightAtIssue, DateOnly Measured, int MonthsSinceLoss);

public record SmokerFacts(DateOnly QuitDate, string Cotinine, DateOnly CotinineOn, bool NicotineSinceQuit);

public record BloodPressureFacts(int Systolic, int Diastolic, int Medications, bool OrganDamage, DateOnly Diagnosed);

public record DivingFacts(int DeepestBeforeM, int DeepestNowM, int RecreationalSince, bool Technical, bool Incidents);

public record AviationFacts(string Licence, DateOnly Licensed, int HoursAtIssue, int HoursNow, bool Aerobatics, bool Incidents);

public record MentalHealthFacts(string Condition, int Episodes, int EpisodeYear, DateOnly TreatmentEnded, bool TimeOffSince, bool Hospitalised, bool CurrentTreatment, bool FullDuties);

public record OccupationFacts(string From, string FromClass, string To, DateOnly StartedNewRole, int DeskPercent, bool ManualWork, bool EmployerConfirms);

public record DiabetesFacts(DateOnly Diagnosed, decimal HbA1cAtIssue, decimal HbA1cAverage, int MonthsUnder7, string Treatment, bool Insulin, bool Complications);

/// <summary>A request to reduce or cancel cover: which benefit, when the owner signed it, and when it would take effect.</summary>
public record AlterationFacts(string Change, string Benefit, decimal Amount, DateOnly Signed, DateOnly NextPremiumDue, string? InterestNoted = null);

/// <summary>One line of the request, split by intake into a decision item with its own rules, evidence and outcome.</summary>
public sealed record ScenarioItem
{
    public required int N { get; init; }
    public required string Title { get; init; }
    public required ItemKind Kind { get; init; }
    public required string Basis { get; init; }
    public required string RuleSet { get; init; }
    public required string Short { get; init; }
    public required IReadOnlyList<ItemOption> Options { get; init; }
    public required ScriptedReview Script { get; init; }

    /// <summary>Similar-decisions topic (see <see cref="DeskSeed.Topics"/>).</summary>
    public string Topic { get; init; } = "";

    /// <summary>Documents the reasoning agent reads (ids).</summary>
    public IReadOnlyList<string> Documents { get; init; } = [];

    /// <summary>Manual rules it looks up: this book's rule, then the other book's.</summary>
    public IReadOnlyList<string> Rules { get; init; } = [];

    public bool ReadsClaims { get; init; }
    public Func<DeskState, ActionPayload>? OfflineAction { get; init; }
    public Func<DeskState, ChainPayload>? OfflineChain { get; init; }
    public SimilarPayload? Similar { get; init; }
    public IReadOnlyList<FactRow> Facts { get; init; } = [];
    public string? FactsNote { get; init; }
    public string? FactsCite { get; init; }
    public IReadOnlyList<TimelineRow> Timeline { get; init; } = [];

    /// <summary>An optional review task the decider can create (label), with its variation line and letter sentence.</summary>
    public string? ReviewTask { get; init; }
    public string? ReviewTaskLine { get; init; }
    public string? ReviewTaskLetter { get; init; }

    public bool Contractual => Kind == ItemKind.Contractual;

    public ItemOption? Option(string? outcome) =>
        Options.FirstOrDefault(o => o.Outcome.Equals(outcome?.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>Where the link-finding agent's note goes, if a linked record needs to know.</summary>
public sealed record LinkTarget(string Record, string Label, string Audience);

/// <summary>
/// One case on the underwriting desk: a Northvale Life request on one person,
/// with everything linked to them in both books, the documents, the decision
/// items and their rules, the agents' offline results and the decisions the
/// people on the desk record when a run completes reviews automatically.
/// </summary>
public sealed class DeskScenario
{
    public required string Key { get; init; }

    /// <summary>A short summary of the request, for page titles and case pickers.</summary>
    public required string Title { get; init; }
    public required string RequestType { get; init; }
    public required string LinkFlag { get; init; }

    /// <summary>The intake agent's note on how the request splits into decisions with different rules.</summary>
    public required string IntakeNote { get; init; }

    public required string CaseNumber { get; init; }
    public required DateOnly Received { get; init; }
    public required DateTimeOffset ArrivedAt { get; init; }
    public required string AuditId { get; init; }

    public required DeskPerson Person { get; init; }
    public IReadOnlyList<DeskPerson> Related { get; init; } = [];
    public IReadOnlyList<PossibleMatch> PossibleMatches { get; init; } = [];
    public required DeskAdviser Adviser { get; init; }
    public IReadOnlyList<DeskAdviser> OtherAdvisers { get; init; } = [];
    public DeskEmployer? Employer { get; init; }

    public required DeskPolicy Policy { get; init; }
    public IReadOnlyList<DeskApplication> Applications { get; init; } = [];
    public IReadOnlyList<DeskGroupCover> GroupCovers { get; init; } = [];
    public IReadOnlyList<DeskClaim> Claims { get; init; } = [];
    public IReadOnlyList<OtherPolicy> OtherPolicies { get; init; } = [];

    public required IReadOnlyList<ScenarioItem> Items { get; init; }
    public required IReadOnlyList<DeskDocument> Documents { get; init; }
    public required DisclosureSet OriginalDisclosure { get; init; }
    public required DisclosureSet AlterationDisclosure { get; init; }

    public GioFacts? Gio { get; init; }
    public ReinstatementFacts? Reinstatement { get; init; }
    public AlterationFacts? Alteration { get; init; }
    public MskFacts? Msk { get; init; }
    public BuildFacts? Build { get; init; }
    public SmokerFacts? Smoker { get; init; }
    public BloodPressureFacts? BloodPressure { get; init; }
    public DivingFacts? Diving { get; init; }
    public AviationFacts? Aviation { get; init; }
    public MentalHealthFacts? MentalHealth { get; init; }
    public OccupationFacts? Occupation { get; init; }
    public DiabetesFacts? Diabetes { get; init; }

    public required Func<DeskState, LinkPayload> OfflineLink { get; init; }
    public LinkTarget? NoteTo { get; init; }

    /// <summary>The link review: "Share" the note, or "Confirm" what matters.</summary>
    public required string LinkScript { get; init; }

    /// <summary>The case exposes a rules gap, and the walkthrough ends in the rules studio.</summary>
    public bool RulesChange { get; init; }

    /// <summary>
    /// Where the case stands at the start of the day. Null: the agents' first results are in and nothing is
    /// reviewed (intake waits for confirmation). A step id ("link", "item1"): the earlier reviews are done and
    /// the case waits at that step. "cosign:item1": the item is decided and waits for the co-signature.
    /// "closed": the variation is sent and the letter approved.
    /// </summary>
    public string? StartsAt { get; init; }

    /// <summary>Record amounts the agents may quote that the rules engine doesn't produce (premiums paid, monthly benefits).</summary>
    public IReadOnlyList<decimal> ExtraAmounts { get; init; } = [];

    /// <summary>The admin system's id for this case's variation.</summary>
    public required string VariationId { get; init; }

    /// <summary>First AI recommendation number on the case (recommendations are numbered #55101, #55102…).</summary>
    public int RecBase { get; init; } = 55100;

    /// <summary>The offline letter's closing paragraph, when the standard one (premium from the next anniversary, health questions) doesn't fit.</summary>
    public Func<DeskState, string>? LetterClose { get; init; }

    public ScenarioItem Item(int n) => Items.First(i => i.N == n);

    public ScenarioItem? ItemOrNull(int n) => Items.FirstOrDefault(i => i.N == n);

    public int Age => DeskRules.AgeAt(Person.DateOfBirth, Received);

    public DateOnly NextAnniversary
    {
        get
        {
            var d = new DateOnly(Received.Year, Policy.Issued.Month, Policy.Issued.Day);
            return d <= Received ? d.AddYears(1) : d;
        }
    }

    public DeskDocument Document(string idOrName) =>
        DocumentOrNull(idOrName) ?? throw new ArgumentException($"No document '{idOrName}' on {CaseNumber}.");

    public DeskDocument? DocumentOrNull(string? idOrName) =>
        string.IsNullOrWhiteSpace(idOrName) ? null : Documents.FirstOrDefault(d =>
            d.Id.Equals(idOrName.Trim(), StringComparison.OrdinalIgnoreCase) ||
            d.FileName.Equals(idOrName.Trim(), StringComparison.OrdinalIgnoreCase) ||
            d.ShortName.Equals(idOrName.Trim(), StringComparison.OrdinalIgnoreCase) ||
            d.Cite.Equals(idOrName.Trim(), StringComparison.OrdinalIgnoreCase));

    public DeskAdviser? AdviserById(string id) =>
        new[] { Adviser }.Concat(OtherAdvisers).FirstOrDefault(a => a.Id == id);

    /// <summary>Every record id on the case that an agent may cite.</summary>
    public IEnumerable<string> RecordIds =>
        new[] { CaseNumber, Policy.Number, AuditId, Policy.TreatyId, DeskSeed.TreatyCaldova.Id }
            .Concat(Applications.Select(a => a.Number))
            .Concat(GroupCovers.Select(g => g.Id))
            .Concat(Claims.Select(c => c.Id))
            .Concat(OtherPolicies.Select(o => o.Number))
            .Concat(OtherPolicies.Where(o => o.DecisionCase is not null).Select(o => o.DecisionCase!))
            .Concat(PossibleMatches.Select(m => m.Id))
            .Concat(new[] { Adviser.Id }.Concat(OtherAdvisers.Select(a => a.Id)));

    /// <summary>Matches a route value: the scenario key, case number, person id or policy number.</summary>
    public bool Matches(string? value) =>
        !string.IsNullOrWhiteSpace(value) && new[] { Key, CaseNumber, Person.Id, Policy.Number }.Any(v => v.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
}
