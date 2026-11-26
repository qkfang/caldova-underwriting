using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// Simulated Caldova Life systems. Every operation reads or changes the case
/// state and records an <see cref="IntegrationEvent"/>, whether it was called
/// by a Foundry agent through an MCP tool or by the workbench workflow. The
/// results are plain objects that the MCP tools serialise to JSON.
/// </summary>
public class CaldovaSystems
{
    private readonly IntegrationLog _log;
    private readonly CaseStateStore _states;

    public CaldovaSystems(IntegrationLog log, CaseStateStore states)
    {
        _log = log;
        _states = states;
    }

    public IntegrationLog Log => _log;
    public CaseStateStore States => _states;

    public static UwCase? Find(string? caseNumber) => ScenarioCases.Find(caseNumber);

    /// <summary>Clears the case's state and audit trail so the workbench can run it again.</summary>
    public void ResetCase(string caseNumber)
    {
        _states.Reset(caseNumber);
        _log.Reset(caseNumber);
    }

    // ── Adviser portal / document capture ───────────────────────────────────
    public object GetApplication(UwCase c, string actor)
    {
        var yes = c.Disclosures.Count(d => d.Answer != "No");
        _log.Log(c.CaseNumber, c.IsPaper ? Systems.DocumentCapture : Systems.AdviserPortal, "Get application",
            $"{c.Channel}: {c.Covers.Count} covers, {yes} disclosure{(yes == 1 ? "" : "s")} to consider", actor);
        return new
        {
            caseNumber = c.CaseNumber,
            requestType = c.RequestType,
            channel = c.Channel,
            lodged = Fmt.Date(c.Lodged),
            signed = Fmt.Date(c.Signed),
            adviser = new { c.Adviser.Id, c.Adviser.Name, c.Adviser.Practice },
            lifeInsured = new
            {
                c.Life.Name, c.Life.Gender, dateOfBirth = Fmt.Date(c.Life.DateOfBirth), c.Life.Age, c.Life.State,
                c.Life.Occupation, c.Life.Duties, c.Life.Employment,
                annualIncome = Fmt.Money(c.Life.AnnualIncome), incomeBasis = c.Life.IncomeBasis,
                priorYearIncome = c.Life.PriorYearIncome is { } p ? Fmt.Money(p) : null,
                height = $"{c.Life.HeightCm} cm", weight = $"{c.Life.WeightKg} kg", bmi = c.Life.Bmi,
                smokerStatus = c.Life.SmokerStatus, alcohol = $"{c.Life.AlcoholStdDrinksPerWeek} standard drinks a week",
                c.Life.Pursuits, c.Life.Travel,
            },
            policyOwner = c.PolicyOwner,
            business = c.Business is null ? null : new
            {
                c.Business.Company, valuation = Fmt.Money(c.Business.Valuation), valuationDate = Fmt.Date(c.Business.ValuationDate),
                c.Business.Valuer, ownership = $"{c.Business.OwnershipPct:0}%", remunerationPackage = Fmt.Money(c.Business.RemunerationPackage),
                c.Business.KeyPersonRole,
            },
            covers = c.Covers.Select(cv => new
            {
                cover = cv.Cover, amount = Fmt.Amount(cv), cv.Terms, cv.Ownership, cv.Purpose,
                existingAmount = cv.ExistingAmount > 0 ? Fmt.Amount(cv.Cover, cv.ExistingAmount) : null,
            }),
            disclosures = c.Disclosures.Select(d => new { d.Topic, d.Question, d.Answer, d.Detail }),
            inGoodOrder = new
            {
                declarationSigned = Fmt.Date(c.Signed),
                dutyOfReasonableCare = c.IsPaper ? "Acknowledged — initialled on page 3 of the paper form" : "Explained on screen before the health questions and acknowledged",
                privacyAndHealthConsent = "Given, with authority to obtain medical reports",
                premiumPayment = "Direct debit authority on file",
                ownershipAndNominations = c.PolicyOwner,
                replacementOfCover = c.IsIncrease ? "Not applicable (increase on an existing policy)" : "No existing cover being replaced",
                extraction = c.IsPaper ? c.Documents.FirstOrDefault(d => d.Type == "Application form")?.ExtractionConfidence : null,
            },
        };
    }

