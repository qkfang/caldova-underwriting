# Azure AI Search — `uw_knowledge`

This folder creates the Azure AI Search index **`uw_knowledge`** for
**Underwriting Team in a Day** and loads the 48 documents the agents ground
their answers in: for the workbench's nine agents, Caldova Life's underwriting
guides, the Southern Cross Re treaty summary, the rules and the five case files;
for the underwriting desk (`/desk`), Caldova Group's guides to both books, the
Northvale Life policy terms and the desk's ten case files. The agents cite each
document by its exact **title**.

Caldova Life, Southern Cross Re and every person, business, policy number and
premium are fictional. The Caldova guides restate the rules in
`src/backend/Services/UnderwritingManual.cs`; the case files restate the facts
in `src/backend/Models/ScenarioCases.cs` (facts only — no decision, terms or
approver). The desk's documents (`desk-*.json`, `case-uw-2026-*.json`) restate
the rules engine in `src/backend/Desk/DeskRules.cs` and the cases in
`src/backend/Desk/DeskScenarios.cs` and `DeskScenarios.Queue.cs`. The `Rule —`
documents summarise real Australian law and industry rules, with sources, as
general information rather than legal advice.

## Workbench documents (26)

| Title | Category | Used by |
| --- | --- | --- |
| Caldova Life — Underwriting operating model and guardrails | Operations | All agents; Team Leader (Tessa) |
| Caldova Life — Evidence requirements grid | Underwriting guide | Evidence (Evan), Intake (Nadia), Quality (Quinn) |
| Caldova Life — Medical underwriting manual (summary) | Underwriting guide | Medical (Mira), Decision (Sophie), Quality (Quinn) |
| Caldova Life — Financial underwriting guide | Underwriting guide | Financial (Fiona), Decision (Sophie), Quality (Quinn) |
| Caldova Life — Occupation classes | Underwriting guide | Financial (Fiona), Intake (Nadia), Decision (Sophie) |
| Caldova Life — Lifestyle, pursuits and smoking guide | Underwriting guide | Medical (Mira), Financial (Fiona), Intake (Nadia) |
| Caldova Life — Underwriting authority matrix | Operations | Decision (Sophie), Issue (Isla), Quality (Quinn), Team Leader (Tessa) |
| Caldova Life — Automated underwriting (STP) mandate | Underwriting guide | Intake (Nadia), Team Leader (Tessa), Quality (Quinn) |
| Caldova Life — Requirements follow-up standards | Operations | Evidence (Evan), Team Leader (Tessa), Quality (Quinn) |
| Southern Cross Re — Treaty summary | Reinsurance | Reinsurance (Rhys), Decision (Sophie), Team Leader (Tessa), Quality (Quinn) |
| Caldova Life — Decision letters and the Life Code | Operations | Issue (Isla), Decision (Sophie), Quality (Quinn) |
| Caldova Life — In-good-order checklist | Operations | Intake (Nadia), Quality (Quinn) |
| Caldova Life — Underwriting quality assurance framework | Operations | Quality (Quinn), Team Leader (Tessa) |
| Caldova Life — Underwriting systems landscape | Operations | All agents; Team Leader (Tessa) |
| Rule — Duty to take reasonable care (Insurance Contracts Act) | Rule | Intake (Nadia), Evidence (Evan), Decision (Sophie), Quality (Quinn) |
| Rule — Life Insurance Code of Practice: applications and underwriting | Rule | Decision (Sophie), Issue (Isla), Quality (Quinn) |
| Rule — Genetic testing protections in life insurance | Rule | All agents; Medical (Mira), Evidence (Evan), Decision (Sophie), Quality (Quinn) |
| Rule — Anti-discrimination law in underwriting | Rule | Medical (Mira), Financial (Fiona), Decision (Sophie), Quality (Quinn) |
| Rule — Privacy of health information | Rule | All agents; Evidence (Evan), Reinsurance (Rhys), Issue (Isla), Quality (Quinn) |
| Rule — APRA income protection sustainability measures | Rule | Financial (Fiona), Decision (Sophie), Issue (Isla) |
| Rule — Life Insurance Framework commission caps and clawback | Rule | Issue (Isla), Intake (Nadia), Quality (Quinn) |
| Case file — UW-20261116-NB001 (Josh Nguyen) | Case file | Every agent working the case |
| Case file — UW-20261117-NB002 (Sarah Mitchell) | Case file | Every agent working the case |
| Case file — UW-20261118-ALT003 (David Okafor) | Case file | Every agent working the case |
| Case file — UW-20261119-NB004 (Ryan Walsh) | Case file | Every agent working the case |
| Case file — UW-20261120-NB005 (Emma Lawson) | Case file | Every agent working the case |

## Underwriting desk documents (22)

