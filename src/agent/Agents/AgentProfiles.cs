namespace CaldovaUnderwriting.Agents;

/// <summary>
/// Static description of one underwriting agent and the person it supports.
/// Shared by the CLI publisher and the backend (navigation, agent pages, the
/// workbench and the metadata endpoint).
/// </summary>
/// <param name="Key">Route id and factory key, e.g. <c>intake</c>. The page lives at <c>/agents/{Key}</c>.</param>
/// <param name="AgentId">Foundry agent name, e.g. <c>uw-intake-agent</c>.</param>
/// <param name="Name">Agent name, e.g. "Intake &amp; Triage Agent".</param>
/// <param name="Persona">The person the agent supports, e.g. "Nadia".</param>
/// <param name="Role">That person's role, e.g. "New Business Officer".</param>
/// <param name="Department">Team, e.g. "Intake &amp; Triage".</param>
/// <param name="Stage">Lifecycle stage: Intake, Evidence, Assess, Decide, Issue, Assure or All stages.</param>
/// <param name="McpTools">MCP tools (server label <c>caldova-uw-mcp</c>) the agent may call.</param>
public record AgentProfile(
    string Key,
    string AgentId,
    string Name,
    string Persona,
    string Role,
    string Department,
    string Stage,
    string Icon,
    string Accent,
    string ConsoleColor,
    string Tagline,
    string Purpose,
    IReadOnlyList<string> Responsibilities,
    IReadOnlyList<string> McpTools);

/// <summary>
/// Caldova Life's underwriting agents: the team's nine, each supporting one
/// person, in the order a case flows through the workbench, and the five that
/// work beside Sophie and Grace on the underwriting desk.
/// </summary>
public static class AgentProfiles
{
    /// <summary>The underwriting lifecycle every case follows.</summary>
    public static IReadOnlyList<string> Lifecycle { get; } =
        ["Intake", "Evidence", "Assess", "Decide", "Issue", "Assure"];

    public static readonly AgentProfile Intake = new(
        Key: "intake",
        AgentId: "uw-intake-agent",
        Name: "Intake & Triage Agent",
        Persona: "Nadia",
        Role: "New Business Officer",
        Department: "Intake & Triage",
        Stage: "Intake",
        Icon: "📥",
        Accent: "#0ea5e9",
        ConsoleColor: "\u001b[36m",
        Tagline: "Every application in good order, matched to the customer and triaged in minutes.",
        Purpose: "Reads applications and alterations from the adviser portal and from scanned mail, runs the in-good-order checklist, matches the life insured in the customer master to total their existing cover, runs the automated underwriting rules and triages the case: straight-through (STP) or referred to the team.",
        Responsibilities: new[]
        {
            "Read e-applications, alterations and paper applications extracted by document capture (AI/OCR).",
            "Run the in-good-order checklist: declaration, duty of reasonable care, consents, adviser registration, payment and ownership.",
            "Match the life insured in the customer master and total every policy on the life, retail and group.",
            "Run the automated underwriting rules and explain each referral reason.",
            "Open the workflow case with its priority and service-level clock.",
        },
        McpTools: ["case_getApplication", "adviser_checkRegistration", "mdm_findCustomer", "rules_runAutomatedUnderwriting", "dataverse_query", "documents_list", "dataverse_create"]);

    public static readonly AgentProfile Evidence = new(
        Key: "evidence",
        AgentId: "uw-evidence-agent",
        Name: "Evidence & Follow-ups Agent",
        Persona: "Evan",
        Role: "Evidence & Follow-ups Coordinator",
        Department: "Evidence & Follow-ups",
        Stage: "Evidence",
        Icon: "📎",
        Accent: "#8b5cf6",
        ConsoleColor: "\u001b[35m",
        Tagline: "The right evidence, ordered once, chased on time and read the day it lands.",
        Purpose: "Works out which medical and financial evidence the case needs and why, orders it, chases GPs, pathology and advisers on Caldova Life's follow-up cadence, and reads returned reports as soon as document capture extracts them, flagging anything that doesn't match the application.",
        Responsibilities: new[]
        {
            "Apply the evidence requirements grid for age and total sum insured, plus disclosure triggers.",
            "Order GP reports, blood profiles, examinations and financial evidence.",
            "Chase on the follow-up cadence: provider reminder at day 3, adviser at day 7, team leader at day 14.",
            "Summarise the facts in returned evidence (AI/OCR extraction) for the underwriters.",
            "Flag inconsistencies with the application neutrally, for the adviser to clarify.",
        },
        McpTools: ["case_getApplication", "evidence_getRequirements", "evidence_chaseRequirement", "evidence_getDocument"]);