    // ── Customer master + policy admin ───────────────────────────────────────
    public object FindCustomer(UwCase c, string actor)
    {
        _log.Log(c.CaseNumber, Systems.CustomerMaster, "Match customer",
            $"{c.Life.Name}, born {Fmt.Date(c.Life.DateOfBirth)} → {c.MdmMatch}", actor);
        var inForce = c.ExistingPolicies.Where(p => p.Status == "In force").ToList();
        _log.Log(c.CaseNumber, Systems.PolicyAdmin, "Policies in force",
            inForce.Count == 0 ? $"No cover in force on {c.ScvId}" : $"{inForce.Count} polic{(inForce.Count == 1 ? "y" : "ies")} in force on {c.ScvId}: " + string.Join("; ", inForce.Select(p => $"{p.PolicyNumber} ({string.Join(", ", p.Covers.Select(cv => $"{cv.Cover} {Fmt.Money(cv.Amount)}"))})")),
            actor);
        return new
        {
            scvId = c.ScvId,
            match = c.MdmMatch,
            existingPolicies = c.ExistingPolicies.Select(p => new
            {
                p.PolicyNumber, p.Product, p.Owner, p.Status, since = Fmt.Date(p.Since),
                covers = p.Covers.Select(cv => new { cv.Cover, amount = Fmt.Money(cv.Amount) }),
                changedByThisCase = p.AlteredByThisCase,
            }),
            totalsOnTheLife = new[] { "Life", "TPD", "Trauma", "IP" }
                .Select(b => new
                {
                    benefit = UnderwritingManual.Label(b),
                    existingNotChanged = Fmt.Amount(b == "IP" ? "Income protection" : b, UnderwritingManual.ExistingOther(c, b)),
                    applyingFor = Fmt.Amount(b == "IP" ? "Income protection" : b, UnderwritingManual.Requested(c, b)),
                    total = Fmt.Amount(b == "IP" ? "Income protection" : b, UnderwritingManual.TotalOnLife(c, b)),
                })
                .Where(t => t.total != "$0" && t.total != "$0 a month"),
        };
    }

    // ── Adviser register ─────────────────────────────────────────────────────
    public object CheckAdviser(UwCase c, string actor)
    {
        _log.Log(c.CaseNumber, Systems.AdviserRegister, "Check adviser",
            $"{c.Adviser.Name} ({c.Adviser.Id}, {c.Adviser.Practice}) — {(c.Adviser.Registered ? "registered" : "NOT registered")}", actor);
        return new
        {
            c.Adviser.Id, c.Adviser.Name, c.Adviser.Practice, c.Adviser.Email, c.Adviser.Registered,
            registration = c.Adviser.RegistrationNote,
            commission = c.Adviser.CommissionBasis,
            lifCaps = "Upfront up to 60% and ongoing up to 20% of premium (excl. GST); clawback 100% in year 1 and 60% in year 2",
        };
    }

    // ── Rules engine ─────────────────────────────────────────────────────────
    public RulesResult RunRules(UwCase c, string actor)
    {
        var r = UnderwritingManual.RunRulesEngine(c);
        _log.Log(c.CaseNumber, Systems.RulesEngine, "Automated underwriting",
            r.Stp ? "STP accept — every mandate check passed" : $"Refer — {r.ReferralReasons.Count} reason{(r.ReferralReasons.Count == 1 ? "" : "s")}: {string.Join("; ", r.ReferralReasons.Take(3))}{(r.ReferralReasons.Count > 3 ? "…" : "")}",
            actor);
        return r;
    }

