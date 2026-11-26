# Presenter Walkthrough

> **Underwriting Team in a Day** — Caldova Life (fictional). A 10-minute golden path and an extended tour. Use the deployed app at `https://app-caldovauw-backend.azurewebsites.net` or run it locally (`http://localhost:5212`).

## Before you start

- Open the **Agent console** (`/`) and the **Underwriting Workbench** (`/workbench`) in two tabs, and the Foundry portal (project `aif-caldovauw-project` → Agents) in a third.
- The workbench header shows the mode: **Live — Microsoft Foundry · gpt-5.5** with **MCP tools connected** on the deployed app. Locally without a tunnel it shows "MCP not connected — system results in prompts". If Foundry can't be reached, a run switches to **offline** and still completes.
- A live referred case takes a few minutes (each agent step streams); the offline replay takes about 15 seconds. Tick **Replay offline** for a fast run.

## The 10-minute golden path

**1. The console (1 min).** On `/`, the hero states the idea: nine agents on Microsoft Foundry support the underwriting team; people approve every loading, exclusion, postponement and decline. Point to the five cases on the right and the **six-stage lifecycle** (Intake → Evidence → Assess → Decide → Issue → Assure), the **systems strip** (the agents use the systems of record through MCP) and **What people approve**.

**2. STP in seconds — Josh (1.5 min).** Open the workbench, pick **Josh Nguyen**, click **Run the underwriting team**. Nadia's agent runs the in-good-order checklist, matches the customer, runs the rules: **STP accept**. Tessa's plan confirms the straight-through route. Isla's agent issues `CL-6104821` and the acceptance letter; Quinn's agent samples it. Point at the **systems lane**: adviser portal → customer master → policy admin → rules engine → workflow → correspondence → CRM → event hub — every action audited, no human touch.

**3. The referred case — Sarah (5 min).** Pick **Sarah Mitchell** and run.
- *Intake and plan:* the rules engine refers with reasons; Tessa's agent returns a JSON plan (evidence, medical, financial; approver Sophie). Mention the **guardrails**: the workbench checks the plan against the rules and shows any correction.
- *Evidence (UW follow-ups):* the timeline replays orders, the **day-3 reminder** to the GP practice, and the GP report **arriving by email and extracted by document capture**. Evan's agent summarises the readings and confirms nothing to clarify.
- *Assess in parallel:* Mira's and Fiona's agents run side by side. Open Mira's table: hypertension +25%, BMI +25%, family history trauma +25% — **the working is shown and cited** to the manual.
- *Decide:* Sophie's agent writes reasons for the file and in plain English, and the **approval gate** appears: "Approval needed — Sophie Turner, Senior Underwriter". Read one plain-English reason aloud. Add a note and click **Approve**.
- *Issue and assure:* Isla's agent records the counter-offer and generates the letter — open it (✉️) to show the Life Code content: reasons, review options, access to the information within 10 business days, complaints and AFCA. Quinn's agent scores the case.
- Close with the **outcome metrics**: agent steps, systems touched, system actions, human touches.

**4. Foundry (1.5 min).** In the Foundry portal show the nine agents (`uw-*-agent`), one agent's instructions and tools (AI Search `uw_knowledge`, web search, MCP `caldova-uw-mcp` with its allowed tools), and the **Traces** tab for the run you just did (App Insights is connected to the project).

**5. Wrap (1 min).** The team is the same; the systems are the same; what changes is that the reading, checking, chasing, calculating and drafting are done by agents that cite their sources — and people make every decision that matters.

## Extended tour

