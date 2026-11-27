# Underwriting Team in a Day

A demo for **Caldova Life**, a fictional Australian life insurer, showing its underwriting operation run by a coordinated team of specialised AI agents on **Microsoft Foundry** — end to end, from the application to the issued policy — working through the insurer's existing systems, with people approving every decision that matters.

The heart of the demo is the **Underwriting Workbench** (`/workbench`): pick a case, run the team, and watch each agent work its step, the systems it touches, and the decision wait for a human approver before anything is issued.

The **underwriting desk** (`/desk`) shows the same idea for alterations and reinstatements across two insurer entities — **AI that shows its working** — as the team's day-to-day application: the desk's agents and the day's queue on the home page, a searchable case list with each case's status, a customer list, and each case's workflow agent session by agent session, with each person's review; then a customer 360, a relationship map, decision logic drawn as a flow with what-if, the AI's evidence chain with every step cited, decisions with the disclosure record, and a rules studio. See [docs/desk.md](docs/desk.md).

![Underwriting Workbench](docs/res/workbench.png)

---

## The underwriting team

Each person in the team is supported by one Foundry agent. All agents ground their answers in the `uw_knowledge` Azure AI Search index, can use web search (Web IQ), and call Caldova Life's systems through MCP tools limited to their role.

| Stage | Agent | Foundry name | Supports | What it does |
|---|---|---|---|---|
| Intake | 📥 Intake & Triage | `uw-intake-agent` | Nadia, New Business Officer | In-good-order checklist, customer match and total cover, automated underwriting, triage |
| All | 🧭 Team Leader | `uw-team-leader-agent` | Tessa, Underwriting Team Leader | Plans each case (JSON plan guarded by the rules); pipeline review |
| Evidence | 📎 Evidence & Follow-ups | `uw-evidence-agent` | Evan, Evidence & Follow-ups Coordinator | Requirements and why, follow-ups on day 3/7/14, extracted report facts, neutral clarifications |
| Assess | 🩺 Medical Underwriting | `uw-medical-agent` | Mira, Medical Underwriter | Rates each impairment against the manual, terms per cover, review options |
| Assess | 💼 Financial & Occupation | `uw-financial-agent` | Fiona, Financial & Occupation Underwriter | Income multiples, 70% income protection limit, buy-sell and key person, occupation and pursuits |
| Assess | 🌐 Reinsurance | `uw-reinsurance-agent` | Rhys, Reinsurance Specialist | Treaty check, facultative referral to Southern Cross Re (fictional) |
| Decide | ⚖️ Decision | `uw-decision-agent` | Sophie, Senior Underwriter | One recommendation, reasons for the file and in plain English, authority check → human approval |
| Issue | 📜 Policy Issue & Communications | `uw-issue-agent` | Isla, Policy Issue & Communications Officer | Issues in policy admin after approval, Life Code letters, adviser and CRM updates |
| Assure | ✅ Quality Assurance | `uw-quality-agent` | Quinn, Quality & Compliance Lead | Reviews every case's file and audit trail; scores it |

People approve every loading, per mille, exclusion, reduced benefit and postponement (Sophie Turner, Senior Underwriter) and every decline or facultative case (Helen Zhao, Chief Underwriter). Only clean cases inside the automated underwriting (STP) mandate are accepted without a person.

See [docs/agents.md](docs/agents.md) for the design, tools and orchestration, and [docs/background.md](docs/background.md) for how underwriting teams work and the agentic operating model.

## The underwriting desk — AI that shows its working

Caldova Group bought Northvale Life's retail book. Sophie Turner works alterations and reinstatements on it with the Caldova Life book in view. The desk's queue has ten cases, at different stages at the start of the day:

| Case | Customer | What it shows |
|---|---|---|
| `UW-2026-10277` | **Aisha Khan** | An increase, an exclusion and a loading — while a new Caldova Life application takes total life cover to $2.46m against a $2.03m guideline; Sophie overrides the AI on the loading; the case leads to a rule change, tested, simulated and approved by compliance |
| `UW-2026-10301` | **Liam O'Connor** | A claim open in the other book puts the insurability increase on hold; non-smoker rates from the next anniversary |
| `UW-2026-10315` | **Rohan Mehta** | Reinstating a lapsed policy with terms consistent with the other book's rating of the same condition |
| `UW-2026-10322` | **Ella Brooks** | A same-name record that isn't her; an increase above the treaty's automatic limit — facultative, co-signed by the Chief Underwriter |
| `UW-2026-10329` | **Mia Thompson** | A mental health exclusion removed on the evidence; a genetic passage withheld; the other book already accepted her on standard terms |
| `UW-2026-10334` | **Arjun Pillai** | An insurability increase asked for after the 90-day window (full underwriting); an occupation class change to office-based |
| `UW-2026-10338` | **Lucy Henderson** | A policy lapsed more than 12 months ago after notices went to an old address the group had already updated: reinstated by exception, co-signed by the Chief Underwriter |
| `UW-2026-10341` | **Tomás Alvarez** | An increase above the option's per-event cap ($500k under the option, the rest underwritten); a private flying exclusion removed |
| `UW-2026-10346` | **Fatima Haddad** | A type 2 diabetes loading reduced on two years of results, with a review task; nothing linked in the other book |
| `UW-2026-10350` | **Oliver Grant** | Cancelling trauma cover while replacement cover is still being underwritten in the other book: confirm with the adviser first |

Each **case workflow** (`/desk/run/{case}`) runs the case step by step as tabs — request, genetic screen, intake, linked records, similar decisions, each item, close (and the rule change) — showing each agent session (timeline, MCP tool calls, streamed output, result, prompt, raw output, instructions, guardrails) beside the person who reviews it: accept, override with a reason, co-sign, send back, or return the work to the agent with feedback. **Run all steps** stops at each review or completes the reviews automatically.

Five more Foundry agents work beside Sophie and Grace, the rules owner:

| Agent | Foundry name | What it does on the desk |
|---|---|---|
| 🔗 Link-finding | `uw-link-agent` | Finds everything connected to the person across both books (and rules out records that aren't them), says why it matters (and when it doesn't), drafts the note for the team that needs it |
| 🛡️ Genetic Screen | `uw-genetic-screen-agent` | Removes predictive genetic test content before any person or AI reads the file, and logs it |
| 🧩 Evidence Reasoning | `uw-reasoning-agent` | Evidence → findings → manual rule → suggested outcome, every step cited; what would change it; the recommended action and its tool calls |
| 📚 Similar Decisions | `uw-similar-decisions-agent` | How comparable cases went across both books, and why the outliers differed |
| 📐 Rules Assistant | `uw-rules-agent` | Change note, version for advisers and edge cases for a rule change that's tested and simulated as data |

Nadia's agent splits the request into decision items and Isla's sends the variation and drafts the adviser letter. The rules engine produces every figure; every AI suggestion is stored with its model, prompt version and sources, and who accepted, changed or returned it; people decide every item, and Helen Zhao co-signs anything above Sophie's authority.

| Case workflow | Relationship map | Reasoning |
|---|---|---|
| ![Case workflow](docs/res/desk-walkthrough.png) | ![Relationship map](docs/res/desk-relationship-map.png) | ![Reasoning](docs/res/desk-ai-reasoning.png) |

## Scenarios

| # | Case | Path | Outcome |
|---|---|---|---|
| 1 | Josh Nguyen `UW-20261116-NB001` | STP new business from the adviser portal | ✅ Accepted — standard (STP), no human touch |
| 2 | Sarah Mitchell `UW-20261117-NB002` | Medical referral; GP report by email, follow-ups, AI/OCR capture | 🟠 Counter-offer — loadings |
| 3 | David Okafor `UW-20261118-ALT003` | Business cover increase; totals outside the treaty → facultative | ✅ Increase accepted (Chief Underwriter) |
| 4 | Ryan Walsh `UW-20261119-NB004` | Paper application read by document capture; self-employed income protection | 🟠 Counter-offer — modified terms |
| 5 | Emma Lawson `UW-20261120-NB005` | GP report shows an investigation under way | 🔵 Postponed — awaiting results |

Details in [docs/scenarios.md](docs/scenarios.md); presenter click-path in [docs/agent-demo.md](docs/agent-demo.md); target-state architecture in [docs/architecture.md](docs/architecture.md).

## Built on Microsoft Foundry