| Title | Category | Used by |
| --- | --- | --- |
| Caldova Group — Underwriting across Northvale Life and Caldova Life | Operations | Every desk agent; Sophie |
| Northvale Life — Guaranteed insurability option (NV-GIO-2012) | Policy terms | Evidence reasoning, the rules engine |
| Northvale Life — Reinstatement of a lapsed policy (NV-REIN) | Policy terms | Evidence reasoning, the rules engine, Sophie |
| Northvale Life — Reducing or cancelling cover (NV-ALT) | Policy terms | Intake (Nadia), Link-finding, Evidence reasoning, Issue (Isla), the rules engine, Sophie |
| Caldova Group — Financial guidelines by book (FIN-NV, FIN-CL, EXP-01) | Underwriting guide | Link-finding, Evidence reasoning, Rules assistant |
| Caldova Group — Musculoskeletal and build rules by book | Underwriting guide | Evidence reasoning, Similar decisions |
| Caldova Group — Smoker status, blood pressure and pursuits rules by book | Underwriting guide | Evidence reasoning, Similar decisions, Sophie |
| Caldova Group — Mental health, diabetes and occupation rules by book | Underwriting guide | Evidence reasoning, Similar decisions, Sophie |
| Caldova Group — Reinsurance treaties by book | Reinsurance | Link-finding, Evidence reasoning, Rules assistant |
| Caldova Group — Disclosure records and the duty that applied | Operations | Issue (Isla), Intake (Nadia) |
| Caldova Group — Genetic screen and redaction | Operations | Genetic screen (Quinn) and every agent that reads evidence |
| Caldova Group — Rules as data: versions, tests, simulation and approval | Operations | Rules assistant, Grace |
| Case file — UW-2026-10277 (Aisha Khan) | Case file | Every desk agent working the case |
| Case file — UW-2026-10301 (Liam O'Connor) | Case file | Every desk agent working the case |
| Case file — UW-2026-10315 (Rohan Mehta) | Case file | Every desk agent working the case |
| Case file — UW-2026-10322 (Ella Brooks) | Case file | Every desk agent working the case |
| Case file — UW-2026-10329 (Mia Thompson) | Case file | Every desk agent working the case |
| Case file — UW-2026-10334 (Arjun Pillai) | Case file | Every desk agent working the case |
| Case file — UW-2026-10338 (Lucy Henderson) | Case file | Every desk agent working the case |
| Case file — UW-2026-10341 (Tomás Alvarez) | Case file | Every desk agent working the case |
| Case file — UW-2026-10346 (Fatima Haddad) | Case file | Every desk agent working the case |
| Case file — UW-2026-10350 (Oliver Grant) | Case file | Every desk agent working the case |

## Schema

One JSON object per file in `uw_knowledge/`; the file name is the `id` plus
`.json` (UTF-8).

| Field | Type | Index attributes | Notes |
| --- | --- | --- | --- |
| `id` | `Edm.String` | key, filterable | Kebab-case, e.g. `guide-medical-manual`. |
| `title` | `Edm.String` | searchable, filterable, sortable (`en.microsoft`) | Exact title the agents cite. |
| `category` | `Edm.String` | searchable, filterable, facetable | `Underwriting guide`, `Policy terms`, `Rule`, `Reinsurance`, `Operations` or `Case file`. |
| `caseNumber` | `Edm.String` | searchable, filterable | e.g. `UW-20261119-NB004`; empty except for case files. |
| `owner` | `Edm.String` | filterable, facetable | Owning team, e.g. `Medical Underwriting`. |
| `content` | `Edm.String` | searchable (`en.microsoft`) | Plain text with numbered sections: 2,500–7,000 characters for guides and rules, 2,500–5,000 for case files. |
| `tags` | `Collection(Edm.String)` | searchable, filterable, facetable | Lowercase kebab-case keywords. |
| `lastUpdated` | `Edm.DateTimeOffset` | filterable, sortable | `2026-11-23T00:00:00Z`. |

Semantic configuration `semantic-config-uw` (the default): title `title`,
content `content`, keywords `category` and `tags`. There are no vector fields.

## Prerequisites

* The search service from `bicep/main.bicep` (`search-caldovauw` in
  `rg-caldova-underwriting`, with the semantic ranker enabled by
  `bicep/aisearch.bicep`).
* Azure CLI signed in with `az login`, to the subscription that holds it.
* **Search Service Contributor** (create the index) and **Search Index Data
  Contributor** (upload documents) on the search service. `bicep/main.bicep`
  grants both to every principal in the `principals` array of
  `bicep/main.bicepparam`.
* PowerShell 7+ (`pwsh`). Check the variables at the top of `setup-index.ps1`:
  `$SearchServiceName`, `$ResourceGroupName` and `$IndexName`.

## Run

From the repository root:

```pwsh
pwsh ./ai-search/setup-index.ps1
```

The script checks every JSON file (it parses, has every field, and its `id`
matches the file name), gets an Entra ID token for `https://search.azure.com`,
creates or updates the index (REST API `2024-07-01`), uploads all documents in
one batch (`@search.action: upload`, sent as UTF-8 so em dashes survive) and
prints the counts. It exits non-zero on any failure.

Re-running is safe: uploads replace documents with the same `id`. Deleting a
JSON file doesn't remove its document from the index, and index fields can't
be changed in place — delete the index and run the script again in either case.

## How the agents use it

* `UnderwritingAgentBase` gives every Foundry agent an `AzureAISearchTool` on
  this index: project connection `ai-search-connection-project` (from
  `bicep/foundry.bicep`, set as `AZURE_AI_SEARCH_CONNECTION_ID`), index
  `AZURE_AI_SEARCH_INDEX_NAME` = `uw_knowledge`, query type **simple**, top
  **5** results.
* The Foundry account and project managed identities read the index with
  **Search Index Data Reader** (granted in `bicep/main.bicep`).
* The shared guardrails tell each agent to cite `uw_knowledge` documents by
  their exact title, and each agent's instructions name the titles it relies
  on — so keep titles unchanged. Case files can be found by case number
  (`caseNumber` is searchable and filterable).
* When `UnderwritingManual.cs` or `ScenarioCases.cs` change, update the matching
  guides or case files so the agents and the workbench stay consistent.
* When the desk's `DeskRules.cs` or its cases change, update the `desk-*.json`
  guides or `case-uw-2026-*.json` files, and keep the titles in
  `DeskGuard.GuideTitles` and `UnderwritingAgentBase.DeskGuardrails` in step.