    // ── Workflow ─────────────────────────────────────────────────────────────
    public void OpenWorkflowCase(UwCase c, RulesResult rules, string actor = "Workflow")
    {
        var state = _states.Get(c.CaseNumber);
        state.WorkflowOpened = true;
        state.Status = rules.Stp ? "STP — issuing" : "Referred — underwriting";
        _log.Log(c.CaseNumber, Systems.Workflow, "Open case",
            rules.Stp
                ? $"Case {c.CaseNumber} opened on the STP path"
                : $"Case {c.CaseNumber} opened — referred, priority {(c.IsIncrease || c.Covers.Any(cv => cv.Purpose != "Personal") ? "high" : "standard")}, decision due within 5 business days of the last evidence",
            actor, "write");
    }

    public object GetRequirements(UwCase c, string actor)
    {
        var grid = UnderwritingManual.EvidenceGrid(c);
        var state = _states.Get(c.CaseNumber);
        var received = c.Evidence.Count(e => e.Received is not null);
        _log.Log(c.CaseNumber, Systems.Workflow, "Get requirements",
            c.Evidence.Count == 0 ? "No evidence required" : $"{c.Evidence.Count} requirement{(c.Evidence.Count == 1 ? "" : "s")}, {received} received", actor);
        return new
        {
            caseNumber = c.CaseNumber,
            grid = grid.Select(g => new { g.Requirement, g.Trigger, g.Provider }),
            requirements = c.Evidence.Select(e => new
            {
                e.Id, e.Requirement, e.Trigger, e.Provider,
                ordered = Fmt.Date(e.Ordered),
                received = e.Received is { } r ? Fmt.Date(r) : null,
                businessDaysToReceive = e.Received is { } rr ? BusinessDays(e.Ordered, rr) : (int?)null,
                status = e.Received is null ? "Outstanding" : "Received",
                documentId = e.DocumentId,
                followUps = e.FollowUps.Select(f => new { date = Fmt.Date(f.Date), f.Who, f.Note })
                    .Concat(state.Chases.Where(ch => ch.RequirementId == e.Id).Select(ch => new { date = "Today", Who = "Evan's agent", Note = $"{ch.Channel}: {ch.Note}" })),
            }),
            followUpStandard = "Provider reminder at business day 3, adviser at day 7, team leader at day 14",
        };
    }

    public object ChaseRequirement(UwCase c, string requirementId, string channel, string actor)
    {
        var req = c.Evidence.FirstOrDefault(e => string.Equals(e.Id, requirementId, StringComparison.OrdinalIgnoreCase));
        if (req is null)
            return new { error = $"Requirement '{requirementId}' isn't on case {c.CaseNumber}. Use evidence_getRequirements for the ids." };
        var state = _states.Get(c.CaseNumber);
        var note = req.Received is null
            ? $"Reminder sent to {req.Provider}"
            : $"Already received on {Fmt.Date(req.Received.Value)} — no chase needed; receipt confirmed to the adviser";
        lock (state.Chases) state.Chases.Add(new ChaseRecord(req.Id, string.IsNullOrWhiteSpace(channel) ? "email" : channel, note, DateTimeOffset.UtcNow));
        _log.Log(c.CaseNumber, Systems.Workflow, "Follow-up", $"{req.Requirement}: {note}", actor, "write");
        if (req.Received is null)
            _log.Log(c.CaseNumber, Systems.Correspondence, "Send reminder", $"Reminder to {req.Provider} by {channel}", actor, "write");
        return new { requirement = req.Requirement, status = req.Received is null ? "Outstanding" : "Received", note };
    }