| Capability | How the demo uses it |
|---|---|
| **Declarative agents** (`Azure.AI.Projects` 2.0) | Fourteen agents (the team's nine and the desk's five) created from C# on a shared base class, published as Foundry agent versions (fingerprinted, pinned) and run with the Responses API |
| **Azure AI Search grounding** | `uw_knowledge`: Caldova Life's underwriting guides, the reinsurance treaty summary, the rules (Insurance Contracts Act, Life Code, genetic testing, APRA, privacy, anti-discrimination, LIF), the desk's guides for both books and the case files — cited by title |
| **MCP tools** | Backend MCP server at `/mcp` (label `caldova-uw-mcp`) with 32 tools over simulated systems: 18 for the workbench (adviser portal, document capture, rules engine, workflow, policy admin, customer master, archive, adviser register, reinsurer portal, correspondence, CRM, data platform) and 14 for the desk (Dataverse-style records, documents and the genetic screen, the rules engine and rules studio, the Northvale admin system); each agent gets an allowed-tools filter |
| **Web search (Web IQ)** | Current public references, never client details |
| **Multi-agent orchestration** | The workbench runs the team as a workflow: sequential steps, a parallel fan-out (medical ∥ financial), an LLM plan guarded by rules, and a human-in-the-loop approval gate |
| **Tracing** | Application Insights connected to the Foundry project — every run shows in the portal's Traces tab |

## Repository layout

```
bicep/                 Azure infrastructure (Foundry + gpt-5.5, AI Search, App Service, monitoring, storage, Key Vault, RBAC)
ai-search/             uw_knowledge documents and setup-index.ps1
src/agent/             The Foundry agents — the team's nine and the desk's five (class library + CLI: --publish, --<agent> "message")
src/backend/           Blazor .NET 10 app: console, workbench, underwriting desk, agent pages, architecture, APIs, MCP server, simulated systems
docs/                  Background research, architecture, agents, scenarios, presenter walkthrough
.github/workflows/     Deploy infrastructure; build, deploy the backend and publish the agents
```

## Deploy to Azure

Prerequisites: Azure CLI (`az login`), .NET 10 SDK, PowerShell 7. Update the principal id in `bicep/main.bicepparam` to your object id (`az ad signed-in-user show --query id -o tsv`).

```powershell
# 1. Infrastructure (resource group rg-caldova-underwriting)
cd bicep; ./deploy.ps1; cd ..

# 2. Knowledge index
pwsh ./ai-search/setup-index.ps1

# 3. Backend web app (also hosts the MCP server the agents call)
dotnet publish src/backend/uw-backend.csproj -c Release -o publish
Compress-Archive -Path publish/* -DestinationPath backend.zip -Force
az webapp deploy --resource-group rg-caldova-underwriting --name app-caldovauw-backend --src-path backend.zip --type zip

# 4. Publish the agents to Foundry (with the MCP tool pointing at the web app)
cd src/agent; dotnet run -- --publish
```

The GitHub Actions workflows in `.github/workflows/` do the same with an `AZURE_CREDENTIALS` secret.

## Run locally

```powershell
dotnet run --project src/backend/uw-backend.csproj     # http://localhost:5212
```

`src/backend/appsettings.json` points at the deployed Foundry project; your `az login` identity needs the roles granted in `main.bicepparam`. Locally the agents run **without** MCP tools (Foundry can't reach `localhost`), so the workbench gives them the system results in their prompts; set `APP_MCP_URL` to a dev tunnel to use MCP. With no Foundry access, or `UW_FORCE_OFFLINE=true`, the workbench replays every case **offline** from the same rules.

Run one agent from the command line:

```powershell
cd src/agent
dotnet run -- --medical "Rate Sarah Mitchell's hypertension and BMI on UW-20261117-NB002"
```

## Screenshots

| Console | Agent page | Architecture |
|---|---|---|
| ![Console](docs/res/console.png) | ![Agent page](docs/res/agent-page.png) | ![Architecture](docs/res/architecture.png) |

A live run of a referred case takes about four minutes (each Foundry agent streams its step, searches `uw_knowledge` and calls its MCP tools); tick **Replay offline** on the workbench for a 15-second run. On the desk, **Run all steps** with **Complete reviews automatically** runs a case's agents live in a few minutes.

## Principles

- Caldova Life, its people, policies, premiums and Southern Cross Re are fictional. The laws, codes and regulator measures are real Australian settings, cited in the knowledge base.
- Agents prepare and recommend; people decide. No genetic test results; decisions based on the manual; never accuse; minimise health information.
- This repository is public: never commit customer documents or names. Source documents under `docs/` that are labelled confidential are git-ignored.
