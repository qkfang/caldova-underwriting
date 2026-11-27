# The underwriting desk — AI that shows its working

> **Underwriting Team in a Day** — Caldova Group (fictional). The desk is at `/desk` in the backend app. Every person, policy, adviser, business and figure in it is fictional; the laws and codes it mentions are real Australian settings.

Caldova Group bought **Northvale Life**'s retail book, which is now closed to new business. **Sophie Turner**, a senior underwriter, works alterations and reinstatements on it at **one desk for two books**: she sees everything linked to the same person in the **Caldova Life** book as well. Agents on **Microsoft Foundry** screen out genetic test content, split each request into decision items, find linked records, reason from the evidence to the manual and find similar past decisions. They show their working, the rules engine produces every figure, and people decide: **Nadia Rahman** confirms intake, Sophie decides each item, **Helen Zhao** (Chief Underwriter) co-signs anything above Sophie's authority, **Isla Bennett** approves the adviser letter, **Grace Liu** changes the rules — as data, with tests and a simulation — and **Quinn Harper** approves the change for compliance.

![Desk home: pick a scenario](res/desk-home.png)

## Four scenarios

The desk home is a list of scenarios. Pick one and **step through** it — one agent session at a time, each followed by the person who reviews it — or **run it end to end**.

| Scenario | Case | The request | What it shows | How it ends |
|---|---|---|---|---|
| 🏠 **Aisha Khan**, 39, pharmacist, Brunswick VIC | `UW-2026-10277` | Increase life cover +$500,000 (home purchase); remove a lumbar spine exclusion; review a +50% build loading | Two requests for more cover in one week across both books (total $2.46m against a $2.03m guideline); a genetic passage withheld from the specialist letter; Sophie **overrides** the AI on the loading, with a reason; the case exposes a rules gap | Increase approved and exposure note shared · exclusion removed · loading reduced to +25% with a Nov 2027 review · FIN-NV alignment tested, simulated (6 open cases change) and approved by compliance |
| 👶 **Liam O'Connor**, 41, teacher, Geelong VIC | `UW-2026-10301` | Increase life cover +$250,000 (birth of a child); change to non-smoker rates | A salary continuance claim open in the **other book** fails GIO-05 — something Northvale's own records can't show; nothing to withhold; non-smoker rates from the next anniversary | Increase **on hold** until the claim closes (window ends Thu 31 Dec 2026), with a follow-up task · non-smoker rates from 9 Mar 2027 · coordination note to the claims team |
| 🔁 **Rohan Mehta**, 46, café owner, Fremantle WA | `UW-2026-10315` | Reinstate a policy that lapsed on 12 Aug 2026 (expired card); terms for high blood pressure diagnosed since the lapse | Reinstatement conditions are contractual (NV-REIN); Caldova Life rated **the same condition** +25% on his income protection four months ago, so the terms stay consistent; a decline would need the Chief Underwriter | Reinstated with +25% on life and TPD, review in Nov 2028 |
| 💍 **Ella Brooks**, 36, emergency physician, Newcastle NSW | `UW-2026-10322` | Increase life cover +$500,000 (marriage); remove a scuba diving exclusion | A same-name record that **isn't her** is ruled out; she volunteered a genetic test result, which is withheld; Northvale cover would be **$200k above Reinsurer A's automatic limit**, so the increase needs a facultative referral and **Helen Zhao's co-signature** | Increase approved and co-signed, $200k referred to Reinsurer A · diving exclusion removed · data-quality note to the customer master |

The rules engine (not the AI) produces every figure: for example, Aisha's option passes all five conditions in 26 days and her total cover is $2.46m (over the $2.03m guideline by $435k, but $1.71m without the pending application); Ella's total of $3.1m is within her $3.98m guideline, but Northvale cover of $2.7m is above the treaty's $2.5m automatic limit. The scenarios live in `src/backend/Desk/DeskScenarios.cs`.

