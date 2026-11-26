using System.Text;
using CaldovaUnderwriting.App.Models;

namespace CaldovaUnderwriting.App.Services;

/// <summary>
/// Writes Caldova Life's decision letters from the case and the approved
/// recommendation, following "Caldova Life — Decision letters and the Life Code":
/// plain-English reasons, what the client can do, the right to the information
/// relied on (within 10 business days), and how to complain.
/// </summary>
public static class LetterWriter
{
    public static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>
    {
        ["acceptance"] = "Acceptance and policy schedule",
        ["counter-offer"] = "Counter-offer with reasons",
        ["alteration"] = "Alteration confirmation",
        ["postponement"] = "Postponement with reasons",
        ["decline"] = "Decline with reasons",
    };

    /// <summary>The letter type the decision calls for.</summary>
    public static string DefaultType(UwCase c, Recommendation r) =>
        r.Postponed ? "postponement"
        : r.RequiresClientAcceptance ? "counter-offer"
        : c.IsIncrease ? "alteration"
        : "acceptance";

    public static string Normalise(string? type, UwCase c, Recommendation r)
    {
        var t = (type ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '-');
        if (t.StartsWith("counter")) t = "counter-offer";
        else if (t.StartsWith("postpon")) t = "postponement";
        else if (t.StartsWith("alter") || t.StartsWith("increase")) t = "alteration";
        else if (t.StartsWith("accept")) t = "acceptance";
        else if (t.StartsWith("declin")) t = "decline";
        return Titles.ContainsKey(t) ? t : DefaultType(c, r);
    }

    public static string Write(UwCase c, Recommendation r, string type, IssueRecord? issue, DateOnly date)
    {
        var first = c.Life.Name.Split(' ')[0];
        var sb = new StringBuilder();
        sb.AppendLine("**Caldova Life** · Underwriting  ");
        sb.AppendLine("Locked Bag 2026, Sydney NSW 2001 · 1300 000 000 (fictional)");
        sb.AppendLine();
        sb.AppendLine(Fmt.Date(date));
        sb.AppendLine();
        sb.AppendLine($"{c.Life.Name}  ");
        sb.AppendLine($"c/o {c.Adviser.Name}, {c.Adviser.Practice}");
        sb.AppendLine();
        sb.AppendLine($"Our reference: **{c.CaseNumber}**");
        sb.AppendLine();
        sb.AppendLine($"Dear {first},");
        sb.AppendLine();

        switch (type)
        {
            case "acceptance":
                sb.AppendLine("## Your cover is accepted");
                sb.AppendLine();
                sb.AppendLine($"Thank you for applying for Caldova Life Protection through {c.Adviser.Name}. We're pleased to confirm we've accepted your application at standard rates, exactly as you applied for it.");
                sb.AppendLine();
                AppendCovers(sb, r, includeTerms: false);
                sb.AppendLine($"**Policy number:** {issue?.PolicyNumbers.FirstOrDefault() ?? c.NewPolicyNumber} · **Cover starts:** {Fmt.Date(issue?.Effective ?? date)} · **Annual premium:** {Fmt.Money2(r.ProposedPremium)} (stepped)");
                sb.AppendLine();
                AppendCoolingOff(sb);
                AppendDuty(sb);
                break;

            case "alteration":
                sb.AppendLine("## Your cover increase is accepted");
                sb.AppendLine();
                sb.AppendLine($"Thank you for your request through {c.Adviser.Name}. We've completed our assessment and accepted the changes at standard rates.");
                sb.AppendLine();
                AppendCovers(sb, r, includeTerms: false, showExisting: c);
                if (issue is not null)
                    sb.AppendLine($"**Policies:** {string.Join(" and ", issue.PolicyNumbers)} · **Changes start:** {Fmt.Date(issue.Effective)} · **New annual premium:** {Fmt.Money2(r.ProposedPremium)} (stepped, all policies)");
                sb.AppendLine();
                if (c.Reinsurance is not null)
                {
                    sb.AppendLine("Because of the total amount of cover on your life, our reinsurer also reviewed the application and agreed to standard terms.");
                    sb.AppendLine();
                }
                if (c.Business is not null)
                {
                    sb.AppendLine($"The key person cover is owned by {c.Business.Company}, which receives its policy schedule separately. Please keep your buy-sell agreement up to date as the business value changes.");
                    sb.AppendLine();
                }
                AppendCoolingOff(sb);
                break;

            case "counter-offer":
                sb.AppendLine("## We can offer cover on different terms");
                sb.AppendLine();
                sb.AppendLine($"Thank you for applying for Caldova Life Protection through {c.Adviser.Name}. We've carefully assessed your application and the information from your doctors. We can offer you cover, but some terms are different from what you applied for. **Your cover starts once you accept these terms.**");
                sb.AppendLine();
                AppendCovers(sb, r, includeTerms: true);
                sb.AppendLine("### Why the terms are different");
                sb.AppendLine();
                foreach (var reason in r.ReasonsPlain) sb.AppendLine($"- {reason}");
                sb.AppendLine();
                sb.AppendLine($"Your annual premium would be **{Fmt.Money2(r.ProposedPremium)}** (stepped), compared with {Fmt.Money2(r.StandardPremium)} at standard rates for the cover you applied for.");
                sb.AppendLine();
                if (r.ReviewOptions.Count > 0)
                {
                    sb.AppendLine("### Reviewing these terms later");
                    sb.AppendLine();
                    foreach (var review in r.ReviewOptions) sb.AppendLine($"- {review}.");
                    sb.AppendLine();
                }
                sb.AppendLine("### What you can do");
                sb.AppendLine();
                sb.AppendLine($"- **Accept the terms** — sign the acceptance with {c.Adviser.Name}. This offer is open for 30 days.");
                AppendRights(sb);
                break;

            case "postponement":
                sb.AppendLine("## We need to wait before we can assess your application");
                sb.AppendLine();
                sb.AppendLine($"Thank you for applying for Caldova Life Protection through {c.Adviser.Name}. We know waiting can be hard, so we want to explain clearly where things stand.");
                sb.AppendLine();
                sb.AppendLine("The report from your GP shows that some tests are still under way. Until their results — and any treatment — are known, we can't fairly assess the cover you applied for. **We have postponed your application. This is not a decline.**");
                sb.AppendLine();
                sb.AppendLine("- We'll keep your application open for 90 days.");
                sb.AppendLine("- When the results are available, your adviser can send them to us, or we can ask your GP with your permission.");
                sb.AppendLine("- We'll reassess within **5 business days** of receiving them, without asking for anything we already have.");
                var group = c.ExistingPolicies.FirstOrDefault(p => p.Product.Contains("Group", StringComparison.OrdinalIgnoreCase));
                if (group is not null)
                    sb.AppendLine($"- Your existing cover through {group.Owner.Replace(" (trustee)", "")} isn't affected by this application.");
                sb.AppendLine();
                sb.AppendLine("We haven't included medical details in this letter. If you'd like to talk them through, we can explain them to you or through your GP — whichever you prefer.");
                sb.AppendLine();
                sb.AppendLine("### What you can do");
                sb.AppendLine();
                AppendRights(sb);
                sb.AppendLine();
                sb.AppendLine("If you'd like support, you can call us on 1300 000 000 and ask for our customer care team.");
                break;

            default:
                sb.AppendLine("## We're unable to offer cover");
                sb.AppendLine();
                sb.AppendLine("After carefully assessing your application, we're unable to offer the cover you applied for.");
                sb.AppendLine();
                foreach (var reason in r.ReasonsPlain) sb.AppendLine($"- {reason}");
                sb.AppendLine();
                AppendRights(sb);
                break;
        }

        sb.AppendLine();
        sb.AppendLine("Yours sincerely,");
        sb.AppendLine();
        sb.AppendLine("Isla Bennett  ");
        sb.AppendLine($"Policy Issue & Communications Officer, for {r.Authority.Approver}");
        sb.AppendLine();
        sb.AppendLine($"*Copy to {c.Adviser.Name}, {c.Adviser.Practice}. Caldova Life is fictional; this letter is part of the Underwriting Team in a Day scenarios.*");
        return sb.ToString();
    }

