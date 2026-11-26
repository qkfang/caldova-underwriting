# The underwriting desk — AI that shows its working

> **Underwriting Team in a Day** — Caldova Group (fictional). The desk is at `/desk` in the backend app. Every person, policy, adviser, business and figure in it is fictional; the laws and codes it mentions are real Australian settings.

Caldova Group bought **Northvale Life**'s retail book, which is now closed to new business. **Sophie Turner**, a senior underwriter, works alterations on it at **one desk for two books**: she sees everything linked to the same person in the **Caldova Life** book as well. Agents on **Microsoft Foundry** find linked records, screen out genetic test content, reason from the evidence to the manual and find similar past decisions. They show their working, the rules engine produces every figure, and Sophie decides. **Grace Liu**, the rules owner, changes the rules — as data, with tests, a simulation and compliance approval.

![Case](res/desk-case.png)

## The case

**Aisha Khan**, 39, a pharmacist in Brunswick VIC (income $135,000, customer since 2012), holds Northvale Protect policy `NV-LT-2012-118843` (2012): life $900,000 (+50% loading for BMI), TPD own occupation $900,000 (lumbar spine exclusion, +50% loading) and trauma $150,000 (+50% loading), with a guaranteed insurability option of up to $500,000 per event. On Tue 24 Nov 2026 her adviser, Daniel Moretti, asks for three things (case `UW-2026-10277`):

1. **Increase life cover by $500,000** under the insurability option — she bought a home (settled Fri 30 Oct 2026). *Contractual.*
2. **Remove the lumbar spine exclusion** — a strain in 2011, one episode in 2019, nothing since. *Judgement on evidence.*
3. **Review the +50% loading** — 95 kg at issue (BMI 34.1), now 77 kg GP-measured (BMI 27.6), lost over 9 months. *Judgement on evidence.*

Four days earlier a different adviser lodged a new **Caldova Life application** for her (`CL-NB-88120`, $750,000 life). She also has **Kestrel Super** group cover ($310,000 death/TPD) and a closed 2019 salary continuance claim; her husband's records are restricted. The specialist letter contains a predictive genetic test passage that must never be read.

The rules engine (not the AI) finds: all five option conditions pass (26 days, $500k of $500k, age 39, no open claim); total life cover on her life **$2.46m** against the Northvale guideline of **$2.03m** (15 × income) — over by $435k, but $1.71m without the pending application; Northvale cover $1.4m, inside Reinsurer A's $2.5m automatic limit.

## The screens

The screens follow the scenario paper's screen flow: **Customer 360 → Relationship map → Case → Decision logic → AI reasoning → Decisions → Rules studio**. They share one style file (`wwwroot/css/desk.css`): a navy rail, the app pill (Underwriting or Rules Studio), search, the data source, a **Scenario** tag and the signed-in person.