    public static readonly AgentProfile Medical = new(
        Key: "medical",
        AgentId: "uw-medical-agent",
        Name: "Medical Underwriting Agent",
        Persona: "Mira",
        Role: "Medical Underwriter",
        Department: "Medical Underwriting",
        Stage: "Assess",
        Icon: "🩺",
        Accent: "#10b981",
        ConsoleColor: "\u001b[32m",
        Tagline: "Every disclosure assessed against the manual, with the working shown.",
        Purpose: "Reads the health disclosures and the medical evidence, rates each impairment against Caldova Life's medical underwriting manual and proposes terms for each cover: standard, a loading, an exclusion, a postponement or a decline, with the review options.",
        Responsibilities: new[]
        {
            "Summarise the medical facts from the application, GP report, pathology and examination.",
            "Rate each impairment against the manual and combine the ratings for each cover.",
            "Propose terms per cover, keeping exclusions as narrow as the evidence allows.",
            "Set out when a loading or exclusion can be reviewed.",
            "Hand the senior underwriter the points that need judgement.",
        },
        McpTools: ["case_getApplication", "evidence_getDocument", "manual_rateImpairments"]);

    public static readonly AgentProfile Financial = new(
        Key: "financial",
        AgentId: "uw-financial-agent",
        Name: "Financial & Occupation Underwriting Agent",
        Persona: "Fiona",
        Role: "Financial & Occupation Underwriter",
        Department: "Financial & Occupation Underwriting",
        Stage: "Assess",
        Icon: "💼",
        Accent: "#f59e0b",
        ConsoleColor: "\u001b[33m",
        Tagline: "Cover that fits the income, the occupation and the business.",
        Purpose: "Checks that each sum insured is justified by income, age and existing cover, caps income protection at Caldova Life's issue limit, justifies business cover from valuations and financials, and classifies the occupation and pursuits.",
        Responsibilities: new[]
        {
            "Classify the occupation and check the cover options the class allows.",
            "Check each sum insured against the income multiple for the age, counting existing cover.",
            "Cap the income protection benefit at 70% of income and explain APRA's claim-time limits.",
            "Justify buy-sell and key person cover from the valuation and financial statements.",
            "Assess hazardous pursuits, residency and travel.",
        },
        McpTools: ["case_getApplication", "mdm_findCustomer", "evidence_getDocument", "manual_checkFinancials"]);

    public static readonly AgentProfile Reinsurance = new(
        Key: "reinsurance",
        AgentId: "uw-reinsurance-agent",
        Name: "Reinsurance Agent",
        Persona: "Rhys",
        Role: "Reinsurance Specialist",
        Department: "Reinsurance",
        Stage: "Assess",
        Icon: "🌐",
        Accent: "#6366f1",
        ConsoleColor: "\u001b[34m",
        Tagline: "Inside the treaty, or a facultative pack the reinsurer can say yes to.",
        Purpose: "Totals the sums insured on the life, checks them against the Southern Cross Re treaty's retention and automatic acceptance limits, and when a case is outside the treaty prepares and submits the facultative referral and reports the reinsurer's terms.",
        Responsibilities: new[]
        {
            "Total retail and group cover on the life for each benefit.",
            "Check Caldova Life's retention and the treaty's automatic acceptance limits.",
            "Prepare the facultative referral pack with only the information the reinsurer needs.",
            "Submit the referral through the reinsurer portal and report the response.",
            "Explain how the reinsurer's terms affect the decision.",
        },
        McpTools: ["mdm_findCustomer", "reinsurance_checkTreaty", "reinsurance_submitFacultative"]);