    private static void AppendCovers(StringBuilder sb, Recommendation r, bool includeTerms, UwCase? showExisting = null)
    {
        if (includeTerms)
        {
            sb.AppendLine("| Cover | Applied for | Offered | Terms |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var cv in r.Covers)
                sb.AppendLine($"| {cv.Cover} | {Fmt.Amount(cv.Cover, cv.Requested)} | {Fmt.Amount(cv.Cover, cv.Approved)} | {cv.Terms}; {cv.RateBasis.ToLowerInvariant()} |");
            sb.AppendLine();
            var exclusions = r.Covers.SelectMany(cv => cv.Exclusions).Distinct().ToList();
            if (exclusions.Count > 0)
            {
                sb.AppendLine("**Exclusion wording**");
                sb.AppendLine();
                foreach (var e in exclusions) sb.AppendLine($"- {e}.");
                sb.AppendLine();
            }
        }
        else
        {
            sb.AppendLine(showExisting is null ? "| Cover | Sum insured |" : "| Cover | Before | Now |");
            sb.AppendLine(showExisting is null ? "|---|---|" : "|---|---|---|");
            foreach (var cv in r.Covers)
            {
                if (showExisting is null)
                    sb.AppendLine($"| {cv.Cover} | {Fmt.Amount(cv.Cover, cv.Approved)} |");
                else
                {
                    var req = showExisting.Covers.First(x => x.Cover == cv.Cover);
                    sb.AppendLine($"| {cv.Cover} | {(req.ExistingAmount > 0 ? Fmt.Amount(cv.Cover, req.ExistingAmount) : "New")} | {Fmt.Amount(cv.Cover, cv.Approved)} |");
                }
            }
            sb.AppendLine();
        }
    }

    private static void AppendRights(StringBuilder sb)
    {
        sb.AppendLine("- **Ask us to review the decision**, or give us more information — for example, newer test results.");
        sb.AppendLine("- **Ask for the information we relied on.** We'll provide it within 10 business days, to you or your doctor.");
        sb.AppendLine("- **Tell us if any information is wrong or out of date**, and we'll correct it and reconsider.");
        sb.AppendLine("- **Make a complaint** if you're unhappy: contact our complaints team on 1300 000 000. If we can't resolve it, you can contact the Australian Financial Complaints Authority (AFCA) at www.afca.org.au or 1800 931 678.");
    }

    private static void AppendCoolingOff(StringBuilder sb)
    {
        sb.AppendLine("**Cooling-off.** You have 14 days to change your mind and receive a full refund, starting from the earlier of when you receive this confirmation and the end of the fifth business day after the policy was issued. Cooling-off ends if you make a claim.");
        sb.AppendLine();
    }

    private static void AppendDuty(StringBuilder sb)
    {
        sb.AppendLine("Please check the answers in your application. If anything isn't right, tell your adviser or us straight away.");
        sb.AppendLine();
    }
}
