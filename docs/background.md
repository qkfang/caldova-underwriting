# How a Life Insurance Underwriting Team Works — and How Agents Change It

> Part of **Underwriting Team in a Day** for **Caldova Life** (fictional). Caldova Life, its people, policies, premiums and the reinsurer Southern Cross Re are fictional. The laws, codes and regulator measures cited are real Australian settings, current at 26 Nov 2026, with sources at the end.

This primer explains what a retail life insurance underwriting team does today, where the time goes, and the agentic operating model the demo implements: each person in the team supported by a specialised Microsoft Foundry agent, working through the insurer's existing systems, with people approving every decision that matters.

---

## 1. What underwriting is for

Underwriting decides whether, and on what terms, a life insurer accepts a risk: **life** (death and terminal illness), **TPD** (total and permanent disability), **trauma** (critical illness) and **income protection**. The aim is fair, consistent terms that reflect the risk the insurer is pricing for, so that:

- clients get cover they can rely on at claim time, with any exclusion clear from day one;
- the insurer's experience matches its pricing and reinsurance assumptions;
- decisions are explainable, lawful (anti-discrimination, privacy, genetic testing protections) and consistent with the Life Insurance Code of Practice.

Underwriting happens at **new business**, and again at **alterations** (cover increases, adding a benefit, smoker-status changes, reviewing loadings or exclusions) and **reinstatements**.

## 2. The team today

| Role | What they do | Where the time goes |
|---|---|---|
| **New business officer** | Receives applications from advisers (portal and paper), checks they're in good order, keys or validates data, matches the customer, sets up the case | Re-keying paper forms, chasing missing signatures and consents, finding existing cover across systems |
| **Requirements / follow-ups coordinator** | Orders evidence (GP reports, blood tests, examinations, financials), chases doctors, pathology and advisers, files what comes back | Chasing. GP reports commonly take one to two weeks; every chase is a phone call or email |
| **Underwriters** (medical, financial) | Assess disclosures and evidence against the underwriting manual; propose standard terms, loadings, exclusions, postponement or decline | Reading long medical reports to find the few facts that matter; looking up manual ratings; justifying sums insured |
| **Senior / chief underwriter** | Decide within authority; handle complex, large and declined cases; set philosophy and coach | Reviewing referrals, signing off large and non-standard cases |
| **Reinsurance specialist** | Checks treaty limits; sends facultative referrals for cases outside automatic limits; manages the reinsurer relationship | Building referral packs and waiting on responses |
| **Policy issue and communications** | Issues policies and alterations, writes acceptance, counter-offer, postponement and decline letters, updates the adviser | Hand-drafting letters that explain terms clearly and meet the Code |
| **Quality assurance** | Samples decisions against the manual, authority and the Code; feeds findings back | Sampling is small because reviews are manual |
| **Team leader** | Allocates work by authority and skill, watches service levels and ageing cases | Building the picture of the pipeline from several systems |

Most insurers already run an **automated underwriting engine** (a rules engine behind the e-application). Globally, around three quarters of applications can be decided straight through — some markets reach up to 90% — but complex applications still go to people, and that's where most of the effort and elapsed time sits (Swiss Re). The engine is good at "clean"; it isn't built to read a GP report, chase a practice, explain a loading or assemble a reinsurance pack.

## 3. The process, end to end

1. **Intake** — the application arrives through the adviser portal (e-application or alteration) or as paper or email that document capture (AI/OCR) extracts into the archive and the workflow. It's checked in good order: declaration, the duty to take reasonable care explained before the health questions, privacy and health-information consent, the adviser's registration, payment and ownership.
2. **Customer match** — the customer master (single customer view) matches the life insured so the team can total **every** policy on the life, retail and group (super), because evidence thresholds, financial limits and reinsurance limits apply to the total.
3. **Automated underwriting** — the rules engine accepts clean cases inside its mandate (STP) or refers with reasons and the evidence each reason triggers.
4. **Evidence** — the requirements grid sets evidence by age and total sum insured (blood profile, examination, ECG, GP report), plus disclosure triggers (a GP report for treated hypertension, a back questionnaire, a pursuits questionnaire) and financial evidence (tax returns for the self-employed, valuations for business cover). Then follow-ups until everything is in.
5. **Assessment** — medical underwriting rates each impairment against the manual (percentage loadings, per mille loadings, exclusions, postponement, decline); financial underwriting justifies sums insured against income multiples, caps income protection, and justifies buy-sell and key person cover; occupation and pursuits set options and terms.
6. **Reinsurance** — totals above the treaty's automatic acceptance limits, very high ratings or special risks go to the reinsurer facultatively.
7. **Decision** — consolidated terms per cover, approved by someone with the authority for them (an authority matrix by sum insured and decision type).
8. **Issue and communication** — the policy or alteration is issued (or a counter-offer recorded until the client accepts), and the client and adviser are told — with reasons, review options, access to information and complaint rights for anything other than standard acceptance.
9. **Assurance** — quality review of samples and of every decline, plus metrics: STP rate, cycle time, cases ageing on evidence, approvals waiting, quality results.