## The walkthrough

`/desk/run/{scenario}` (for example `/desk/run/liam-oconnor`) walks a scenario as tabs, one per step:

**Request arrives → Genetic screen → Intake → Linked records → (Similar decisions →) Item 1 … Item n → Close the case** — and, where the case exposes a rules gap, **Rules change → Compliance review**.

![Walkthrough: an agent session and its human review](res/desk-walkthrough.png)

Each step has two panels:

- **The agent session.** The agent, the person it supports and its Foundry name; *what Sophie sees* and *what's happening underneath*; then tabs:
  - **Session** — the run (live on Foundry or offline replay, model, agent version, run id, duration, attempts, the AI recommendation id), a **timeline** of everything that happened (queued, prompt built, sent, each MCP tool call with its result, model busy and retried, response received, guardrails checked, stored) and the agent's **output as it streams**, plus the Foundry response items (MCP calls, knowledge and web searches, reasoning, the answer).
  - **Result** — the agent's result as the desk stores it, its status and who acted on it, and a link to where it appears on the desk.
  - **Prompt** — exactly what the agent was sent, including any reviewer feedback.
  - **Raw output** and **Instructions** — the agent's text, and its system instructions and MCP tool allow-list.
- **The human review.** Who reviews this step, what they decide, and every review recorded on it:
  - Nadia **confirms** the decision items; Sophie **shares** (or doesn't share, with a reason) the note the link-finding agent drafted, or confirms what matters.
  - On each item Sophie sees the AI's suggestion, every outcome (outcomes the rules engine rules out are disabled; outcomes above her authority are flagged), a **reason** when she doesn't follow the AI, an optional review task, and the exact calls the desk runs on approval. **Use the scenario's decision** pre-fills what she decides in the scenario.
  - Outcomes above her authority wait for **Helen Zhao**, who **co-signs** or **sends it back** with a reason; only then do the planned calls run (for example the facultative referral).
  - Isla **approves the adviser letter**; Grace **sends the rule change for compliance review**; Quinn **approves** it or returns it.
  - Anyone can **return the work to the agent with feedback**: the agent runs again with the feedback in its prompt, and both results stay in the audit.
  - A **Guardrails** card shows what was checked before anyone saw the result: figures, citations, withheld pages, planned calls and any corrections.

The run bar at the top shows progress and runs the scenario:

| Control | What it does |
|---|---|
| **Live agents on Foundry** | Runs each agent live (when Foundry is configured) or as an offline replay |
| **▶ Run next step** | Runs the next step's agent (or lodges the request) |
| **⏩ Run to the end** | Runs every step in order. **Pause for each person's review** stops at each review for you to act on screen; **Follow the scenario's script** records each review as the scenario scripts it (marked *scripted*) |
| **↺ Start from the arrival** / **Reset to this morning** | Before the request arrives, or with the agents' offline results in and nothing reviewed |

Every scenario starts on the morning its request arrived, with the agents' offline results in. **Step through** on the desk home starts an untouched scenario from the arrival, so you run each agent yourself; **Run end to end** does the same and runs every step, with live agents when Foundry is configured and each review as the scenario scripts it.

## The screens

The screens follow the scenario paper's screen flow: **Customer 360 → Relationship map → Case → Decision logic → AI reasoning → Decisions → Rules studio**, for whichever scenario is on screen (the top bar shows it). They share one style file (`wwwroot/css/desk.css`).

| Screen | Route | What you see | The AI on it |
|---|---|---|---|
| Desk home | `/desk` | The scenarios with their progress; the desk's agents; guardrails | |
| Walkthrough | `/desk/run/{scenario}` | Every step as a tab: the agent session and its human review | All of them, with their sessions |
| Customer 360 | `/desk/customers/{person}` | Policy and terms (and status, e.g. lapsed), the open request, **Across the Caldova Group** (applications, group cover, claims, other policies, restricted relatives, possible matches), disclosure history | **What you need to know** — the link-finding agent |
| Relationship map | `/desk/customers/{person}/map` | People, policies, applications, claims, advisers, treaties and the case **by book** (or radial, or timeline); **life cover** from the rules engine against the guideline; restricted records and possible matches | **Link found** — share the note (a person approves it), or **Why?** |
| Case | `/desk/cases/{case}` | The request's decision items with their status; the **genetic screen banner** | Each item's suggestion; similar decisions; tasks |
| Decision logic | `…/items/{n}` (contractual items) | The option or reinstatement as a flow: **contractual** conditions with clauses, **guidelines** EXP-01, FIN-NV-03, TRT-NV-2012; inputs traced to their source; **What if…** | **Recommended action**, the calls the desk will run, and the decision |
| AI reasoning | `…/items/{n}` (judgement items) | **Evidence (screened) → findings → manual rule → suggested outcome**, every step cited; what would change it; the evidence timeline | Evidence reasoning, **similar decisions**, **agent activity**, and the decision |
| Decisions | `…/decisions` | Every item with its evidence, the AI's suggestion and the decision (reason, review task, co-signature); the **disclosure record**; tasks | Close: Isla's agent sends the variation and drafts the letter |
| Adviser letter | `…/letter` | The letter to the adviser: each decision in plain English, the duty that applied, access to information, review, IDR and AFCA, no premiums | Drafted by Isla's agent; Isla approves it |
| Rules studio | `/desk/rules` | FIN-NV live v3.0 vs **draft v3.1** vs Caldova Life v2.2; **48 of 48 tests**; **impact simulation** (412 decisions re-run, 6 open cases change); approval | **Change note**, adviser version, edge cases — the rules assistant |
| Audit | `/desk/audit?case={case}` | Per scenario: AI recommendations, **human reviews**, redactions, decisions, notes and tasks, disclosure answers, rules engine runs, every tool call | |

| Customer 360 | Relationship map | Decision logic |
|---|---|---|
| ![Customer 360](res/desk-customer-360.png) | ![Relationship map](res/desk-relationship-map.png) | ![Decision logic](res/desk-decision-logic.png) |
| **AI reasoning** | **Decisions** | **Rules studio** |
| ![AI reasoning](res/desk-ai-reasoning.png) | ![Decisions](res/desk-decisions.png) | ![Rules studio](res/desk-rules-studio.png) |
| **Case** | **Adviser letter** | **Audit** |
| ![Case](res/desk-case.png) | ![Adviser letter](res/desk-adviser-letter.png) | ![Audit](res/desk-audit.png) |

The presenter click-path is in [agent-demo.md](agent-demo.md#the-underwriting-desk).

## The agents

Five Foundry agents work on the desk, with two of the team's agents. All share `UnderwritingAgentBase` (AI Search over `uw_knowledge`, web search, the MCP tool filtered to their allow-list) and the **desk guardrails** (`UnderwritingAgentBase.DeskGuardrails`): two entities and security roles, possible matches aren't the same person, the engine does every figure, screened copies only, people decide (and the Chief Underwriter co-signs above Sophie's authority), cite every finding, address reviewer feedback, pass the run id and case number, return JSON for small screen panels.

| Agent | Foundry name | Supports | Desk task(s) | MCP tools | Returns |
|---|---|---|---|---|---|
| 🛡️ Genetic Screen | `uw-genetic-screen-agent` | Quinn, Quality & Compliance Lead | Screen every document on arrival | `documents_list`, `screen_genetic` | banner + documents screened |
| 📥 Intake & Triage | `uw-intake-agent` | Nadia, New Business Officer | Split the request into decision items | `dataverse_query`, `documents_list`, `dataverse_create` (+ the workbench tools) | items (contractual or judgement) |
| 🔗 Link-finding | `uw-link-agent` | Sophie, Senior Underwriter | Find linked records across both books; draft the note for the team that needs it | `dataverse_search`, `dataverse_query`, `rules_evaluate`, `documents_list` | what you need to know, link found, suggested, why / why not, note |
| 🧩 Evidence Reasoning | `uw-reasoning-agent` | Sophie | A recommended action on each contractual item; an evidence chain on each judgement item; the outcome is one of the item's options | `screen_genetic`, `documents_read`, `dataverse_query`, `manual_lookup`, `rules_evaluate`, `dataverse_searchDecisions`, `dataverse_create` | action or evidence chain, with cites and confidence |
| 📚 Similar Decisions | `uw-similar-decisions-agent` | Sophie | How comparable cases went, and why the outliers differed | `dataverse_searchDecisions`, `manual_lookup` | summary, comparable because, outliers |
| 📜 Policy Issue & Communications | `uw-issue-agent` | Isla, Policy Issue & Communications Officer | Send the variation (when asked) and draft the adviser letter | `admin_sendVariation`, `admin_getPolicy`, `dataverse_query` (+ the workbench tools) | Markdown letter |
| 📐 Rules Assistant | `uw-rules-agent` | Grace, Rules Owner | Change note, version for advisers, edge cases | `rules_getRuleSet`, `rules_runTests`, `rules_simulate`, `manual_lookup` | change note, adviser version, edge cases, impact |

## MCP tools

Served at `/mcp` (label `caldova-uw-mcp`) beside the workbench's tools (`src/backend/Mcp/DeskMcpTools.cs` → `src/backend/Desk/DeskTools.cs`). Every call works on one scenario's case — found by the `runId` in the agent's prompt, or its `caseNumber` — and is logged with the run it belongs to and shown on screen; display names use the dotted form (`screen.genetic(specialist.pdf) → 1 redaction`).

| Tool | What it does | Guard |
|---|---|---|
| `dataverse_search` | Everything connected to a person across both books, including possible matches | Security trimming: relatives show as restricted; claims are summaries; a possible match is marked as name-only |
| `dataverse_query` | Reads a table: `uw_case`, `uw_request_item` (with each item's outcomes), `policy`, `other_policy`, `application`, `group_cover`, `claims`, `disclosure`, `decision`, `ai_recommendation`, `note`, `task`, `treaty`, `contact` | Claims summary only; other policies' decisions as summaries |
| `dataverse_create` | Creates an `ai_recommendation` or a `uw_request_item` | Notes, tasks, decisions and anything else need a person |
| `dataverse_searchDecisions` | Similar past decisions (lumbar exclusion, build loading, smoker status, treated blood pressure, diving exclusion) | |
| `documents_list`, `documents_read` | The case's documents; a screened working copy | Refuses a document that isn't screened; never returns a withheld passage |
| `screen_genetic` | Screens a document, redacts predictive genetic test content, logs the audit id | The original stays in the secured store |
| `manual_lookup` | A rule from either book's manual or the policy terms | |
| `rules_evaluate` | The rules engine: `NV-GIO-2012`, `NV-REIN`, `guidelines` (EXP-01, FIN-NV-03, treaty), `MSK`, `BUILD`, `SMK`, `CVS`, `PUR`; what-if inputs | Logged as an engine run |
| `rules_getRuleSet`, `rules_runTests`, `rules_simulate` | The FIN-NV draft beside live and Caldova Life; the 48 tests; the impact simulation | Read and run only; approval is a person's |
| `admin_getPolicy`, `admin_sendVariation` | The Northvale admin system | `admin_sendVariation` refuses until every item is decided, and co-signed where that's needed |

## How the AI shows its working

- **AI recommendations.** Every result is stored with the agent, model, prompt version (a hash of its instructions), agent version, response id, sources, tool calls, what the guardrails checked and any corrections. Its status moves from *Proposed* to *Accepted*, *Overridden* (with the reason and the person) or *Returned* (with the feedback), or *Superseded* by a later run. The genetic screen's result is *Applied* — an automatic control, not a decision — and similar decisions are *Considered* by whoever decides the item.
- **People decide.** The planned calls for an outcome (a note, a follow-up task, a facultative referral) run only when Sophie decides it — and, above her authority, only when Helen co-signs — logged as their approval of that recommendation. Not following the AI needs a reason. The variation needs every item decided. Rule changes need passing tests, a simulation and compliance approval.
- **Guardrails on output** (`DeskGuard`). Every dollar amount and income multiple an agent writes must be one the engine or the records produce; every citation must resolve to a screened page, a record, a rule or a knowledge title (never a withheld page, even inside a page range); planned calls come from the item's approved actions; outcomes are mapped to the item's options. Anything else is replaced with the engine's wording and the correction is shown with the recommendation.
- **Live, prefetch and offline.** With Foundry configured, each task runs its Foundry agent and the walkthrough streams its output; on Azure the agent calls the tools through MCP. Locally (no public MCP URL) the desk runs the agent's tool calls and puts the results in the prompt. Without Foundry, or if a run fails, the result is replayed offline from the same records and rules engine, and the session says so. At most three live runs run at once; a rate-limited run retries and its failed attempt's tool calls move to the audit.

## Rules as data

`src/backend/Desk/DeskRules.cs` is the desk's rules engine and the single source of its figures: the insurability option (GIO-01–06), reinstatement (REIN-01–04), EXP-01, FIN-NV v3.0, the treaties, both books' back, build, smoker status, blood pressure and diving rules, the draft alignment, the tests and the simulation. Caldova Life's rows come from `UnderwritingManual` (income multiples, retention and automatic limits), so the workbench and the desk share one set of numbers. The scenarios' records, items, outcomes and offline results are in `DeskScenarios.cs`; shared data (people, treaties, past decisions, the simulation's open cases) is in `DeskSeed.cs`. The knowledge documents `ai-search/uw_knowledge/desk-*.json` and `case-uw-2026-*.json` describe the same rules and cases for the agents, and `DeskGuard.GuideTitles` lists the titles they may cite.

## From this scenario to production

| Here | In production |
|---|---|
| Records in memory (`DeskHub`, one `DeskState` per scenario), shaped like Dataverse tables | Dataverse: people, cover, cases, decision items, evidence, disclosure answers, decisions, reviews, tasks, redactions, rule versions and AI recommendations, with security roles across the two insurer entities and auditing |
| Blazor screens | Power Apps code apps (React/TypeScript) or any front end on the Dataverse Web API |
| `DeskRules` | Rules stored as versioned Dataverse rows with an evaluator (for example a plug-in or an Azure Function), tests and simulation as rows too |
| `DeskWalkthrough` and the human reviews | A workflow (Power Automate or Durable Functions) with approval steps and an authority matrix |
| The desk's MCP tools | The Dataverse MCP server plus custom MCP tools for the rules engine, document store, admin systems and reinsurers |
| Foundry agents | Foundry agents (or Copilot Studio) with models in Australian regions — this deployment uses a Data Zone deployment of gpt-5.5, so move to an Australian region before real data |
| `screen_genetic` | A screening step in the document pipeline, before documents are stored for review |

## Run it

```powershell
dotnet run --project src/backend/uw-backend.csproj     # http://localhost:5212/desk
```

Pick a scenario on `/desk`. The state is in memory: restarting the app resets every scenario to its morning. Each AI panel on the desk's screens also has **Run live** and a **Session →** link to the agent's session in the walkthrough.

Try an agent on a desk case from its page (`/agents/link`, `/agents/reasoning`, …: pick a desk case such as **UW-2026-10301**), or from the CLI:

```powershell
cd src/agent
dotnet run -- --link "What is linked to Liam O'Connor across both books on UW-2026-10301?"
```