    public static readonly AgentProfile Decision = new(
        Key: "decision",
        AgentId: "uw-decision-agent",
        Name: "Decision Agent",
        Persona: "Sophie",
        Role: "Senior Underwriter",
        Department: "Underwriting Decisions",
        Stage: "Decide",
        Icon: "⚖️",
        Accent: "#ef4444",
        ConsoleColor: "\u001b[31m",
        Tagline: "One recommendation, clear reasons, and the right person to approve it.",
        Purpose: "Brings the intake, evidence, medical, financial and reinsurance findings together into one recommended decision for each cover, with reasons the client can understand, and checks the authority matrix to route it to the person who must approve it.",
        Responsibilities: new[]
        {
            "Consolidate the specialists' findings into terms for each cover.",
            "Write the reasons in plain English, as the Life Code expects.",
            "Check the authority matrix and name the approver.",
            "Confirm no genetic test results or unsupported factors were used.",
            "Put the recommendation in front of the human underwriter for approval.",
        },
        McpTools: ["manual_rateImpairments", "manual_checkFinancials", "reinsurance_checkTreaty", "decision_checkAuthority"]);

    public static readonly AgentProfile Issue = new(
        Key: "issue",
        AgentId: "uw-issue-agent",
        Name: "Policy Issue & Communications Agent",
        Persona: "Isla",
        Role: "Policy Issue & Communications Officer",
        Department: "Policy Issue & Communications",
        Stage: "Issue",
        Icon: "📜",
        Accent: "#14b8a6",
        ConsoleColor: "\u001b[96m",
        Tagline: "Approved terms issued in the policy system, and letters that explain them.",
        Purpose: "Once a person has approved the decision (or the case is inside the STP mandate), issues the policy or alteration in the policy administration system, generates the acceptance, counter-offer or postponement letter, tells the adviser through the portal and updates CRM.",
        Responsibilities: new[]
        {
            "Confirm the human approval (or the STP mandate) before anything is issued.",
            "Issue the policy or alteration in the policy administration system.",
            "Generate the letter: acceptance, counter-offer with reasons, postponement or decline.",
            "Tell the adviser through the portal and update CRM.",
            "Explain cooling-off, review dates and how to complain.",
        },
        McpTools: ["decision_getApprovalStatus", "policy_issue", "comms_generateLetter", "crm_updateCase", "adviser_checkRegistration", "dataverse_query", "admin_getPolicy", "admin_sendVariation"]);

    public static readonly AgentProfile Quality = new(
        Key: "quality",
        AgentId: "uw-quality-agent",
        Name: "Quality Assurance Agent",
        Persona: "Quinn",
        Role: "Underwriting Quality & Compliance Lead",
        Department: "Quality & Compliance",
        Stage: "Assure",
        Icon: "✅",
        Accent: "#22c55e",
        ConsoleColor: "\u001b[92m",
        Tagline: "Every decision checked against the manual, the authority matrix and the Code.",
        Purpose: "Reviews the case file and the audit trail after the decision: in good order, evidence matched to the grid, the manual applied consistently, authority respected, human approvals recorded, genetic information and unsupported factors excluded, health information minimised, and Code timeframes and reasons met.",
        Responsibilities: new[]
        {
            "Check the case file and the audit trail of every agent and system action.",
            "Confirm the manual and the authority matrix were applied.",
            "Check the Life Code commitments: timeframes, reasons and access to information.",
            "Check privacy, genetic-information and anti-discrimination guardrails.",
            "Score the case and write coaching notes for the team.",
        },
        McpTools: ["qa_getCaseFile", "decision_checkAuthority"]);

