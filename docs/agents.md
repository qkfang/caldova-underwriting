# The Underwriting Agents

> **Underwriting Team in a Day** — Caldova Life (fictional). Every agent is a Microsoft Foundry **declarative (prompt) agent** created from code (`src/agent/Agents`) on a shared base class, published as a Foundry agent version and run through the Responses API.

## Shared design

- **Base class** — `UnderwritingAgentBase` adds the same tools to every agent: Azure AI Search over `uw_knowledge` (simple query, top 5), web search (Web IQ, no connection needed), and the MCP tool `caldova-uw-mcp` filtered to the agent's own tools. It appends the **shared guardrails** to every agent's instructions (people decide; no genetic test results; manual-based decisions; never accuse; minimise health information; cite by title; never invent figures).
- **Publishing** — `BaseAgent` publishes each distinct definition once (`CreateAgentVersion`, fingerprinted and cached, retrying 409/412 conflicts) and pins the responses client to that version. `dotnet run -- --publish` in `src/agent` publishes all fourteen; the backend publishes on first use.
- **Running** — streaming Responses API calls; MCP tool approvals are auto-approved because every tool is read-only or guarded by the workflow (for example `policy_issue` refuses without a human approval).
- **Profiles** — `AgentProfiles` holds each agent's key, Foundry name, person, role, stage, accent and allowed MCP tools, shared by the CLI and the backend.

## The team

| # | Agent | Foundry name | Supports | Stage | MCP tools | Output |
|---|---|---|---|---|---|---|
| 1 | Intake & Triage | `uw-intake-agent` | Nadia, New Business Officer | Intake | `case_getApplication`, `adviser_checkRegistration`, `mdm_findCustomer`, `rules_runAutomatedUnderwriting` | Application, in-good-order checklist, customer match and totals, automated result, triage |
| 2 | Evidence & Follow-ups | `uw-evidence-agent` | Evan, Evidence & Follow-ups Coordinator | Evidence | `case_getApplication`, `evidence_getRequirements`, `evidence_chaseRequirement`, `evidence_getDocument` | Requirements and why, status and chases, extracted facts, neutral clarifications |
| 3 | Medical Underwriting | `uw-medical-agent` | Mira, Medical Underwriter | Assess | `case_getApplication`, `evidence_getDocument`, `manual_rateImpairments` | Medical facts, impairment table, terms per cover, review options |
| 4 | Financial & Occupation Underwriting | `uw-financial-agent` | Fiona, Financial & Occupation Underwriter | Assess | `case_getApplication`, `mdm_findCustomer`, `evidence_getDocument`, `manual_checkFinancials` | Occupation class, justification table, income protection limit, business cover, pursuits |
| 5 | Reinsurance | `uw-reinsurance-agent` | Rhys, Reinsurance Specialist | Assess | `mdm_findCustomer`, `reinsurance_checkTreaty`, `reinsurance_submitFacultative` | Totals, treaty check, facultative pack and response |
| 6 | Decision | `uw-decision-agent` | Sophie, Senior Underwriter | Decide | `manual_rateImpairments`, `manual_checkFinancials`, `reinsurance_checkTreaty`, `decision_checkAuthority` | Recommended terms, reasons (file and plain English), approver |
| 7 | Policy Issue & Communications | `uw-issue-agent` | Isla, Policy Issue & Communications Officer | Issue | `decision_getApprovalStatus`, `policy_issue`, `comms_generateLetter`, `crm_updateCase`, `adviser_checkRegistration` | Approval check, policy admin actions, letters, adviser message, next steps |
| 8 | Quality Assurance | `uw-quality-agent` | Quinn, Quality & Compliance Lead | Assure | `qa_getCaseFile`, `decision_checkAuthority` | QA scorecard, score, findings, coaching |
| 9 | Team Leader | `uw-team-leader-agent` | Tessa, Underwriting Team Leader | All stages | `workbench_getPipeline`, `rules_runAutomatedUnderwriting`, `qa_getCaseFile` | Case plan (JSON + plain English); pipeline review |

## The underwriting desk