| Screen | Route | What you see | The AI on it |
|---|---|---|---|
| Desk home | `/desk` | The scenario, the 8-step walkthrough with progress, agent runs, the desk's agents, guardrails. **Replay the request arriving** (live agents) or **Reset to the morning**. | Every run, live or offline, with timings and guardrail notes |
| Customer 360 | `/desk/customers/aisha-khan` | Policy and terms, the open request, **Across the Caldova Group** (4 linked records), disclosure history | **What you need to know** — the link-finding agent |
| Relationship map | `/desk/customers/aisha-khan/map` | People, policies, applications, claims, advisers, treaties and the case laid out **by book** (or radial, or timeline), filters by type, book and period; **life cover on Aisha** from the rules engine against the guideline; a restricted record shows only that it exists | **Link found** — share the exposure note (a person approves it), or **Why?** |
| Case | `/desk/cases/UW-2026-10277` | One request, three decision items with their own status; the **genetic screen banner** ("1 passage withheld… Audit AUD-7731") | Each item's suggestion; similar decisions |
| Decision logic | `…/items/1` | The insurability option as a flow: **contractual** checks GIO-01–05 with clauses, **guidelines** EXP-01, FIN-NV-03, TRT-NV-2012; inputs traced to their source; **What if…** (pending application, group cover at 50%, the amount) recalculates live | **Recommended action** and the exact tool calls the desk will run if Sophie approves |
| AI reasoning | `…/items/2` (and `/3`) | How the suggestion was reached: **evidence (screened) → findings → manual rule → suggested outcome**, every step cited; what would change it | Evidence reasoning, **similar decisions** (19 of 23 removed), **agent activity** (the MCP tool calls, under Sophie's permissions) |
| Decisions | `…/decisions` | Exclusion review (timeline, AI suggestion vs underwriter), loading review (**override reason required**, review task), **disclosure record** stored as data with the exact wording and the duty that applied | Close: Isla's agent sends the variation and drafts the adviser letter |
| Adviser letter | `…/letter` | The letter to Daniel Moretti: each decision in plain English, the duty that applied, access to information, review, IDR and AFCA, no premiums | Drafted by Isla's agent; the guardrails replace it if it contains a figure the engine didn't produce |
| Rules studio | `/desk/rules` | Rule sets as data; FIN-NV live v3.0 vs **draft v3.1** vs Caldova Life v2.2 (editable rows); **48 of 48 tests**; **impact simulation** (412 decisions re-run, 6 open cases change, including Aisha's); approval timeline; send for compliance review, approve as compliance | **Change note**, a version for advisers and edge cases — the rules assistant |
| Agents and their working | `/desk/agents` | Every task's latest result: tool calls, sources, raw output, prompt and system instructions; run any of them again, live or offline | All of them |
| Audit | `/desk/audit` | AI recommendations (model, prompt version, agent version, status, who accepted or changed them), redactions, decisions, notes, disclosure answers, rules engine runs, every tool call | |

| Customer 360 | Relationship map | Decision logic |
|---|---|---|
| ![Customer 360](res/desk-customer-360.png) | ![Relationship map](res/desk-relationship-map.png) | ![Decision logic](res/desk-decision-logic.png) |
| **AI reasoning** | **Decisions** | **Rules studio** |
| ![AI reasoning](res/desk-ai-reasoning.png) | ![Decisions](res/desk-decisions.png) | ![Rules studio](res/desk-rules-studio.png) |

## Walkthrough

| Step | What Sophie sees | What's happening underneath |
|---|---|---|
| 1. Request arrives | Aisha's customer 360 shows the new request and a flag: a linked record appeared on 20 Nov. | Nadia's intake agent creates the case with three decision items. The link-finding agent searches both books through the desk's Dataverse tools. |
| 2. Relationship map | The pending Caldova Life application, group cover, 2019 claim and her husband (details restricted). Life cover on Aisha: $2.46m against a $2.03m guideline. | The map is built from the records' relationships; security roles decide what Sophie can open. The cover total comes from the rules engine, not the AI. |
| 3. Genetic screen | Banner: one passage withheld from the specialist letter. | The genetic screen agent redacts the working copy and logs it. The original stays in the secured store; no tool returns it. |
| 4. Insurability increase | Five contractual checks pass; one guideline check is amber. Switching off the pending application clears it. The AI recommends approving (a contractual right) and sharing the exposure note. Sophie approves. | The engine evaluates NV-GIO-2012 v4.1 and the financial guideline. On approval the desk runs the planned calls and writes a linked note on the application. |
| 5. Exclusion review | An evidence chain from four sources to NV-2012 · MSK-07, suggesting removal; 19 of 23 similar decisions removed the exclusion. Sophie agrees. | The reasoning agent reads the screened evidence and a claim summary (medical file restricted). Similar decisions come from a search over past decisions in both books. |
| 6. Loading review | The AI suggests removing the loading. Sophie reduces it to +25% instead and records why. | Her override is stored against the AI recommendation, with her reason and a review task for Nov 2027. |
| 7. Close | Variation sent to the admin system, adviser letter drafted, new disclosure answers stored with their wording and the duty that applied. | Isla's agent calls the admin system's MCP tool (it refuses until every item is decided). Disclosure Q&A rows are written. |
| 8. Rules owner | Aisha's case exposes a gap: at 39 the Northvale guideline allows 15 × income and Caldova Life 25 ×. Grace drafts an alignment for ages 18–49; the simulation shows 6 open cases would change, including Aisha's. It goes to compliance. | A draft rule version, 48 test cases (12 suggested by AI and reviewed by Grace) and a simulation against the open cases. Nothing changes until it's approved and effective. |

The presenter click-path is in [agent-demo.md](agent-demo.md#the-underwriting-desk).

## The agents

Five new Foundry agents work on the desk, with two of the team's agents. All share `UnderwritingAgentBase` (AI Search over `uw_knowledge`, web search, the MCP tool filtered to their allow-list) and the **desk guardrails** (`UnderwritingAgentBase.DeskGuardrails`): two entities and security roles, the engine does every figure, screened copies only, a person decides, cite every finding, pass the run id, return JSON for small screen panels.

| Agent | Foundry name | Supports | Desk task(s) | MCP tools | Returns |
|---|---|---|---|---|---|
| 🛡️ Genetic Screen | `uw-genetic-screen-agent` | Quinn, Quality & Compliance Lead | Screen every document on arrival | `documents_list`, `screen_genetic` | banner + documents screened |
| 📥 Intake & Triage | `uw-intake-agent` | Nadia, New Business Officer | Split the request into decision items | `dataverse_query`, `documents_list`, `dataverse_create` (+ the workbench tools) | items (contractual or judgement) |
| 🔗 Link-finding | `uw-link-agent` | Sophie, Senior Underwriter | Find linked records across both books; draft the exposure note | `dataverse_search`, `dataverse_query`, `rules_evaluate`, `documents_list` | what you need to know, link found, suggested, why / why not, exposure note |
| 🧩 Evidence Reasoning | `uw-reasoning-agent` | Sophie | Item 1 recommended action; item 2 evidence chain; item 3 loading suggestion | `screen_genetic`, `documents_read`, `dataverse_query`, `manual_lookup`, `rules_evaluate`, `dataverse_searchDecisions`, `dataverse_create` | action / evidence chain / loading, with cites and confidence |
| 📚 Similar Decisions | `uw-similar-decisions-agent` | Sophie | How comparable cases went, and why the outliers differed | `dataverse_searchDecisions`, `manual_lookup` | summary, comparable because, outliers |
| 📜 Policy Issue & Communications | `uw-issue-agent` | Isla, Policy Issue & Communications Officer | Send the variation (when asked) and draft the adviser letter | `admin_sendVariation`, `admin_getPolicy`, `dataverse_query` (+ the workbench tools) | Markdown letter |
| 📐 Rules Assistant | `uw-rules-agent` | Grace, Rules Owner | Change note, version for advisers, edge cases | `rules_getRuleSet`, `rules_runTests`, `rules_simulate`, `manual_lookup` | change note, adviser version, edge cases, impact |

## MCP tools

Served at `/mcp` (label `caldova-uw-mcp`) beside the workbench's tools (`src/backend/Mcp/DeskMcpTools.cs` → `src/backend/Desk/DeskTools.cs`). Every call is logged with the run it belongs to (agents pass `runId`) and shown on screen; display names use the dotted form (`screen.genetic(specialist.pdf) → 1 redaction`).

| Tool | What it does | Guard |
|---|---|---|
| `dataverse_search` | Everything connected to a person across both books | Security trimming: the spouse shows as restricted; claims are summaries |
| `dataverse_query` | Reads a table: `uw_case`, `uw_request_item`, `policy`, `application`, `group_cover`, `claims`, `disclosure`, `decision`, `ai_recommendation`, `note`, `treaty`, `contact` | Claims summary only |
| `dataverse_create` | Creates an `ai_recommendation` or a `uw_request_item` | Notes, decisions and anything else need a person |
| `dataverse_searchDecisions` | Similar past decisions (lumbar exclusion or build loading reviews) | |
| `documents_list`, `documents_read` | The case's documents; a screened working copy | Refuses a document that isn't screened; never returns the withheld passage |
| `screen_genetic` | Screens a document, redacts predictive genetic test content, logs the audit id | The original stays in the secured store |
| `manual_lookup` | A rule from either book's manual or the policy terms | |
| `rules_evaluate` | The rules engine: `NV-GIO-2012`, `guidelines` (EXP-01, FIN-NV-03, treaty), `MSK`, `BUILD`; what-if inputs | Logged as an engine run |
| `rules_getRuleSet`, `rules_runTests`, `rules_simulate` | The FIN-NV draft beside live and Caldova Life; the 48 tests; the impact simulation | Read and run only; approval is a person's |
| `admin_getPolicy`, `admin_sendVariation` | The Northvale admin system | `admin_sendVariation` refuses until every item is decided |

## How the AI shows its working

- **AI recommendations.** Every result is stored with the agent, model, prompt version (a hash of its instructions), agent version, response id, sources, tool calls and guardrail notes. Its status moves from *Proposed* to *Accepted* or *Overridden* (with the reason and the person) or *Superseded* by a later run.
- **People decide.** The agent's planned calls (for example the note on the linked application) run only when Sophie approves, logged as her approval of that recommendation. An override needs a reason. The variation needs every item decided. Rule changes need passing tests, a simulation and compliance approval.
- **Guardrails on output** (`DeskGuard`). Every dollar amount and income multiple an agent writes must be one the engine or the records produce; every citation must resolve to a screened page, a record, a rule or a knowledge title (never the withheld page); planned calls come from an allow-list; outcomes are normalised. Anything else is replaced with the engine's wording and the correction is shown with the recommendation.
- **Live, prefetch and offline.** With Foundry configured, each task runs its Foundry agent; on Azure the agent calls the tools through MCP. Locally (no public MCP URL) the desk runs the agent's tool calls and puts the results in the prompt. Without Foundry, or if a run fails, the result is replayed offline from the same records and rules engine and the screen says so. At most three live runs run at once; a rate-limited run retries and its failed attempt's tool calls move to the audit.

## Rules as data

`src/backend/Desk/DeskRules.cs` is the desk's rules engine and the single source of its figures: the insurability option (GIO-01–06), EXP-01, FIN-NV v3.0, the treaties, the musculoskeletal and build rules of both books, the draft alignment, the tests and the simulation. Caldova Life's rows come from `UnderwritingManual` (income multiples, retention and automatic limits, the back and build bands), so the workbench and the desk share one set of numbers. The scenario's records are in `DeskSeed.cs`. The knowledge documents `ai-search/uw_knowledge/desk-*.json` and `case-uw-2026-10277.json` describe the same rules for the agents, and `DeskGuard.GuideTitles` lists the titles they may cite.

## From this scenario to production

| Here | In production |
|---|---|
| Records in memory (`DeskState`), shaped like Dataverse tables | Dataverse: people, cover, cases, decision items, evidence, disclosure answers, decisions, redactions, rule versions and AI recommendations, with security roles across the two insurer entities and auditing |
| Blazor screens | Power Apps code apps (React/TypeScript) or any front end on the Dataverse Web API — the same tables could drive another team's screens |
| `DeskRules` | Rules stored as versioned Dataverse rows with an evaluator (for example a plug-in or an Azure Function), tests and simulation as rows too |
| The desk's MCP tools | The Dataverse MCP server plus custom MCP tools for the rules engine, document store, admin systems and reinsurers |
| Foundry agents | Foundry agents (or Copilot Studio) with models in Australian regions — this deployment uses a Data Zone deployment of gpt-5.5, so move to an Australian region before real data |
| `screen_genetic` | A screening step in the document pipeline, before documents are stored for review |

## Run it

```powershell
dotnet run --project src/backend/uw-backend.csproj     # http://localhost:5212/desk
```

The desk starts **on the morning the request arrived**, with the agents' offline results in place and nothing decided. **Replay the request arriving** resets the case and runs every agent again (live when Foundry is configured: about a minute locally, two on Azure); **Reset to the morning** goes back. Each AI panel has **Run live** to run that agent again. The state is in memory: restarting the app resets it.

Try an agent on the desk case from its page (`/agents/link`, `/agents/reasoning`, …: pick **UW-2026-10277**), or from the CLI:

```powershell
cd src/agent
dotnet run -- --link "What is linked to Aisha Khan across both books on UW-2026-10277?"
```
