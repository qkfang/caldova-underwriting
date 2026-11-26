using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Server;
using CaldovaUnderwriting.App.Models;
using CaldovaUnderwriting.App.Services;

namespace CaldovaUnderwriting.App.Mcp;

/// <summary>
/// MCP tools served at <c>/mcp</c> (server label <c>caldova-uw-mcp</c>) that the
/// Foundry underwriting agents call. Each tool reaches one of Caldova Life's
/// simulated systems through <see cref="CaldovaSystems"/>, which records the
/// interaction in the case's audit trail so the workbench can show it live.
/// Every agent is limited to the tools its role needs (AgentProfiles.McpTools).
/// </summary>
[McpServerToolType]
public class UnderwritingMcpTools
{
    
    internal static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly CaldovaSystems _systems;
    private readonly IConfiguration _configuration;

    public UnderwritingMcpTools(CaldovaSystems systems, IConfiguration configuration)
    {
        _systems = systems;
        _configuration = configuration;
    }

    [McpServerTool(Name = "case_getApplication"),
     Description("Get the application on an underwriting case from the adviser portal (or document capture for paper forms): channel, life insured (age, occupation, income, height and weight, smoking, pursuits, travel), policy owner, business facts, covers and sums insured, every disclosure question and answer, and the in-good-order items.")]
    public string GetApplication([Description("Case number, e.g. UW-20261117-NB002")] string caseNumber) =>
        Run(caseNumber, "case_getApplication", (c, actor) => _systems.GetApplication(c, actor));