Five more agents work on the underwriting desk (`/desk`, see [desk.md](desk.md)), where Caldova Group underwrites alterations and reinstatements on the acquired Northvale Life book with the Caldova Life book in view, across four scenarios. They append the **desk guardrails** (`UnderwritingAgentBase.DeskGuardrails`): security roles across two entities, possible matches aren't the same person, the rules engine does every figure, screened copies only, people decide (the Chief Underwriter co-signs above the senior underwriter's authority), cite every finding, address reviewer feedback, pass the run id and case number, short JSON for screen panels.

| # | Agent | Foundry name | Supports | MCP tools | Output (JSON) |
|---|---|---|---|---|---|
| 10 | Link-finding | `uw-link-agent` | Sophie, Senior Underwriter | `dataverse_search`, `dataverse_query`, `rules_evaluate`, `documents_list` | What you need to know, link found, suggested step, why / why not, the note for the team that needs it |
| 11 | Genetic Screen | `uw-genetic-screen-agent` | Quinn, Quality & Compliance Lead | `documents_list`, `screen_genetic` | Banner and documents screened |
| 12 | Evidence Reasoning | `uw-reasoning-agent` | Sophie, Senior Underwriter | `screen_genetic`, `documents_read`, `dataverse_query`, `manual_lookup`, `rules_evaluate`, `dataverse_searchDecisions`, `dataverse_create` | Action (contractual item) or evidence chain (judgement item), with an outcome from the item's options — cited, with confidence and what would change it |
| 13 | Similar Decisions | `uw-similar-decisions-agent` | Sophie, Senior Underwriter | `dataverse_searchDecisions`, `manual_lookup` | How comparable cases went and why the outliers differed |
| 14 | Rules Assistant | `uw-rules-agent` | Grace, Rules Owner | `rules_getRuleSet`, `rules_runTests`, `rules_simulate`, `manual_lookup` | Change note, version for advisers, edge cases, impact |

Nadia's and Isla's agents also work on the desk: their instructions have a desk section, and their allow-lists add `dataverse_query`, `documents_list`, `dataverse_create` (intake) and `admin_getPolicy`, `admin_sendVariation`, `dataverse_query` (issue). `DeskAgentRunner` runs each desk task (live through MCP, live with the tool results in the prompt, or offline), streams its output, parses the JSON, applies `DeskGuard` and stores the result as an AI recommendation. `DeskWalkthrough` runs a scenario's steps in order — one agent session, then the person who reviews it — and people accept, override (with a reason), co-sign, send back or return the work to the agent with feedback, which reruns it with the feedback in its prompt.

## How the workbench orchestrates them

`WorkbenchService` runs a case as a session and streams every event to the page over Server-Sent Events:

1. **Intake** — Nadia's agent. The workflow opens the case.
2. **Plan** — Tessa's agent returns a JSON plan (route, specialists, priority, approver). `WorkbenchPlan.Guard` applies the rules: STP only if the rules engine accepted; evidence, medical, financial and reinsurance added when the case needs them; approver from the authority matrix. Corrections are shown on the page.
3. **STP path** — no specialists, no approval: Isla's agent issues, Quinn's agent samples.
4. **Referral path** — the evidence timeline (orders, chases, arrivals through document capture) → Evan's agent → **Mira's and Fiona's agents in parallel** → Rhys's agent when outside the treaty → Sophie's agent → the **approval gate** (the page shows the recommendation; the user approves or returns it as the named approver) → Isla's agent → Quinn's agent.
5. **Outcome** — label, policy numbers, letters and metrics (agent steps, systems touched, system actions, human touches, business days).

**Live and offline.** With Foundry configured, each step runs the live agent and streams its text; MCP tool calls appear in the systems lane attributed to the agent. Without MCP (local runs), the system results are supplied in the prompt. If Foundry can't be reached, the run switches to offline and replays deterministic narratives (`OfflineNarratives`) built from the same rules, so every scenario completes.

## Human approvals

| Decision | Approver |
|---|---|
| Clean case inside the STP mandate | None (automated); 1-in-20 QA sample |
| Loadings up to +50%, standard exclusions, within $2m life/TPD | Underwriter (Sophie approves as decision owner in the demo) |
| Loadings up to +200%, per mille up to $5, reduced benefits, postponements, up to $5m | Sophie Turner, Senior Underwriter |
| Declines, anything above, every facultative case | Helen Zhao, Chief Underwriter |