    // ── Document archive + document capture ─────────────────────────────────
    public object GetDocument(UwCase c, string documentType, string actor)
    {
        var q = (documentType ?? string.Empty).Trim();
        var docs = c.Documents.Where(d =>
                string.IsNullOrEmpty(q) || q.Equals("all", StringComparison.OrdinalIgnoreCase) ||
                d.Id.Equals(q, StringComparison.OrdinalIgnoreCase) ||
                d.Type.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (q.Contains("gp", StringComparison.OrdinalIgnoreCase) && d.Type == "GP report") ||
                (q.Contains("pmar", StringComparison.OrdinalIgnoreCase) && d.Type == "GP report") ||
                (q.Contains("blood", StringComparison.OrdinalIgnoreCase) && d.Type == "Pathology") ||
                (q.Contains("financ", StringComparison.OrdinalIgnoreCase) && (d.Type.Contains("Financial") || d.Type.Contains("valuation"))) ||
                (q.Contains("tax", StringComparison.OrdinalIgnoreCase) && d.Type.Contains("Financial")) ||
                (q.Contains("exam", StringComparison.OrdinalIgnoreCase) && d.Type.Contains("examination")))
            .ToList();
        if (docs.Count == 0)
        {
            _log.Log(c.CaseNumber, Systems.Archive, "Get document", $"No '{q}' document on file", actor);
            return new { caseNumber = c.CaseNumber, documents = Array.Empty<object>(), available = c.Documents.Select(d => new { d.Id, d.Type, d.Title }) };
        }
        foreach (var d in docs)
            _log.Log(c.CaseNumber, Systems.Archive, "Get document",
                $"{d.Title} (received {Fmt.Short(d.Received)} via {d.Channel}; {d.Fields.Count} fields extracted, {d.ExtractionConfidence})", actor);
        return new
        {
            caseNumber = c.CaseNumber,
            documents = docs.Select(d => new
            {
                d.Id, d.Type, d.Title, d.Channel, d.Provider, received = Fmt.Date(d.Received),
                extractionConfidence = d.ExtractionConfidence,
                fields = d.Fields.ToDictionary(f => f.Key, f => f.Value),
                d.Summary,
            }),
        };
    }

    /// <summary>Workflow step: evidence arriving through capture is extracted and archived.</summary>
    public void CaptureDocument(UwCase c, EvidenceDocument d, string actor = "Workflow")
    {
        if (d.Channel.Contains("capture", StringComparison.OrdinalIgnoreCase))
            _log.Log(c.CaseNumber, Systems.DocumentCapture, "Extract",
                $"{d.Title}: {d.Fields.Count} fields extracted ({d.ExtractionConfidence}) from {d.Channel.ToLowerInvariant()}", actor, "write");
        _log.Log(c.CaseNumber, Systems.Archive, "Index document", $"{d.Title} filed on {c.CaseNumber} ({Fmt.Short(d.Received)})", actor, "write");
    }

    // ── Underwriting manual ──────────────────────────────────────────────────
    public MedicalAssessment RateImpairments(UwCase c, string actor)
    {
        var m = UnderwritingManual.RateImpairments(c);
        _log.Log(c.CaseNumber, Systems.Workbench, "Medical manual",
            m.Impairments.Count == 0 ? "No impairments to rate" : string.Join("; ", m.Impairments.Select(i => $"{i.Impairment}: {i.ManualBand.Split(':').Last().Trim()}")), actor);
        return m;
    }

    public FinancialAssessment CheckFinancials(UwCase c, string actor)
    {
        var f = UnderwritingManual.CheckFinancials(c);
        _log.Log(c.CaseNumber, Systems.Workbench, "Financial manual",
            $"Occupation class {f.Occupation.Code}; " + (f.Adjustments.Count == 0 ? "all sums insured within limits" : string.Join("; ", f.Adjustments)), actor);
        return f;
    }

    // ── Reinsurance ───────────────────────────────────────────────────────────
    public TreatyCheck CheckTreaty(UwCase c, string actor)
    {
        var t = UnderwritingManual.CheckTreaty(c);
        _log.Log(c.CaseNumber, Systems.Workbench, "Treaty check",
            t.FacultativeRequired ? "Outside the Southern Cross Re treaty — " + string.Join("; ", t.Reasons) : "Inside the treaty's automatic acceptance limits", actor);
        return t;
    }