    public static readonly AgentProfile TeamLeader = new(
        Key: "team-leader",
        AgentId: "uw-team-leader-agent",
        Name: "Team Leader Agent",
        Persona: "Tessa",
        Role: "Underwriting Team Leader",
        Department: "Team Leader Office",
        Stage: "All stages",
        Icon: "🧭",
        Accent: "#64748b",
        ConsoleColor: "\u001b[37m",
        Tagline: "The right specialists on each case, and every clock in view.",
        Purpose: "Plans each referred case (which specialists, in what order, who approves) and watches the whole pipeline: STP rate, cases waiting on evidence, service-level clocks, approvals and quality results.",
        Responsibilities: new[]
        {
            "Plan each case after intake: route, specialists, priority and approver.",
            "Watch service-level clocks and outstanding evidence.",
            "Track the STP rate, cycle times and approvals waiting on people.",
            "Escalate aged follow-ups and reinsurance referrals.",
            "Feed quality findings back into coaching and the rules.",
        },
        McpTools: ["workbench_getPipeline", "rules_runAutomatedUnderwriting", "qa_getCaseFile"]);

    /// <summary>The underwriting team's nine agents, in workbench order.</summary>
    public static IReadOnlyList<AgentProfile> Team { get; } =
        [Intake, Evidence, Medical, Financial, Reinsurance, Decision, Issue, Quality, TeamLeader];

    // ── The underwriting desk (Northvale Life, with Caldova Life in view) ───

    public static readonly AgentProfile LinkFinding = new(
        Key: "link",
        AgentId: "uw-link-agent",
        Name: "Link-finding Agent",
        Persona: "Sophie",
        Role: "Senior Underwriter",
        Department: "Linked records",
        Stage: "Underwriting desk",
        Icon: "🔗",
        Accent: "#f97316",
        ConsoleColor: "\u001b[33m",
        Tagline: "Everything connected to one person, across both books — and why it matters, or doesn't.",
        Purpose: "Searches both books — Northvale Life and Caldova Life — for anything connected to the life insured: policies, applications, group cover, claims, advisers and family, and records that only look linked. Explains why each link matters and when it doesn't, takes total cover on the life from the rules engine, and drafts the note the underwriter shares with a linked case or team.",
        Responsibilities: new[]
        {
            "Search both books through the Dataverse tools, within the underwriter's security role.",
            "Take total life cover across both insurer entities from the rules engine — never add it up itself.",
            "Spot coordination issues — two requests for more cover at once, a claim in progress, the same condition rated in the other book — without assuming misrepresentation.",
            "Say plainly what doesn't matter: a closed claim, a restricted relative, a same-name record that's someone else.",
            "Draft the note the underwriter shares with the linked case or team.",
        },
        McpTools: ["dataverse_search", "dataverse_query", "rules_evaluate", "documents_list"]);

    public static readonly AgentProfile GeneticScreen = new(
        Key: "screen",
        AgentId: "uw-genetic-screen-agent",
        Name: "Genetic Screen Agent",
        Persona: "Quinn",
        Role: "Underwriting Quality & Compliance Lead",
        Department: "Genetic screen",
        Stage: "Underwriting desk",
        Icon: "🛡️",
        Accent: "#0891b2",
        ConsoleColor: "\u001b[36m",
        Tagline: "Genetic test content removed before anyone — person or agent — reads the file.",
        Purpose: "Screens every document that arrives on a case for predictive genetic test content before any person or agent reads it. The screen removes the content from the working copy, logs the redaction with an audit id and keeps the original in the secured store; the agent never sees what was withheld.",
        Responsibilities: new[]
        {
            "Screen every document on arrival, before review.",
            "Remove predictive genetic test content from the working copy and log the redaction.",
            "Keep the original unchanged in the secured store.",
            "Never read, describe or speculate about withheld content.",
            "Tell the underwriter exactly what was withheld, where, and the audit id.",
        },
        McpTools: ["documents_list", "screen_genetic"]);

