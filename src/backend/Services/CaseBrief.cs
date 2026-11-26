using System.Text;
using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// Builds the case context the workbench sends to each live Foundry agent. The
/// application facts are always included; when the agents have no MCP tools
/// (APP_MCP_URL isn't set, e.g. running locally without a tunnel) the results
/// from Caldova Life's systems are included too, so the agents still work from
/// real case data instead of guessing.
/// </summary>
public static class CaseBrief
{
    public static string Application(UwCase c)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Case {c.CaseNumber} — {c.RequestType} — {c.Channel}");
        sb.AppendLine($"Lodged {Fmt.Date(c.Lodged)}; declaration signed {Fmt.Date(c.Signed)}. Adviser: {c.Adviser.Name}, {c.Adviser.Practice} ({c.Adviser.Id}).");
        var l = c.Life;
        sb.AppendLine($"Life insured: {l.Name}, {l.Gender.ToLowerInvariant()}, age {l.Age} (born {Fmt.Date(l.DateOfBirth)}), {l.State}. Occupation: {l.Occupation} — {l.Duties}. Employment: {l.Employment}; income {Fmt.Money(l.AnnualIncome)} ({l.IncomeBasis}){(l.PriorYearIncome is { } p ? $", prior year {Fmt.Money(p)}" : "")}.");
        sb.AppendLine($"Build {l.HeightCm} cm / {l.WeightKg} kg (BMI {l.Bmi}). {l.SmokerStatus}. Alcohol {l.AlcoholStdDrinksPerWeek} standard drinks a week. Pursuits: {l.Pursuits}. Travel: {l.Travel}.");
        sb.AppendLine($"Policy owner: {c.PolicyOwner}.");
        if (c.Business is { } b)
            sb.AppendLine($"Business: {b.Company}, valued at {Fmt.Money(b.Valuation)} on {Fmt.Date(b.ValuationDate)} by {b.Valuer}; ownership {b.OwnershipPct:0}%; remuneration package {Fmt.Money(b.RemunerationPackage)}; key person role: {b.KeyPersonRole}.");
        sb.AppendLine("Covers applied for:");
        foreach (var cv in c.Covers)
            sb.AppendLine($"- {cv.Cover}: {Fmt.Amount(cv)} ({cv.Terms}; owner {cv.Ownership}){(cv.ExistingAmount > 0 ? $" — currently {Fmt.Amount(cv.Cover, cv.ExistingAmount)}" : "")}");
        sb.AppendLine("Disclosures:");
        foreach (var d in c.Disclosures)
            sb.AppendLine($"- {d.Topic}: {d.Question} → {d.Answer}{(string.IsNullOrEmpty(d.Detail) ? "" : $" ({d.Detail})")}");
        return sb.ToString();
    }

    public static string SystemResults(UwCase c, string step)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Results from Caldova Life's systems (use these; your MCP tools are not connected in this environment):");
        sb.AppendLine($"- Customer master: {c.MdmMatch}.");
        foreach (var p in c.ExistingPolicies)
            sb.AppendLine($"- Policy {p.PolicyNumber} ({p.Product}, {p.Status}){(p.Covers.Count > 0 ? ": " + string.Join(", ", p.Covers.Select(cv => $"{cv.Cover} {Fmt.Money(cv.Amount)}")) : "")}{(p.AlteredByThisCase ? " — this case increases it" : "")}.");
        sb.AppendLine($"- Adviser register: {c.Adviser.Name} — {c.Adviser.RegistrationNote}; {c.Adviser.CommissionBasis}.");

        var rules = UnderwritingManual.RunRulesEngine(c);
        sb.AppendLine($"- Rules engine: {rules.Result}. Checks: {string.Join("; ", rules.MandateChecks)}.");

        if (step is "evidence" or "medical" or "financial" or "reinsurance" or "decision" or "quality" or "issue")
        {
            foreach (var e in c.Evidence)
                sb.AppendLine($"- Requirement {e.Id}: {e.Requirement} (trigger: {e.Trigger}; provider {e.Provider}; ordered {Fmt.Date(e.Ordered)}; {(e.Received is { } r ? $"received {Fmt.Date(r)}" : "outstanding")}){(e.FollowUps.Count > 0 ? " Follow-ups: " + string.Join(" | ", e.FollowUps.Select(f => $"{Fmt.Short(f.Date)} {f.Note}")) : "")}.");
            foreach (var d in c.Documents)
                sb.AppendLine($"- Document {d.Id} — {d.Title} (received {Fmt.Date(d.Received)} via {d.Channel}; extraction {d.ExtractionConfidence}): {string.Join("; ", d.Fields.Select(f => $"{f.Key}: {f.Value}"))}.");
        }

        if (step is "medical" or "decision" or "quality" or "issue")
        {
            var m = UnderwritingManual.RateImpairments(c);
            foreach (var i in m.Impairments)
                sb.AppendLine($"- Medical manual — {i.Impairment}: {i.ManualBand}. By benefit: {string.Join(", ", i.ByBenefit.Select(kv => $"{UnderwritingManual.Label(kv.Key)} {kv.Value}"))}.");
            sb.AppendLine($"- Rate basis: {m.RateBasis}. Combined: {string.Join("; ", m.Benefits.Select(b => $"{UnderwritingManual.Label(b.Benefit)} {Describe(b)}"))}.");
        }

        if (step is "financial" or "decision" or "quality" or "issue")
        {
            var f = UnderwritingManual.CheckFinancials(c);
            sb.AppendLine($"- Occupation class {f.Occupation.Code} ({f.Occupation.Description}): {f.Occupation.Allows}.");
            foreach (var line in f.Lines)
                sb.AppendLine($"- Financial manual — {line.Cover}: requested {Fmt.Amount(line.Cover, line.Requested)}, limit {Fmt.Amount(line.Cover, line.Limit)} ({line.Basis}) → {line.Result}.");
            sb.AppendLine($"- Income protection: {f.IncomeProtectionNote}");
            sb.AppendLine($"- Business: {f.BusinessNote}");
        }

        if (step is "reinsurance" or "decision" or "quality")
        {
            var t = UnderwritingManual.CheckTreaty(c);
            foreach (var line in t.Lines)
                sb.AppendLine($"- Treaty — {UnderwritingManual.Label(line.Benefit)}: total {Fmt.Money(line.Total)} (existing {Fmt.Money(line.Existing)} + applying {Fmt.Money(line.Requested)}), retention {Fmt.Money(line.Retention)}, ceded {Fmt.Money(line.Ceded)}, automatic limit {Fmt.Money(line.AutomaticLimit)} → {(line.Inside ? "inside" : "OUTSIDE")}.");
            if (t.FacultativeRequired && c.Reinsurance is { } r)
                sb.AppendLine($"- Reinsurer portal: facultative referral {r.Reference} submitted {Fmt.Date(r.Submitted)}; {r.Underwriter}: {r.Decision} on {Fmt.Date(r.Responded)} ({r.Conditions}).");
        }

        if (step is "decision" or "quality" or "issue")
        {
            var rec = UnderwritingManual.Recommend(c);
            sb.AppendLine($"- Authority matrix: {rec.Authority.RequiredLevel} → {rec.Authority.Approver} ({rec.Authority.Reason}).");
        }
        return sb.ToString();
    }

    public static string Describe(CoverRating b)
    {
        if (b.Postpone) return "postpone";
        var parts = new List<string>();
        if (b.LoadingPct > 0) parts.Add($"+{b.LoadingPct}%");
        if (b.PerMille > 0) parts.Add($"+${b.PerMille:0.00} per mille");
        parts.AddRange(b.Exclusions.Select(e => e.Split(':')[0] + " exclusion"));
        return parts.Count == 0 ? "standard" : string.Join(", ", parts);
    }
}