- **David — increase + facultative.** Show the totals across retail and group (life $4.9m) pushing the case outside the treaty; Rhys's agent submits the facultative referral and Southern Cross Re accepts. The gate routes to **Helen Zhao, Chief Underwriter** — the authority matrix in action.
- **Ryan — paper and self-employed.** Start from the mailroom: document capture reads 14 pages, Nadia checks two handwritten fields (a human touch the metrics count). Fiona's agent cuts income protection from $9,000 to **$6,850 a month** with the APRA explanation; Mira's agent applies narrow exclusions and smoker rates for vaping.
- **Emma — postponement with care.** The GP report shows an investigation that the application didn't mention. Evan's agent raises it **neutrally**; Mira's agent recommends postpone, not decline; the letter carries no medical detail and confirms her group cover continues. Try **Return for review** at the gate to show that nothing is issued without approval.
- **Agent pages.** Open any agent from **AI agents**: its purpose, tools and the full system prompt (Agent Prompt & Tools tab). Use **Try it on a case** with your own question — e.g. ask Fiona's agent "What if Ryan's income were $150,000?".
- **Architecture.** `/architecture` shows where the workbench sits between channels and systems of record, which tools each agent may call, and which scenario demonstrates each of today's flows.

## The underwriting desk

Ten minutes on `/desk` (details in [desk.md](desk.md)). It opens on the morning the request arrived, with the agents' results in place. To show the agents working live, click **Replay the request arriving (live agents)** first and watch **Agent runs** fill in (about two minutes on Azure); **Reset to the morning** puts it back.

1. **Customer 360** (*Start the walkthrough*). Aisha's policy and terms, the open request, and **Across the Caldova Group**: four linked records from the other book. Read **What you need to know**: two requests for more cover in one week, $2.46m against the guideline — and "no sign of a disclosure issue: a coordination question". Point at the provenance line: agent, model, prompt version, AI recommendation id.
2. **Relationship map.** The showpiece: both books, the highlighted application, total cover from the **rules engine** against the dashed guideline. Click **Omar Khan**: a restricted record shows only that it exists. Try the filters, the period slider and the **Radial** and **Timeline** layouts. Click **Why?**, then **Share exposure note** — the dashed edge turns orange.
3. **Case.** One request, three decision items. The **genetic screen banner**: one passage withheld before any person or AI read it (*View audit*).
4. **Decision logic** (item 1). Contractual checks GIO-01–05 pass; FIN-NV-03 is amber. In **What if…** switch off the pending application: the guideline clears. Drag the amount to $600k: $500k under the option, $100k fully underwritten. The **Recommended action** lists the exact calls the desk will run; click **Approve increase**.
5. **AI reasoning** (item 2). Evidence → findings → manual rule → outcome, every step cited; **similar decisions** 19 / 3 / 1 and the outliers; **agent activity** — the MCP tool calls, under Sophie's permissions. **Accept and decide**.
6. **Decisions.** Choose **Reduce to +25%** for the loading: the reason is required (it's stored against the AI recommendation) and a review task is set. Record it. Point at the **disclosure record**: exact wording and the duty that applied.
7. **Close.** **Send variation to admin system**: Isla's agent calls the admin tool and drafts the letter. Open **Preview adviser letter**.
8. **Rules studio** (the gear). Aisha's case exposed a gap (15 × vs 25 × income at 39). **Draft an alignment**: 48 of 48 tests pass, the simulation shows 6 open cases change, including Aisha's, and the rules assistant drafts the change note. **Send for compliance review**, then **Approve as compliance**: nothing changes until it's effective.

Finish on **Agents and their working** (`/desk/agents`) or **Audit** (`/desk/audit`): every AI recommendation with its model, prompt version and sources, every decision and override with who made it, and every tool call.

## Talking points

- **Agentic, not a chatbot:** each agent has one role, one person it supports, a bounded tool set and an output format.
- **Rules where rules are right:** evidence grid, manual ratings, treaty and authority are deterministic; agents explain, combine and draft — and the workbench guards the plan with the rules.
- **Grounded and cited:** every answer cites Caldova Life's guides or the rules by title.
- **Safe by design:** no genetic test results, no accusations, minimum health information, human approval before policy admin changes, and a full audit trail.
