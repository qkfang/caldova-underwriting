# AGENTS.md

## Project

**Underwriting Team in a Day** is a demo for **Caldova Life**, a fictional Australian life insurer. It shows a retail life underwriting operation — new business, increases and underwriting follow-ups — run by nine specialised Microsoft Foundry agents, each supporting a named person, working through the insurer's systems, with people approving every decision that matters. Use these names consistently in UI, code and docs.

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
| `ai-search/uw_knowledge/` | Knowledge documents the agents cite by title |

## Rules for changes

- **Numbers live in one place.** Change rules in `UnderwritingManual.cs`, then update the matching `ai-search/uw_knowledge` guide and re-run `ai-search/setup-index.ps1`. Agent instructions cite documents by exact title — keep titles in sync.
- **Add an agent** by adding a profile to `AgentProfiles`, a class deriving from `UnderwritingAgentBase`, a case in `UnderwritingAgents.Create/InstructionsFor`, an offline narrative, and (if it's part of the flow) a step in `WorkbenchService`.
- **Add an MCP tool** in `UnderwritingMcpTools` (call `CaldovaSystems` so it's audited) and add it to the agent's `McpTools` allow-list.
- **People decide.** Never let an agent or tool issue non-standard terms, postponements or declines without a recorded human approval (`policy_issue` enforces this). Only the STP mandate issues without a person.
- **Guardrails.** No genetic test results; decisions based on the manual (actuarial/statistical data); never accuse anyone of misrepresentation or fraud; minimise health information; cite sources; never invent figures.
- Use Australian English, AUD and dates like "Tue 17 Nov 2026". Use real Australian life underwriting terms: duty to take reasonable care, loading, per mille, exclusion, postponement, counter-offer, facultative, automatic acceptance limit, retention, PMAR, STP.
- Never write "demo" in the UI; say "scenario", "case" or "offline".

## Fiction and confidentiality

- Caldova Life, every person, adviser practice, business, policy number, premium and Southern Cross Re are fictional. Real laws, codes and regulator measures may be cited with sources.
- **This repository is public.** Never commit customer documents, customer or vendor names, or details of any real insurer's systems. Describe systems by role (policy admin, customer master, workflow, document capture, correspondence, CRM). Confidential source documents in `docs/` are git-ignored (`docs/*.docx`, `docs/*.pdf`).

## Build, run, deploy

```powershell
dotnet build caldova-underwriting.sln
dotnet run --project src/backend/uw-backend.csproj          # http://localhost:5212
cd src/agent; dotnet run -- --publish                       # publish the agents to Foundry
```

Infrastructure: `bicep/deploy.ps1` (resource group `rg-caldova-underwriting`). Knowledge index: `ai-search/setup-index.ps1`. See README.md.
