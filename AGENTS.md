# AGENTS.md

## Project

**Underwriting Team in a Day** is a demo for **Caldova Life**, a fictional Australian life insurer. It shows a retail life underwriting operation — new business, increases and underwriting follow-ups — run by nine specialised Microsoft Foundry agents, each supporting a named person, working through the insurer's systems, with people approving every decision that matters. The **underwriting desk** (`/desk`) adds five more agents for **Caldova Group**, which also owns the acquired **Northvale Life** book: one underwriting desk with both books in view, where AI shows its working (link-finding, genetic screen, evidence reasoning, similar decisions, rules assistant). Use these names consistently in UI, code and docs.

If you are in VS Code, read the vscode-microsoft-foundry skill first.

## Structure

| Path | What |
|---|---|
| `src/agent/Agents/` | `BaseAgent` (publish/pin versions, streaming, MCP approvals, citations), `UnderwritingAgentBase` (AI Search + web search + filtered MCP tool, shared guardrails), `AgentProfiles` (the team), one class per agent, `UnderwritingAgents` factory |
| `src/agent/Program.cs` | CLI: `--publish` and `--<agent-key> "message"` |
| `src/backend/Services/UnderwritingManual.cs` | The rules: evidence grid, STP mandate, medical ratings, financial limits, treaty, authority matrix, recommendation. **The source of truth for every number.** |
| `src/backend/Models/ScenarioCases.cs` | The five cases |
| `src/backend/Services/CaldovaSystems.cs` | Simulated systems; every operation writes to `IntegrationLog` |
| `src/backend/Mcp/UnderwritingMcpTools.cs` | MCP tools (server label `caldova-uw-mcp`) |
| `src/backend/Services/WorkbenchService.cs` | Orchestration: intake → plan (guarded) → evidence → medical ∥ financial → reinsurance → decision → human gate → issue → QA; live and offline |
| `src/backend/Services/OfflineNarratives.cs` | Deterministic agent outputs for offline runs |
| `src/backend/Desk/` | The underwriting desk: `DeskScenarios` + `DeskScenarios.Queue` (the ten cases: records, items, outcomes, letters, scripted reviews, offline results, where each stands at the start of the day), `DeskSeed` (shared data: people, treaties, past decisions, the rules studio's cases), `DeskRules` (rules engine and rules as data — **the source of every desk figure**), `DeskState` (`DeskHub` holds one state per case plus the global `RulesStudio`; Dataverse-shaped tables in memory, AI recommendations, runs and their events, reviews, tool-call log), `DeskTools` (tool implementations, security trimming, genetic screen), `DeskPrompts` (`DeskTasks`, tool plans, prompts), `DeskAgentRunner` (live / prefetch / offline runs, streaming), `DeskGuard` (output guardrails) + `DeskOutcomes` + `DeskOffline` (offline results), `DeskActions` (what people do: decide, co-sign, send back, return to the agent), `DeskWalkthrough` (the steps, case status, run all steps, automatic reviews, the start-of-day stages) |
| `src/backend/Mcp/DeskMcpTools.cs` | The desk's MCP tools (`dataverse_*`, `documents_*`, `screen_genetic`, `manual_lookup`, `rules_*`, `admin_*`); each finds its case by `runId` or `caseNumber` |
| `src/backend/Components/Pages/Desk/`, `Components/Desk/`, `Components/Layout/DeskLayout.razor` | The desk's interactive screens (home with the agents and the day's queue, case list, customer list, case workflow, customer 360, relationship map, case, item — decision logic or reasoning — decisions, letter, rules studio, audit) and shared panels (agent session, human review, guardrails, decide card) |
| `src/backend/wwwroot/css/desk.css` | The desk's one style file (brand tokens at the top) |
| `ai-search/uw_knowledge/` | Knowledge documents the agents cite by title |

## Rules for changes