## 4. Rules that shape the work (Australia)

| Rule | What it means for underwriting |
|---|---|
| **Duty to take reasonable care** — Insurance Contracts Act 1984 s20B (consumer insurance contracts, since 5 Oct 2021); remedies in s29 | The client must take reasonable care not to make a misrepresentation; the insurer's questions must be clear. If something doesn't match later, it's raised neutrally — never as an accusation. Company-owned cover (e.g. key person) is generally under the duty of disclosure (s21). |
| **Genetic testing protections** — Treasury Laws Amendment (Genetic Testing Protections in Life Insurance and Other Measures) Act (passed April 2026; applies to decisions from 6 months after Royal Assent) | Insurers can't use protected genetic information (adverse predictive genetic test results) in life insurance decisions, and not disclosing it isn't a misrepresentation. The demo's agents never ask for or use genetic test results. Family history answered in an application isn't a genetic test result. |
| **Life Insurance Code of Practice** (2023, v2.1) | If cover is refused, tell the applicant within 5 business days, in plain language, with reasons, the right to the information relied on (within 10 business days, to them or their doctor), the right to correct it, to a review and to complain. Caldova Life applies the same standard to postponements and non-standard terms. |
| **APRA income protection (IDII) measures** — new contracts from 1 Oct 2021 | At claim, benefits can't exceed 90% of earnings for the first 6 months and 70% after, based on pre-disability earnings — so insuring more than ~70% of income only costs premium. Caldova Life's issue limit (70% of income) is its own rule built on this. |
| **Anti-discrimination** — Disability Discrimination Act s46 (and SDA s41, ADA s37) | Terms must be based on actuarial or statistical data on which it's reasonable to rely (or other relevant factors where no data exists). The manual is the evidence; agents never generalise about groups. |
| **Privacy Act 1988** | Health information is sensitive: collect with consent and only what's needed, use it for underwriting, keep it secure, give access on request. Letters carry no more health detail than needed; detail can go through the client's GP. |
| **Life Insurance Framework** | Adviser commission caps (60% upfront, 20% ongoing, excl. GST) and clawback (100% in year 1, 60% in year 2); informed consent to commission from 9 Jul 2025. |
| **Cooling-off** — Corporations Act s1019B | 14 days from the earlier of receiving confirmation and the end of the fifth business day after issue; not available once a claim is made. |

## 5. The agentic operating model

The demo keeps the people and the systems of record, and gives each person an agent that does the reading, checking, chasing, calculating and drafting:

| Stage | Person | Agent (Foundry) | What the agent does | What the person still does |
|---|---|---|---|---|
| Intake | Nadia, New Business Officer | Intake & Triage (`uw-intake-agent`) | Reads the application (portal or extracted paper), runs the in-good-order checklist, matches the customer and totals cover, runs the rules, triages | Checks low-confidence extracted fields; handles anything not in good order |
| All stages | Tessa, Team Leader | Team Leader (`uw-team-leader-agent`) | Plans each referred case (specialists, priority, approver) as JSON the workbench guards with the rules; reviews the pipeline | Allocates people, escalates |
| Evidence | Evan, Evidence & Follow-ups | Evidence & Follow-ups (`uw-evidence-agent`) | Explains each requirement, chases on the day 3/7/14 cadence, summarises extracted reports, flags inconsistencies neutrally | Talks to GPs and advisers when it gets difficult |
| Assess | Mira, Medical Underwriter | Medical Underwriting (`uw-medical-agent`) | Rates each impairment against the manual and shows the working; proposes terms and review options | Judgement on unusual medical histories |
| Assess | Fiona, Financial & Occupation | Financial & Occupation (`uw-financial-agent`) | Classifies occupation, checks every sum insured against its limit, caps income protection, justifies business cover | Judgement on complex business structures |
| Assess | Rhys, Reinsurance | Reinsurance (`uw-reinsurance-agent`) | Totals the life, checks the treaty, builds and submits the facultative pack, reports terms | Negotiates with the reinsurer |
| Decide | Sophie, Senior Underwriter (Helen, Chief Underwriter) | Decision (`uw-decision-agent`) | Consolidates terms, writes reasons for the file and in plain English, checks the authority matrix | **Approves or returns the recommendation** — nothing is issued without it |
| Issue | Isla, Policy Issue & Communications | Policy Issue & Communications (`uw-issue-agent`) | Confirms approval, issues in policy admin, generates the letter, notifies the adviser, updates CRM | Calls clients for sensitive news |
| Assure | Quinn, Quality & Compliance | Quality Assurance (`uw-quality-agent`) | Reviews every case's file and audit trail against the framework and scores it | Acts on findings, coaches |

**Design principles**

- **Agents use the systems, they don't replace them.** Each agent reaches the adviser portal, document capture, rules engine, workflow, policy admin, customer master, archive, adviser register, reinsurer portal, correspondence and CRM through MCP tools, limited to the tools its role needs. Every call lands in the case's audit trail.
- **Rules where rules are right, agents where judgement and language are.** The rules engine, evidence grid, manual ratings, treaty and authority matrix are deterministic; agents explain, combine, draft and route. The workbench guards the Team Leader agent's plan with the rules (it can't route a case STP that the rules engine referred, or skip reinsurance on a case outside the treaty).
- **People decide.** Every loading, per mille, exclusion, reduced benefit, postponement and decline needs a human approver with authority. Only clean cases inside the STP mandate are accepted without a person.
- **Grounded and cited.** Agents ground answers in the `uw_knowledge` index (Caldova Life's guides, the treaty, the rules, the case files) and cite by title.
- **Care with health information.** Minimum necessary, neutral language, sensitive detail through the GP, vulnerable clients flagged.

**What should change** (targets for a real programme, not results from the demo): fewer touches per referred case (agents do the reading and drafting), shorter elapsed time on evidence (every chase on time, every report read the day it lands), more consistent decisions (manual applied the same way, reasons always written), 100% quality review coverage instead of small samples, and a live picture of the pipeline for the team leader.

## 6. Sources

- Insurance Contracts Act 1984 (s20B, s21, s29) — https://www.legislation.gov.au/C2004A02944/latest/text
- Treasury Ministers, *Legislation passed to ban the use of adverse genetic testing results in life insurance* (1 Apr 2026) — https://ministers.treasury.gov.au/ministers/daniel-mulino-2025/media-releases/legislation-passed-ban-use-adverse-genetic-testing
- Parliament of Australia, Bills Digest — Treasury Laws Amendment (Genetic Testing Protections in Life Insurance and Other Measures) Bill 2025 — https://www.aph.gov.au/Parliamentary_Business/Bills_Legislation/bd/bd2526/26bd037
- Life Insurance Code of Practice 2023 (v2.1) — https://cali.org.au (Code Compliance Committee: https://lifeccc.org.au)
- APRA, *Final individual disability income insurance sustainability measures* (2020) — https://handbook.apra.gov.au/letter/454/letter-life-insurers-final-individual-disability-income-insurance-sustainability
- Disability Discrimination Act 1992 s46 — https://www.legislation.gov.au/C2004A04426/latest/text
- Privacy Act 1988 and the Australian Privacy Principles — https://www.oaic.gov.au/privacy/australian-privacy-principles
- ASIC, *Informed consent for insurance commissions* (INFO 292) — https://asic.gov.au/regulatory-resources/financial-services/giving-financial-product-advice/faqs-informed-consents-for-insurance-commissions/
- Corporations Act 2001 s1019B — https://www.legislation.gov.au/C2004A00818/latest/text
- Swiss Re, *Reimagining life insurance underwriting* (automated underwriting rates, underwriting workbench and assistant) — https://www.swissre.com/risk-knowledge/advancing-societal-benefits-digitalisation/reimagining-life-insurance-underwriting.html