    public object SubmitFacultative(UwCase c, string summary, string actor)
    {
        var treaty = UnderwritingManual.CheckTreaty(c);
        if (!treaty.FacultativeRequired)
        {
            _log.Log(c.CaseNumber, Systems.Workbench, "Facultative referral", "Not needed — inside the treaty", actor);
            return new { submitted = false, reason = "The case is inside the treaty's automatic acceptance limits; no facultative referral is needed." };
        }
        var r = c.Reinsurance ?? new ReinsuranceResponse($"SCR-F-26-{Math.Abs(c.CaseNumber.GetHashCode()) % 9000 + 1000}",
            DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today).AddDays(3), "Southern Cross Re", "Pending", "Response due within 5 business days");
        var state = _states.Get(c.CaseNumber);
        state.Facultative = new FacultativeRecord(r.Reference, r.Decision, r.Conditions, r.Underwriter, r.Submitted, r.Responded);
        _log.Log(c.CaseNumber, Systems.Reinsurer, "Submit facultative",
            $"Referral {r.Reference} sent {Fmt.Short(r.Submitted)}: {Truncate(summary, 90)}", actor, "write");
        _log.Log(c.CaseNumber, Systems.Reinsurer, "Reinsurer response",
            $"{r.Underwriter}: {r.Decision} on {Fmt.Short(r.Responded)} — {r.Conditions}", "Southern Cross Re", "event");
        return new
        {
            submitted = true, reference = r.Reference, submittedOn = Fmt.Date(r.Submitted), respondedOn = Fmt.Date(r.Responded),
            businessDays = BusinessDays(r.Submitted, r.Responded), r.Underwriter, r.Decision, r.Conditions,
            reasons = treaty.Reasons,
        };
    }

    // ── Decision and approval ────────────────────────────────────────────────
    public Recommendation Recommend(UwCase c) => UnderwritingManual.Recommend(c);

    public AuthorityCheck CheckAuthority(UwCase c, string actor)
    {
        var r = UnderwritingManual.Recommend(c);
        _log.Log(c.CaseNumber, Systems.Workbench, "Authority check", $"{r.Authority.RequiredLevel} → {r.Authority.Approver}", actor);
        return r.Authority;
    }

    public ApprovalRecord RecordApproval(UwCase c, string approver, string action, string note, string via = "Workbench")
    {
        var state = _states.Get(c.CaseNumber);
        var record = new ApprovalRecord(approver, action, note, DateTimeOffset.UtcNow, via);
        state.Approval = record;
        state.Status = record.Approved ? "Decision approved" : "Returned to underwriter";
        _log.Log(c.CaseNumber, Systems.Workflow, record.Approved ? "Decision approved" : "Decision returned",
            $"{approver}: {(record.Approved ? "approved" : "returned for review")}{(string.IsNullOrWhiteSpace(note) ? "" : $" — {Truncate(note, 80)}")}", approver, "write");
        PublishEvent(c, record.Approved ? "uw.decision.approved" : "uw.decision.returned", approver);
        return record;
    }

    public object GetApprovalStatus(UwCase c, string actor)
    {
        var state = _states.Get(c.CaseNumber);
        var rec = UnderwritingManual.Recommend(c);
        _log.Log(c.CaseNumber, Systems.Workflow, "Approval status",
            state.Approval is { } a ? $"{(a.Approved ? "Approved" : "Returned")} by {a.Approver} ({a.Via})" : rec.Stp ? "STP mandate — no approval needed" : $"Waiting for {rec.Authority.Approver}", actor);
        return new
        {
            caseNumber = c.CaseNumber,
            stp = rec.Stp,
            approved = rec.Stp || state.Approval?.Approved == true,
            approver = state.Approval?.Approver ?? (rec.Stp ? "STP mandate (automated)" : null),
            action = state.Approval?.Action,
            note = state.Approval?.Note,
            requiredApprover = rec.Authority.Approver,
            outcome = rec.Outcome,
        };
    }

    // ── Policy admin ─────────────────────────────────────────────────────────
    public object IssuePolicy(UwCase c, string actor)
    {
        var state = _states.Get(c.CaseNumber);
        var rec = UnderwritingManual.Recommend(c);
        if (!rec.Stp && state.Approval?.Approved != true)
        {
            _log.Log(c.CaseNumber, Systems.PolicyAdmin, "Issue refused", $"No human approval recorded — {rec.Authority.Approver} must approve first", actor);
            return new { issued = false, error = $"Not issued: {rec.Authority.Approver} hasn't approved the decision yet." };
        }
        if (state.Issue is not null)
            return new { issued = true, alreadyDone = true, state.Issue.Kind, policyNumbers = state.Issue.PolicyNumbers, effective = Fmt.Date(state.Issue.Effective), state.Issue.Summary };

        IssueRecord issue;
        var effective = c.Expected.DecisionDate;
        if (rec.Postponed)
            issue = new("Postponed", [], effective, "Application postponed and held open for 90 days; no policy issued");
        else if (rec.RequiresClientAcceptance)
            issue = new("Counter-offer (pending client acceptance)", [c.NewPolicyNumber], effective,
                $"Counter-offer recorded; policy {c.NewPolicyNumber} issues when the client accepts the terms (offer open 30 days)");
        else if (c.IsIncrease)
        {
            var altered = c.ExistingPolicies.FirstOrDefault(p => p.AlteredByThisCase)?.PolicyNumber ?? "";
            issue = new("Alteration and new policy", new[] { altered, c.NewPolicyNumber }.Where(p => p != "").ToList(), effective.AddDays(1),
                $"Increase applied to {altered}; new key person policy {c.NewPolicyNumber} issued to {c.Business?.Company}");
        }
        else
            issue = new("New policy", [c.NewPolicyNumber], effective, $"Policy {c.NewPolicyNumber} issued at standard rates");

        state.Issue = issue;
        state.Status = issue.Kind;
        _log.Log(c.CaseNumber, Systems.PolicyAdmin, issue.Kind.StartsWith("Postponed") ? "Hold application" : issue.Kind.StartsWith("Counter") ? "Record counter-offer" : "Issue",
            issue.Summary, actor, "write");
        PublishEvent(c, issue.Kind switch
        {
            "Postponed" => "uw.application.postponed",
            var k when k.StartsWith("Counter") => "uw.counteroffer.issued",
            var k when k.StartsWith("Alteration") => "uw.policy.altered",
            _ => "uw.policy.issued",
        }, actor);
        return new { issued = !rec.Postponed, issue.Kind, policyNumbers = issue.PolicyNumbers, effective = Fmt.Date(issue.Effective), issue.Summary };
    }

    // ── Correspondence ───────────────────────────────────────────────────────
    public LetterRecord GenerateLetter(UwCase c, string? letterType, string actor)
    {
        var state = _states.Get(c.CaseNumber);
        var rec = UnderwritingManual.Recommend(c);
        var type = LetterWriter.Normalise(letterType, c, rec);
        var title = LetterWriter.Titles[type];
        var markdown = LetterWriter.Write(c, rec, type, state.Issue, c.Expected.DecisionDate);
        var letter = new LetterRecord($"{c.CaseNumber.ToLowerInvariant()}-{type}", c.CaseNumber, type,
            $"{c.Life.Name} (via {c.Adviser.Name})", $"{title} — {c.Life.Name}", markdown, DateTimeOffset.UtcNow);
        _states.AddLetter(letter);
        _log.Log(c.CaseNumber, Systems.Correspondence, "Generate letter", $"{title} → {letter.Recipient}", actor, "write");
        _log.Log(c.CaseNumber, Systems.Archive, "File letter", $"{title} filed on {c.CaseNumber}", actor, "write");
        _log.Log(c.CaseNumber, Systems.AdviserPortal, "Notify adviser", $"{c.Adviser.Name} notified: {title.ToLowerInvariant()}", actor, "write");
        return letter;
    }

    // ── CRM and events ───────────────────────────────────────────────────────
    public object UpdateCrm(UwCase c, string status, string note, string actor)
    {
        var state = _states.Get(c.CaseNumber);
        var line = $"{status}{(string.IsNullOrWhiteSpace(note) ? "" : $" — {Truncate(note, 100)}")}";
        lock (state.CrmNotes) state.CrmNotes.Add(line);
        _log.Log(c.CaseNumber, Systems.Crm, "Update case", line, actor, "write");
        return new { updated = true, caseNumber = c.CaseNumber, status, note };
    }

    public void PublishEvent(UwCase c, string eventType, string actor) =>
        _log.Log(c.CaseNumber, Systems.EventHub, "Publish", eventType, actor, "event");

    // ── Quality and pipeline ─────────────────────────────────────────────────
    public object GetCaseFile(UwCase c, string actor)
    {
        var state = _states.Get(c.CaseNumber);
        var trail = _log.ForCase(c.CaseNumber);
        _log.Log(c.CaseNumber, Systems.DataPlatform, "Case file and audit trail", $"{trail.Count} recorded actions retrieved", actor);
        var rec = UnderwritingManual.Recommend(c);
        return new
        {
            caseNumber = c.CaseNumber,
            lifeInsured = c.Life.Name,
            channel = c.Channel,
            lodged = Fmt.Date(c.Lodged),
            signed = Fmt.Date(c.Signed),
            dutyOfReasonableCare = c.IsPaper ? "Acknowledged on the paper form (page 3)" : "Explained before the health questions and acknowledged",
            evidence = c.Evidence.Select(e => new { e.Requirement, e.Trigger, ordered = Fmt.Date(e.Ordered), received = e.Received is { } r ? Fmt.Date(r) : "Outstanding", followUps = e.FollowUps.Count }),
            clarifications = c.Clarifications,
            recommendation = new
            {
                rec.Outcome,
                covers = rec.Covers.Select(cv => new { cv.Cover, requested = Fmt.Amount(cv.Cover, cv.Requested), offered = Fmt.Amount(cv.Cover, cv.Approved), cv.Terms, cv.RateBasis }),
                reasonsForFile = rec.ReasonsForFile,
                rec.Authority,
            },
            approval = state.Approval is { } a ? new { a.Approver, a.Action, a.Note, at = a.At.ToString("u"), a.Via } : null,
            issue = state.Issue,
            letters = state.Letters.Select(l => new { l.Title, l.Recipient, url = l.Url }),
            facultative = state.Facultative,
            crm = state.CrmNotes,
            decisionDate = Fmt.Date(c.Expected.DecisionDate),
            businessDaysLodgedToDecision = BusinessDays(DateOnly.FromDateTime(c.Lodged), c.Expected.DecisionDate),
            auditTrail = trail.Select(t => new { t.Seq, time = t.At.ToString("HH:mm:ss"), t.System, t.Operation, t.Summary, t.Actor }),
            geneticInformationRequested = false,
        };
    }

    public object GetPipeline(string actor)
    {
        var cases = ScenarioCases.All.Select(c =>
        {
            var state = _states.Get(c.CaseNumber);
            var rules = UnderwritingManual.RunRulesEngine(c);
            var outstanding = c.Evidence.Count(e => e.Received is null);
            return new
            {
                c.CaseNumber, lifeInsured = c.Life.Name, c.RequestType, c.Channel,
                lodged = Fmt.Date(c.Lodged),
                path = rules.Stp ? "STP" : "Referred",
                status = state.Status,
                evidence = c.Evidence.Count == 0 ? "None required" : $"{c.Evidence.Count - outstanding}/{c.Evidence.Count} received",
                facultative = UnderwritingManual.CheckTreaty(c).FacultativeRequired,
                approver = UnderwritingManual.Recommend(c).Authority.Approver,
                businessDaysOpen = BusinessDays(DateOnly.FromDateTime(c.Lodged), new DateOnly(2026, 11, 26)),
            };
        }).ToList();
        foreach (var c in ScenarioCases.All)
            _log.Log(c.CaseNumber, Systems.DataPlatform, "Pipeline snapshot", $"{cases.Count} cases in the team's pipeline", actor);
        return new
        {
            asAt = "Thu 26 Nov 2026",
            stpRate = $"{cases.Count(x => x.path == "STP")} of {cases.Count} cases this week (portfolio target 75%)",
            cases,
        };
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    public static int BusinessDays(DateOnly from, DateOnly to)
    {
        var days = 0;
        for (var d = from.AddDays(1); d <= to; d = d.AddDays(1))
            if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) days++;
        return days;
    }

    private static string Truncate(string? s, int max) =>
        string.IsNullOrEmpty(s) ? string.Empty : s.Length <= max ? s : s[..max] + "…";
}