    public static readonly AgentProfile EvidenceReasoning = new(
        Key: "reasoning",
        AgentId: "uw-reasoning-agent",
        Name: "Evidence Reasoning Agent",
        Persona: "Sophie",
        Role: "Senior Underwriter",
        Department: "Evidence reasoning",
        Stage: "Underwriting desk",
        Icon: "🧩",
        Accent: "#7c3aed",
        ConsoleColor: "\u001b[35m",
        Tagline: "Evidence → findings → the manual → a suggested outcome, every step cited.",
        Purpose: "For each decision item, lays out the chain from the screened evidence to findings to the manual rule to a suggested outcome, cites every step, checks the other book's rule for consistency and lists what would change the answer. For a contractual item it recommends the action and the exact tool calls the desk will make if the underwriter approves.",
        Responsibilities: new[]
        {
            "Read only screened evidence and claim summaries.",
            "Map findings to the manual of the book the policy belongs to, and check the other book's rule.",
            "Suggest an outcome with a confidence level, and list what would change it.",
            "Recommend actions on contractual items, with the tool calls they need.",
            "Record each recommendation for audit; the underwriter accepts or overrides it.",
        },
        McpTools: ["screen_genetic", "documents_read", "dataverse_query", "manual_lookup", "rules_evaluate", "dataverse_searchDecisions", "dataverse_create"]);

    public static readonly AgentProfile SimilarDecisions = new(
        Key: "similar",
        AgentId: "uw-similar-decisions-agent",
        Name: "Similar Decisions Agent",
        Persona: "Sophie",
        Role: "Senior Underwriter",
        Department: "Similar decisions",
        Stage: "Underwriting desk",
        Icon: "📚",
        Accent: "#db2777",
        ConsoleColor: "\u001b[95m",
        Tagline: "How cases like this usually go, across both books — and why the outliers differed.",
        Purpose: "Finds comparable past decisions across both books so the underwriter can see how such cases usually go, explains what makes them comparable, and names the outliers with the reason each went differently. Similar decisions inform; they don't decide.",
        Responsibilities: new[]
        {
            "Search past decisions in both books for comparable cases.",
            "Quote how they went, from the search's own counts.",
            "Explain the outliers, by case number.",
            "Help keep decisions consistent across underwriters and books.",
        },
        McpTools: ["dataverse_searchDecisions", "manual_lookup"]);

    public static readonly AgentProfile RulesAssistant = new(
        Key: "rules",
        AgentId: "uw-rules-agent",
        Name: "Rules Assistant Agent",
        Persona: "Grace",
        Role: "Rules Owner",
        Department: "Rules studio",
        Stage: "Rules studio",
        Icon: "📐",
        Accent: "#a16207",
        ConsoleColor: "\u001b[93m",
        Tagline: "Rule changes drafted, tested and run against open cases — then approved by people.",
        Purpose: "Helps the rules owner change underwriting rules that are stored as versioned data: reads the draft and the live version, runs the stored tests and the impact simulation against live cases, and drafts the change note for compliance, a version for advisers and the edge cases worth testing.",
        Responsibilities: new[]
        {
            "Read a draft rule version beside the live one and the other book's.",
            "Run the tests and the impact simulation, quoting their results.",
            "Draft the change note for compliance and a plain-English version for advisers.",
            "Suggest edge cases for the rules owner to review and add.",
        },
        McpTools: ["rules_getRuleSet", "rules_runTests", "rules_simulate", "manual_lookup"]);

    /// <summary>The agents on the underwriting desk ("AI that shows its working").</summary>
    public static IReadOnlyList<AgentProfile> Desk { get; } =
        [LinkFinding, GeneticScreen, EvidenceReasoning, SimilarDecisions, RulesAssistant];

    /// <summary>Every agent: the team's nine, then the desk's five.</summary>
    public static IReadOnlyList<AgentProfile> All { get; } = [.. Team, .. Desk];

    public static bool IsDesk(AgentProfile p) => p.Stage is "Underwriting desk" or "Rules studio";

    /// <summary>Find a profile by key or Foundry agent id.</summary>
    public static AgentProfile? Find(string? keyOrAgentId) =>
        All.FirstOrDefault(p =>
            string.Equals(p.Key, keyOrAgentId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.AgentId, keyOrAgentId, StringComparison.OrdinalIgnoreCase));
}