- **Numbers live in one place.** Change rules in `UnderwritingManual.cs`, then update the matching `ai-search/uw_knowledge` guide and re-run `ai-search/setup-index.ps1`. Agent instructions cite documents by exact title — keep titles in sync.
- **The desk's numbers** live in `src/backend/Desk/DeskRules.cs` (Northvale rules, the option, reinstatement, exposure, tests, simulation) and `DeskScenarios.cs` / `DeskScenarios.Queue.cs` (each case's records); Caldova Life's rows there come from `UnderwritingManual`. Change them there, then update the `desk-*.json` / `case-uw-2026-*.json` documents. Knowledge titles the desk agents may cite are listed in `DeskGuard.GuideTitles` (case-file titles are generated from the cases) and `UnderwritingAgentBase.DeskGuardrails` — keep both in sync with the documents.
- **Add a desk case** in `DeskScenarios` (records, items with their options, authority and planned calls, letter lines, the scripted reviews, offline results and `StartsAt`), add it to `DeskScenarios.All`, and write a `case-uw-…json` knowledge document; the case workflow's steps follow from its items.
- **Add an agent** by adding a profile to `AgentProfiles`, a class deriving from `UnderwritingAgentBase`, a case in `UnderwritingAgents.Create/InstructionsFor`, an offline narrative, and (if it's part of the flow) a step in `WorkbenchService`. A desk agent goes in `AgentProfiles.Desk`, uses `DeskGuardrails`, and needs a task in `DeskTasks`, a tool plan and task text in `DeskPrompts`, an offline result in `DeskOffline`, a parser in `DeskAgentRunner.ParseLive` and a step in `DeskWalkthrough`.
- **Add an MCP tool** in `UnderwritingMcpTools` (call `CaldovaSystems` so it's audited) and add it to the agent's `McpTools` allow-list. Desk tools go in `DeskMcpTools` and call `DeskTools`, which logs every call against the agent's run (agents pass `runId` and `caseNumber`).
- **People decide.** Never let an agent or tool issue non-standard terms, postponements or declines without a recorded human approval (`policy_issue` enforces this). Only the STP mandate issues without a person. On the desk, agents may create only AI recommendations and decision items; notes, tasks, decisions, the variation (`admin_sendVariation` refuses until every item is decided and co-signed where needed) and rule approvals need a person, and outcomes above Sophie's authority need Helen's co-signature.
- **Guardrails.** No genetic test results; decisions based on the manual (actuarial/statistical data); never accuse anyone of misrepresentation or fraud; minimise health information; cite sources; never invent figures. On the desk the rules engine produces every figure and `DeskGuard` checks every amount and citation an agent writes.
- Use Australian English, AUD and dates like "Tue 17 Nov 2026". Use real Australian life underwriting terms: duty to take reasonable care, loading, per mille, exclusion, postponement, counter-offer, facultative, automatic acceptance limit, retention, PMAR, STP.
- Never write "demo" in the UI; on the workbench say "scenario", "case" or "offline". The desk reads like the team's day-to-day application: no "scenario", "walkthrough", "simulated", "replay", "live"/"offline" or narration for a presenter — say "case", "customer" and "request"; don't call out "AI" in labels (say "recommendation", "reasoning"); show the agent's tag (`AgentTag`: icon, name, *processing…* while it runs) wherever an agent's work appears; say where a run ran (Microsoft Foundry or the rules engine) only in its session and the audit; reset actions live in "⋯" administration menus.

## Fiction and confidentiality

- Caldova Life, Caldova Group, Northvale Life, Reinsurer A, every person, adviser practice, business, policy number, premium and Southern Cross Re are fictional. Real laws, codes and regulator measures may be cited with sources.
- **This repository is public.** Never commit customer documents, customer or vendor names, or details of any real insurer's systems. Describe systems by role (policy admin, customer master, workflow, document capture, correspondence, CRM). Confidential source documents in `docs/` are git-ignored (`docs/*.docx`, `docs/*.pdf`).

## Build, run, deploy

```powershell
dotnet build caldova-underwriting.sln
dotnet run --project src/backend/uw-backend.csproj          # http://localhost:5212
cd src/agent; dotnet run -- --publish                       # publish the agents to Foundry
```

Infrastructure: `bicep/deploy.ps1` (resource group `rg-caldova-underwriting`). Knowledge index: `ai-search/setup-index.ps1`. See README.md.
