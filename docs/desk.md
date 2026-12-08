# The underwriting desk — AI that shows its working

> **Underwriting Team in a Day** — Caldova Group (fictional). The desk is at `/desk` in the backend app. Every person, policy, adviser, business and figure in it is fictional; the laws and codes it mentions are real Australian settings.

Caldova Group bought **Northvale Life**'s retail book, which is now closed to new business. **Sophie Turner**, a senior underwriter, works alterations and reinstatements on it with the **Caldova Life** book in view: she sees everything linked to the same person across the group. Agents on **Microsoft Foundry** screen out genetic test content, split each request into decision items, find linked records, reason from the evidence to the manual and find similar past decisions. They show their working, the rules engine produces every figure, and people decide: **Nadia Rahman** confirms intake, Sophie decides each item, **Helen Zhao** (Chief Underwriter) co-signs anything above Sophie's authority, **Isla Bennett** approves the adviser letter, **Grace Liu** changes the rules — as data, with tests and a simulation — and **Quinn Harper** approves the change for compliance.

![Desk home: the agents, the day's tiles and the open cases](res/desk-home.png)

## The desk

The desk is laid out like the team's day-to-day application: the rail on the left has **Home**, **Cases**, **Customers**, **Audit** and the **Rules studio**, and the top bar shows the case you're in, where the records live (Dataverse) and who's signed in.

| Screen | Route | What it's for |
|---|---|---|
| **Home** | `/desk` | The desk's agents first — what each does, the person it supports, its runs today and what it's working on now — then the day's tiles (open cases, waiting for a person, waiting for co-signature, agents working, closed) and the open cases |
| **Cases** | `/desk/run` (also `/desk/cases`) | Every case with its customer, request, received date and adviser, **status** (*New*, *With Nadia*, *With Sophie*, *With Helen*, *Agents working*, *Returned to an agent*, *Closed*), the next action and progress. Search by case, customer, place, policy, adviser or request, and filter by status (`?show=waiting`, `?q=geelong`) |
| **Customers** | `/desk/customers` | Every customer with their Northvale Life policy, what's linked in Caldova Life (applications, group cover, other policies, claims, restricted relatives, possible matches — or *nothing linked*) and their open request; a row opens the customer 360 |
| **Case workflow** | `/desk/run/{case}` | One case, step by step: each agent session beside the person who reviews it ([below](#the-case-workflow)) |

![Cases: the queue with status, next action and progress](res/desk-cases.png)

## Ten cases

When the app starts, the queue stands as it would on a working desk: the requests arrived between Tue 24 and Fri 27 Nov 2026, the older ones are further along, one case is closed and one is waiting for Helen's co-signature. Restarting the app, or **⋯ → Restore every case to the start of day** on the case list, puts every case back there. On a case (in the case list or its workflow), **⋯ → Reset request** takes it back to before the request arrived, so it looks brand new, every agent runs again and every review is done again; **⋯ → Restore the start-of-day state** puts that case back where it stood this morning.

| Case | Customer | The request | What it shows | Decisions | Start of the day |
|---|---|---|---|---|---|
| `UW-2026-10277` | **Aisha Khan**, 39, pharmacist, Brunswick VIC | Increase life cover +$500,000 (home purchase); remove a lumbar spine exclusion; review a +50% build loading | Two requests for more cover in one week across both books (total $2.46m against a $2.03m guideline); a genetic passage withheld from the specialist letter; Sophie **overrides** the AI on the loading, with a reason; the case exposes a rules gap | Increase approved and exposure note shared · exclusion removed · loading reduced to +25% with a Nov 2027 review · FIN-NV alignment tested, simulated (6 open cases change) and approved by compliance | With Nadia: confirm the decision items |
| `UW-2026-10301` | **Liam O'Connor**, 41, teacher, Geelong VIC | Increase life cover +$250,000 (birth of a child); change to non-smoker rates | A salary continuance claim open in the **other book** fails GIO-05 — something Northvale's own records can't show; non-smoker rates from the next anniversary | Increase **on hold** until the claim closes (window ends Thu 31 Dec 2026), with a follow-up task · non-smoker rates from 9 Mar 2027 · coordination note to the claims team | With Sophie: decide item 1 |
| `UW-2026-10315` | **Rohan Mehta**, 46, café owner, Fremantle WA | Reinstate a policy that lapsed on 12 Aug 2026 (expired card); terms for high blood pressure diagnosed since the lapse | Reinstatement conditions are contractual (NV-REIN); Caldova Life rated **the same condition** +25% on his income protection four months ago, so the terms stay consistent; a decline would need the Chief Underwriter | Reinstated with +25% on life and TPD, review in Nov 2028 | Closed |
| `UW-2026-10322` | **Ella Brooks**, 36, emergency physician, Newcastle NSW | Increase life cover +$500,000 (marriage); remove a scuba diving exclusion | A same-name record that **isn't her** is ruled out; she volunteered a genetic test result, which is withheld; Northvale cover would be **$200k above Reinsurer A's automatic limit**, so the increase needs a facultative referral and **Helen Zhao's co-signature** | Increase approved and co-signed, $200k referred to Reinsurer A · diving exclusion removed · data-quality note to the customer master | With Helen: co-sign item 1 |
| `UW-2026-10329` | **Mia Thompson**, 34, primary school teacher, Ballarat VIC | Remove a mental health exclusion on TPD | One episode of anxiety in 2015, nothing since (NV-2012 · MH-04); a genetic passage withheld from the psychologist's report; Caldova Life accepted her income protection on standard terms in 2024 | Exclusion removed | With Sophie: confirm the linked records |
| `UW-2026-10334` | **Arjun Pillai**, 44, electrical estimator, Penrith NSW | Increase life cover +$400,000 (home purchase); change the TPD occupation class | The home purchase settled 137 days before the request, so GIO-02 fails (the window ended Sun 11 Oct 2026); an estimator, 85% at a desk, since Feb 2025 (NV-2012 · OCC-03) | Increase needs full underwriting (follow-up task) · class C → A from the next anniversary | With Nadia: confirm the decision items |
| `UW-2026-10338` | **Lucy Henderson**, 52, nurse unit manager, Sandy Bay TAS | Reinstate a policy that lapsed on 14 Oct 2025 | 409 days since the lapse, so REIN-01 fails and the AI recommends new cover; Northvale's reminders went to an old address while her Caldova Life group record had her current one — Sophie reinstates **by exception**, with a reason, and **Helen co-signs** | Reinstated by exception · address update note to the customer master team | With Nadia: confirm the decision items |
| `UW-2026-10341` | **Tomás Alvarez**, 38, mining engineer, Townsville QLD | Increase life cover +$750,000 (birth of twins); remove a private flying exclusion | $750k asked against the option's $500k cap: $500k under the option, $250k fully underwritten; more than 400 hours as pilot in command (NV-2012 · PUR-07) | $500k approved, the rest to be underwritten (follow-up task) · flying exclusion removed | With Sophie: confirm the linked records |
| `UW-2026-10346` | **Fatima Haddad**, 47, chartered accountant, Parramatta NSW | Review a +100% type 2 diabetes loading | HbA1c averaging 6.4% over two years on metformin alone (NV-2012 · END-02); *nothing linked* in Caldova Life is itself a finding | Loading reduced to +50%, with a review task for Nov 2028 | With Nadia: confirm the decision items |
| `UW-2026-10350` | **Oliver Grant**, 58, beef cattle farmer, Gympie QLD | Cancel trauma cover ($200,000) | The owner's right (NV-ALT) — but a Caldova Life trauma application through another adviser is still being underwritten (ALT-04), so Sophie confirms first, without telling one adviser about the other's application | Cancellation on hold until the adviser confirms · replacement note to the Caldova Life underwriter | With Nadia: confirm the decision items |

The rules engine (not the AI) produces every figure: for example, Aisha's option passes all five conditions in 26 days and her total cover is $2.46m (over the $2.03m guideline by $435k, but $1.71m without the pending application); Ella's total of $3.1m is within her $3.98m guideline, but Northvale cover of $2.7m is above the treaty's $2.5m automatic limit. The cases live in `src/backend/Desk/DeskScenarios.cs` (the first four) and `DeskScenarios.Queue.cs` (the other six).

## The case workflow

`/desk/run/{case}` (for example `/desk/run/liam-oconnor`) shows a case's steps as tabs:

**Request arrives → Genetic screen → Intake → Linked records → (Similar decisions →) Item 1 … Item n → Close the case** — and, where the case exposes a rules gap, **Rules change → Compliance review**.

![Case workflow: an agent session and its human review](res/desk-walkthrough.png)

Each step has two panels:

- **The agent session.** The agent, the person it supports and its Foundry name; *what Sophie sees* and *what's happening underneath*; then tabs:
  - **Session** — the run (where it ran — Microsoft Foundry, or the rules engine from the case's records when no model is used; model, agent version, run id, duration, attempts, the recommendation id), a **timeline** of everything that happened (queued, prompt built, sent, each MCP tool call with its result, model busy and retried, response received, guardrails checked, stored) and the agent's **output as it streams**, plus the Foundry response items (MCP calls, knowledge and web searches, reasoning, the answer).
  - **Result** — the agent's result as the desk stores it, its status and who acted on it, and a link to where it appears on the desk.
  - **Prompt** — exactly what the agent was sent, including any reviewer feedback.
  - **Raw output** and **Instructions** — the agent's text, and its system instructions and MCP tool allow-list.
- **The human review.** Who reviews this step, what they decide, and every review recorded on it:
  - Nadia **confirms** the decision items; Sophie **shares** (or doesn't share, with a reason) the note the link-finding agent drafted, or confirms what matters.
  - On each item Sophie sees which agent recommends what, every outcome (outcomes the rules engine rules out are disabled; outcomes above her authority are flagged), a **reason** when she doesn't follow the recommendation, an optional review task, and the exact calls the desk runs on approval.
  - Outcomes above her authority wait for **Helen Zhao**, who **co-signs** or **sends it back** with a reason; only then do the planned calls run (for example the facultative referral).
  - Isla **approves the adviser letter**; Grace **sends the rule change for compliance review**; Quinn **approves** it or returns it.
  - Anyone can **return the work to the agent with feedback**: the agent runs again with the feedback in its prompt, and both results stay in the audit.
  - A **Guardrails** card shows what was checked before anyone saw the result: figures, citations, withheld pages, planned calls and any corrections.

The header shows the customer, the request, the case's status and links to the customer 360, the case record and the audit. The run bar shows progress and runs the case:

| Control | What it does |
|---|---|
| **▶ Run next step** | Runs the next step's agent (or lodges the request), or points to the review that's waiting |
| **⏩ Run all steps** | Runs every step in order. **Stop at each review** pauses at each review for the person to act on screen; **Complete reviews automatically** records each review as the case's plan has it (marked *auto*) |
| **⋯ → Reset request** | Back to before the request arrived, so it looks brand new: every agent runs again and every review is done again |
| **⋯ → Restore the start-of-day state** | Back where the case stood this morning |

Agents run on Microsoft Foundry when it's configured, and offline — from the same records and rules engine — when it isn't (or with `UW_FORCE_OFFLINE=true`); each session says which.

## The screens

The screens follow the design's screen flow: **Customer 360 → Relationship map → Case → Decision logic → Reasoning → Decisions → Rules studio**, for whichever case is open (the top bar shows it). They share one style file (`wwwroot/css/desk.css`).

| Screen | Route | What you see | The agents on it |
|---|---|---|---|
| Home | `/desk` | The desk's agents, the day's tiles and the open cases | Each agent's runs today, and what it's working on |
| Cases | `/desk/run` | Every case with its status, next action and progress; search and filters | |
| Customers | `/desk/customers` | Every customer, what's linked in Caldova Life and the open request | |
| Case workflow | `/desk/run/{case}` | Every step as a tab: the agent session and its human review | All of them, with their sessions |
| Customer 360 | `/desk/customers/{person}` | Policy and terms (and status, e.g. lapsed), the open request, **Across the Caldova Group** (applications, group cover, claims, other policies, restricted relatives, possible matches), disclosure history | **What you need to know** — the link-finding agent |
| Relationship map | `/desk/customers/{person}/map` | People, policies, applications, claims, advisers, treaties and the case **by book** (or radial, or timeline); **life cover** from the rules engine against the guideline; restricted records and possible matches | **Link found** — share the note (a person approves it), or **Why?** |
| Case | `/desk/cases/{case}` | The request's decision items with their status; the **genetic screen banner** | Each item's suggestion; similar decisions; tasks |
| Decision logic | `…/items/{n}` (contractual items) | The option or reinstatement as a flow: **contractual** conditions with clauses, **guidelines** EXP-01, FIN-NV-03, TRT-NV-2012; inputs traced to their source; **What if…** | **Recommended action**, the calls the desk will run, and the decision |
| Reasoning | `…/items/{n}` (judgement items) | **Evidence (screened) → findings → manual rule → suggested outcome**, every step cited; what would change it; the evidence timeline | Evidence reasoning, **similar decisions**, **agent activity**, and the decision |
| Decisions | `…/decisions` | Every item with its evidence, the AI's suggestion and the decision (reason, review task, co-signature); the **disclosure record**; tasks | Close: Isla's agent sends the variation and drafts the letter |
| Adviser letter | `…/letter` | The letter to the adviser: each decision in plain English, the duty that applied, access to information, review, IDR and AFCA, no premiums | Drafted by Isla's agent; Isla approves it |
| Rules studio | `/desk/rules` | FIN-NV live v3.0 vs **draft v3.1** vs Caldova Life v2.2; **48 of 48 tests**; **impact simulation** (412 decisions re-run, 6 open cases change); approval | **Change note**, adviser version, edge cases — the rules assistant |
| Audit | `/desk/audit?case={case}` | Per case: agent recommendations, **human reviews**, redactions, decisions, notes and tasks, disclosure answers, rules engine runs, every tool call | |

| Customer 360 | Relationship map | Decision logic |
|---|---|---|
| ![Customer 360](res/desk-customer-360.png) | ![Relationship map](res/desk-relationship-map.png) | ![Decision logic](res/desk-decision-logic.png) |
| **Reasoning** | **Decisions** | **Rules studio** |
| ![Reasoning](res/desk-ai-reasoning.png) | ![Decisions](res/desk-decisions.png) | ![Rules studio](res/desk-rules-studio.png) |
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

Served at `/mcp` (label `caldova-uw-mcp`) beside the workbench's tools (`src/backend/Mcp/DeskMcpTools.cs` → `src/backend/Desk/DeskTools.cs`). Every call works on one case — found by the `runId` in the agent's prompt, or its `caseNumber` — and is logged with the run it belongs to and shown on screen; display names use the dotted form (`screen.genetic(specialist.pdf) → 1 redaction`).

| Tool | What it does | Guard |
|---|---|---|
| `dataverse_search` | Everything connected to a person across both books, including possible matches | Security trimming: relatives show as restricted; claims are summaries; a possible match is marked as name-only |
| `dataverse_query` | Reads a table: `uw_case`, `uw_request_item` (with each item's outcomes), `policy`, `other_policy`, `application`, `group_cover`, `claims`, `disclosure`, `decision`, `ai_recommendation`, `note`, `task`, `treaty`, `contact` | Claims summary only; other policies' decisions as summaries |
| `dataverse_create` | Creates an `ai_recommendation` or a `uw_request_item` | Notes, tasks, decisions and anything else need a person |
| `dataverse_searchDecisions` | Similar past decisions (lumbar exclusion, build loading, smoker status, treated blood pressure, diving or private flying exclusion, mental health exclusion, diabetes loading, occupation class) | |
| `documents_list`, `documents_read` | The case's documents; a screened working copy | Refuses a document that isn't screened; never returns a withheld passage |
| `screen_genetic` | Screens a document, redacts predictive genetic test content, logs the audit id | The original stays in the secured store |
| `manual_lookup` | A rule from either book's manual or the policy terms | |
| `rules_evaluate` | The rules engine: `NV-GIO-2012`, `NV-REIN`, `NV-ALT`, `guidelines` (EXP-01, FIN-NV-03, treaty), `MSK`, `BUILD`, `SMK`, `CVS`, `PUR`, `MH`, `END`, `OCC`; what-if inputs | Logged as an engine run |
| `rules_getRuleSet`, `rules_runTests`, `rules_simulate` | The FIN-NV draft beside live and Caldova Life; the 48 tests; the impact simulation | Read and run only; approval is a person's |
| `admin_getPolicy`, `admin_sendVariation` | The Northvale admin system | `admin_sendVariation` refuses until every item is decided, and co-signed where that's needed |

## How the AI shows its working

- **Where the agents are.** Every panel an agent produced carries the agent's tag — its icon and name — and shows *processing…* with a spinner while it runs. The decision card says which agent recommends which outcome, and the home page, the case list and each step of the case workflow show which agent is processing. Labels say *recommendation* and *reasoning*, not *AI*.
- **Agent recommendations.** Every result is stored with the agent, model, prompt version (a hash of its instructions), agent version, response id, sources, tool calls, what the guardrails checked and any corrections. Its status moves from *Proposed* to *Accepted*, *Overridden* (with the reason and the person) or *Returned* (with the feedback), or *Superseded* by a later run. The genetic screen's result is *Applied* — an automatic control, not a decision — and similar decisions are *Considered* by whoever decides the item.
- **People decide.** The planned calls for an outcome (a note, a follow-up task, a facultative referral) run only when Sophie decides it — and, above her authority, only when Helen co-signs — logged as their approval of that recommendation. Not following the AI needs a reason. The variation needs every item decided. Rule changes need passing tests, a simulation and compliance approval.
- **Guardrails on output** (`DeskGuard`). Every dollar amount and income multiple an agent writes must be one the engine or the records produce; every citation must resolve to a screened page, a record, a rule or a knowledge title (never a withheld page, even inside a page range); planned calls come from the item's approved actions; outcomes are mapped to the item's options. Anything else is replaced with the engine's wording and the correction is shown with the recommendation.
- **Live, prefetch and offline.** With Foundry configured, each task runs its Foundry agent and the case workflow streams its output; on Azure the agent calls the tools through MCP. Locally (no public MCP URL) the desk runs the agent's tool calls and puts the results in the prompt. Without Foundry, or if a run fails, the rules engine builds the result from the same records, and the session says so (*Ran on: Rules engine*, or *Model unavailable …*). At most three live runs run at once; a rate-limited run retries and its failed attempt's tool calls move to the audit.

## Rules as data

`src/backend/Desk/DeskRules.cs` is the desk's rules engine and the single source of its figures: the insurability option (GIO-01–06), reinstatement (REIN-01–04), reducing or cancelling cover (ALT-01–04), EXP-01, FIN-NV v3.0, the treaties, both books' back, build, smoker status, blood pressure, diving, private flying, mental health, diabetes and occupation-class rules, the draft alignment, the tests and the simulation. Caldova Life's rows come from `UnderwritingManual` (income multiples, retention and automatic limits), so the workbench and the desk share one set of numbers. The cases' records, items, outcomes and offline results are in `DeskScenarios.cs` and `DeskScenarios.Queue.cs`, and where each stands at the start of the day is its `StartsAt`; shared data (people, treaties, past decisions, the simulation's open cases) is in `DeskSeed.cs`. The knowledge documents `ai-search/uw_knowledge/desk-*.json` and `case-uw-2026-*.json` describe the same rules and cases for the agents, and `DeskGuard.GuideTitles` lists the titles they may cite.

## From here to production

| Here | In production |
|---|---|
| Records in memory (`DeskHub`, one `DeskState` per case), shaped like Dataverse tables | Dataverse: people, cover, cases, decision items, evidence, disclosure answers, decisions, reviews, tasks, redactions, rule versions and AI recommendations, with security roles across the two insurer entities and auditing |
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

Open a case from `/desk` or `/desk/run`. The state is in memory: restarting the app puts every case back where it stood at the start of the day. Every panel an agent produced shows the agent (with *processing…* while it runs), a **Session →** link to its session in the case workflow and **Re-run**.

Try an agent on a desk case from its page (`/agents/link`, `/agents/reasoning`, …: pick a desk case such as **UW-2026-10301**), or from the CLI:

```powershell
cd src/agent
dotnet run -- --link "What is linked to Liam O'Connor across both books on UW-2026-10301?"
```