    [McpServerTool(Name = "mdm_findCustomer"),
     Description("Match the life insured in the customer master (single customer view) and list every Caldova Life policy on the life from policy admin, retail and group, with the totals on the life for life, TPD, trauma and income protection (existing cover this case doesn't change plus the cover applied for).")]
    public string FindCustomer([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "mdm_findCustomer", (c, actor) => _systems.FindCustomer(c, actor));

    [McpServerTool(Name = "adviser_checkRegistration"),
     Description("Check the adviser on the adviser register: registration, authorisations and commission basis (Life Insurance Framework caps).")]
    public string CheckAdviser([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "adviser_checkRegistration", (c, actor) => _systems.CheckAdviser(c, actor));

    [McpServerTool(Name = "rules_runAutomatedUnderwriting"),
     Description("Run Caldova Life's automated underwriting rules (the STP mandate) on the case. Returns 'STP accept — standard rates' or 'Refer to underwriting' with every mandate check, each referral reason, and the evidence the grid requires.")]
    public string RunRules([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "rules_runAutomatedUnderwriting", (c, actor) => _systems.RunRules(c, actor));

    [McpServerTool(Name = "evidence_getRequirements"),
     Description("List the evidence requirements on the case with why each is needed (grid band or disclosure trigger), the provider, the dates ordered and received, business days taken, and the follow-up history.")]
    public string GetRequirements([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "evidence_getRequirements", (c, actor) => _systems.GetRequirements(c, actor));

    [McpServerTool(Name = "evidence_chaseRequirement"),
     Description("Record a follow-up on an evidence requirement and send the reminder through correspondence (only if it is still outstanding).")]
    public string ChaseRequirement(
        [Description("Case number")] string caseNumber,
        [Description("Requirement id from evidence_getRequirements, e.g. REQ-2")] string requirementId,
        [Description("Channel: email, phone, portal or SMS")] string channel = "email") =>
        Run(caseNumber, "evidence_chaseRequirement", (c, actor) => _systems.ChaseRequirement(c, requirementId, channel, actor));

    [McpServerTool(Name = "evidence_getDocument"),
     Description("Get evidence documents from the document archive with the fields document capture (AI/OCR) extracted: GP report (PMAR), pathology, medical examination, ECG, questionnaires, tax returns, financial statements, valuations, scanned application forms. Use a type such as 'GP report', 'pathology', 'financial', 'examination', a document id, or 'all'.")]
    public string GetDocument(
        [Description("Case number")] string caseNumber,
        [Description("Document type, id, or 'all'")] string documentType = "all") =>
        Run(caseNumber, "evidence_getDocument", (c, actor) => _systems.GetDocument(c, documentType, actor));

    [McpServerTool(Name = "manual_rateImpairments"),
     Description("Rate each disclosed impairment against Caldova Life's medical underwriting manual: the facts, the manual band, the rating for each benefit (life, TPD, trauma, income protection), the combined terms per benefit (loading %, per mille, exclusions, postpone), the rate basis (smoker or non-smoker) and the review options.")]
    public string RateImpairments([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "manual_rateImpairments", (c, actor) => _systems.RateImpairments(c, actor));

    [McpServerTool(Name = "manual_checkFinancials"),
     Description("Check financial and occupation underwriting: occupation class and what it allows, each sum insured against its limit (income multiple for the age counting existing cover, trauma limit, income protection issue limit of 70% of income ÷ 12, buy-sell share of valuation, key person 5 × package), adjustments, and notes on income protection, business cover and pursuits.")]
    public string CheckFinancials([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "manual_checkFinancials", (c, actor) => _systems.CheckFinancials(c, actor));

    [McpServerTool(Name = "reinsurance_checkTreaty"),
     Description("Check the totals on the life against the Southern Cross Re treaty: per benefit existing, requested, total, Caldova Life's retention, the amount ceded, the automatic acceptance limit, and whether facultative referral is required (and why).")]
    public string CheckTreaty([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "reinsurance_checkTreaty", (c, actor) => _systems.CheckTreaty(c, actor));

    [McpServerTool(Name = "reinsurance_submitFacultative"),
     Description("Submit a facultative referral to Southern Cross Re through the reinsurer portal with a short case summary, and return the reinsurer's reference, decision and conditions. Only submits when the case is outside the treaty.")]
    public string SubmitFacultative(
        [Description("Case number")] string caseNumber,
        [Description("Short referral summary: sums insured, evidence held and Caldova Life's proposed terms (no unnecessary personal detail)")] string summary) =>
        Run(caseNumber, "reinsurance_submitFacultative", (c, actor) => _systems.SubmitFacultative(c, summary, actor));

    [McpServerTool(Name = "decision_checkAuthority"),
     Description("Check Caldova Life's underwriting authority matrix for the recommended decision on the case: the level required (STP mandate, Underwriter, Senior Underwriter, Chief Underwriter), the approver and why, and the matrix limits.")]
    public string CheckAuthority([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "decision_checkAuthority", (c, actor) => _systems.CheckAuthority(c, actor));

    [McpServerTool(Name = "decision_getApprovalStatus"),
     Description("Get the human approval status of the decision on the case: whether it is approved (or inside the STP mandate), by whom, any note, and the approver required.")]
    public string GetApprovalStatus([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "decision_getApprovalStatus", (c, actor) => _systems.GetApprovalStatus(c, actor));

    [McpServerTool(Name = "policy_issue"),
     Description("Action the approved decision in policy admin: issue a new policy, apply an alteration, record a counter-offer pending the client's acceptance, or hold a postponed application. Refuses unless a person has approved the decision or the case is inside the STP mandate.")]
    public string IssuePolicy([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "policy_issue", (c, actor) => _systems.IssuePolicy(c, actor));

    [McpServerTool(Name = "comms_generateLetter"),
     Description("Generate the decision letter through correspondence and notify the adviser in the portal. Letter types: acceptance, counter-offer, alteration, postponement, decline, or 'auto' for the type the decision calls for. Returns the title, recipient and a link to the letter.")]
    public string GenerateLetter(
        [Description("Case number")] string caseNumber,
        [Description("Letter type or 'auto'")] string letterType = "auto") =>
        Run(caseNumber, "comms_generateLetter", (c, actor) =>
        {
            var letter = _systems.GenerateLetter(c, letterType, actor);
            return new { letter.Title, letter.Type, letter.Recipient, url = $"{BaseUrl()}{letter.Url}", relativeUrl = letter.Url };
        });

    [McpServerTool(Name = "crm_updateCase"),
     Description("Update the case status in CRM so the contact centre can see it, with a short note (no health detail).")]
    public string UpdateCrm(
        [Description("Case number")] string caseNumber,
        [Description("Status, e.g. 'Policy issued', 'Counter-offer sent', 'Postponed'")] string status,
        [Description("Short note, no health detail")] string note = "") =>
        Run(caseNumber, "crm_updateCase", (c, actor) => _systems.UpdateCrm(c, status, note, actor));

    [McpServerTool(Name = "qa_getCaseFile"),
     Description("Get the full case file for quality assurance: application facts, evidence and follow-ups, clarifications, the recommendation and reasons, authority, the human approval, what was issued, letters, facultative referral, CRM notes and the audit trail of every agent and system action.")]
    public string GetCaseFile([Description("Case number")] string caseNumber) =>
        Run(caseNumber, "qa_getCaseFile", (c, actor) => _systems.GetCaseFile(c, actor));

    [McpServerTool(Name = "workbench_getPipeline"),
     Description("Get the underwriting team's pipeline: every case with its path (STP or referred), status, evidence received, facultative flag, approver and business days open, and the STP rate.")]
    public string GetPipeline() => Serialize(_systems.GetPipeline("MCP:workbench_getPipeline"));

    private string Run(string caseNumber, string tool, Func<UwCase, string, object> action)
    {
        var c = CaldovaSystems.Find(caseNumber);
        if (c is null)
            return Serialize(new { error = $"Case '{caseNumber}' not found. Cases: {string.Join(", ", ScenarioCases.All.Select(x => x.CaseNumber))}." });
        try
        {
            return Serialize(action(c, $"MCP:{tool}"));
        }
        catch (Exception ex)
        {
            return Serialize(new { error = ex.Message });
        }
    }

    private string BaseUrl() =>
        (new[] { _configuration["APP_BASE_URL"], _configuration["APP_MCP_URL"] }.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))
         ?? "http://localhost:5212").Trim().TrimEnd('/');

    internal static string Serialize(object value) => JsonSerializer.Serialize(value, JsonOpts);
}
