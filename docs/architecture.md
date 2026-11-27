# Architecture

> **Underwriting Team in a Day** — Caldova Life (fictional). This is a generic target-state view: system names describe roles, not products.

## Where the workbench sits

The agentic **Underwriting Workbench** takes the place of the new business / increase / underwriting workbench in a life insurer's landscape: between the channels (adviser portal, inbound mail and email) and the systems of record. The agents run on **Microsoft Foundry**; they reach each system through **MCP tools** served by the backend, so the systems of record stay the source of truth and every action is audited.

```mermaid
flowchart TB
  subgraph Channels
    AP[Adviser portal<br/>e-applications · alterations · follow-ups]
    MAIL[Inbound mail & email<br/>paper forms · GP reports · financials]
  end
  subgraph Capture["Capture & rules"]
    IDP[Document capture<br/>AI/OCR]
    RULES[Rules engine<br/>automated underwriting]
    BPM[Workflow BPM<br/>cases · tasks · SLA clocks]
  end
  subgraph WB["Underwriting Workbench — Microsoft Foundry agents (new)"]
    direction LR
    NADIA[Intake & Triage] --> TESSA[Team Leader plan]
    TESSA --> EVAN[Evidence & Follow-ups]
    EVAN --> MIRA[Medical] & FIONA[Financial & Occupation]
    MIRA & FIONA --> RHYS[Reinsurance]
    RHYS --> SOPHIE[Decision]
    SOPHIE --> HUMAN{{Human approval<br/>authority matrix}}
    HUMAN --> ISLA[Policy Issue & Comms]
    ISLA --> QUINN[Quality Assurance]
  end
  subgraph Ground["Grounding & tools"]
    SEARCH[(Azure AI Search<br/>uw_knowledge)]
    WEB[Web IQ]
    MCP[[MCP server<br/>caldova-uw-mcp /mcp]]
  end
  subgraph SoR["Systems of record"]
    PAS[Policy admin PAS]
    MDM[Customer master MDM]
    ARC[Document archive]
    ADV[Adviser register]
    RE[Reinsurer portal]
    CORR[Correspondence]
    CRM[CRM]
    EH[Event hub]
    DATA[Data platform]
  end
  AP --> NADIA
  MAIL --> IDP --> ARC
  IDP --> BPM
  NADIA -.-> RULES
  WB -.-> SEARCH & WEB
  WB ==> MCP
  MCP ==> PAS & MDM & ARC & ADV & RE & CORR & CRM & BPM & RULES
  ISLA --> EH --> DATA
```

## Flows the workbench reimagines

| Flow today | With the agent team | Scenario |
|---|---|---|
| Straight-through new business and alterations from the portals | Intake agent checks good order and runs the rules; STP cases are issued without a person and sampled by QA | [1 — Josh](scenarios.md#1-josh-nguyen--stp-new-business) |
| Underwriting follow-ups | Evidence agent orders from the grid and disclosures, chases on day 3/7/14, reads reports the day they land | [2 — Sarah](scenarios.md#2-sarah-mitchell--medical-referral-with-follow-ups) |
| Increases and alterations, customer enrichment | Totals across retail and group from the customer master; financial agent justifies business cover; reinsurance agent refers outside the treaty | [3 — David](scenarios.md#3-david-okafor--business-cover-increase-facultative) |
| Inbound documents (mail and email capture, AI/OCR) | Paper and evidence extracted, indexed and opened as cases; low-confidence fields checked by a person; agents read extracted fields | [4 — Ryan](scenarios.md#4-ryan-walsh--paper-application-self-employed) |
| Decision to policy admin, correspondence, CRM sync, events | Nothing reaches policy admin without approval (or the STP mandate); letters meet the Life Code; CRM and events updated | [5 — Emma](scenarios.md#5-emma-lawson--postponed-investigation-under-way) and all |

## The MCP tool surface

Served by the backend at `/mcp` (server label `caldova-uw-mcp`). Each agent is published with an **allowed-tools filter** so it can only call the tools its role needs (see `AgentProfiles.McpTools`). Every call is written to the case's audit trail (`IntegrationLog`) and streamed to the workbench's systems lane.

| Tool | System | Used by |
|---|---|---|
| `case_getApplication` | Adviser portal / document capture | Intake, Evidence, Medical, Financial |
| `mdm_findCustomer` | Customer master + policy admin | Intake, Financial, Reinsurance |
| `adviser_checkRegistration` | Adviser register | Intake, Issue |
| `rules_runAutomatedUnderwriting` | Rules engine | Intake, Team Leader |
| `evidence_getRequirements`, `evidence_chaseRequirement` | Workflow + correspondence | Evidence |
| `evidence_getDocument` | Document archive (AI/OCR fields) | Evidence, Medical, Financial |
| `manual_rateImpairments`, `manual_checkFinancials` | Underwriting manual | Medical, Financial, Decision |
| `reinsurance_checkTreaty`, `reinsurance_submitFacultative` | Treaty / reinsurer portal | Reinsurance, Decision |
| `decision_checkAuthority`, `decision_getApprovalStatus` | Authority matrix / workflow | Decision, Issue, Quality |
| `policy_issue` | Policy admin (refuses without approval or STP) | Issue |
| `comms_generateLetter` | Correspondence (+ archive, adviser portal) | Issue |
| `crm_updateCase` | CRM | Issue |
| `qa_getCaseFile` | Data platform (case file + audit trail) | Quality, Team Leader |
| `workbench_getPipeline` | Data platform | Team Leader |

The systems are simulated in memory (`src/backend/Services/CaldovaSystems.cs`); the deterministic rules live in `src/backend/Services/UnderwritingManual.cs` and are written up for the agents in `ai-search/uw_knowledge`.

## The underwriting desk: a headless CRM pattern

The desk (`/desk`, see [desk.md](desk.md)) shows a different shape for an underwriting front end: the data, security, rules and audit sit in one data platform (Dataverse in production; simulated tables here), and the screens are built in code for one job — a customer 360, a relationship map, a logic flow, a rules studio. Agents reach the same data through MCP, under the person's permissions.

```mermaid
flowchart LR
  subgraph Screens["Screens built for the job"]
    HOME[Home: agents and the day's queue] --> QUEUE[Cases: status and search] --> RUN[Case workflow:<br/>agent session + human review]
    CUST[Customers] --> C360
    C360[Customer 360] --> MAP[Relationship map] --> CASE[Case] --> LOGIC[Decision logic] --> AIR[Reasoning] --> DEC[Decisions]
    STUDIO[Rules studio]
  end
  subgraph Data["Desk records — Dataverse-shaped tables in memory (DeskHub: one DeskState per case)"]
    T[(People · cover · cases · items · evidence<br/>disclosure answers · decisions · reviews · redactions<br/>rule versions · AI recommendations · runs · tool calls)]
    SEC{{Security roles across<br/>Northvale Life and Caldova Life}}
  end
  ENGINE[Rules engine<br/>DeskRules: rules as data]
  subgraph Agents["Microsoft Foundry agents"]
    LINK[Link-finding] & SCREEN[Genetic screen] & REASON[Evidence reasoning] & SIM[Similar decisions] & RULES[Rules assistant]
    NADIA[Intake] & ISLA[Letters and variations]
  end
  MCP[[MCP server /mcp<br/>dataverse_* · documents_* · screen_genetic<br/>manual_lookup · rules_* · admin_*]]
  ADMIN[Northvale admin system]
  Screens --> T
  Screens --> ENGINE
  RUN -. runs .-> Agents
  Agents ==> MCP ==> T & ENGINE & ADMIN
  SEC -.-> Screens & MCP
```

| Tool | What it reaches | Used by |
|---|---|---|
| `dataverse_search`, `dataverse_query` | Desk records across both books, security-trimmed | Link-finding, Evidence reasoning, Intake, Issue |
| `dataverse_create` | AI recommendations and decision items only | Evidence reasoning, Intake |
| `dataverse_searchDecisions` | Past decisions in both books | Evidence reasoning, Similar decisions |
| `documents_list`, `documents_read`, `screen_genetic` | Document store (screened working copies; originals in the secured store) | Genetic screen, Evidence reasoning, Link-finding, Intake |
| `manual_lookup`, `rules_evaluate` | Both books' manuals and the rules engine | Evidence reasoning, Link-finding, Similar decisions, Rules assistant |
| `rules_getRuleSet`, `rules_runTests`, `rules_simulate` | Rules studio: versions, tests, impact simulation | Rules assistant |
| `admin_getPolicy`, `admin_sendVariation` | Northvale admin system (variation only when every item is decided, and co-signed where needed) | Issue |

In production the records become Dataverse tables with security roles set to the group's privacy and consent position, the screens become Power Apps code apps (or any front end on the Dataverse Web API), the tools become the Dataverse MCP server plus custom MCP tools, and the models run in Australian regions.

## Azure deployment

```mermaid
flowchart LR
  subgraph RG["rg-caldova-underwriting"]
    APP[App Service app-caldovauw-backend<br/>Blazor workbench · APIs · /mcp<br/>system-assigned identity]
    FDY[Foundry aif-caldovauw<br/>project aif-caldovauw-project<br/>gpt-5.5 DataZoneStandard]
    SRCH[(AI Search search-caldovauw<br/>uw_knowledge)]
    APPI[App Insights appi-caldovauw<br/>+ Log Analytics]
    KV[Key Vault kv-caldovauw]
    ST[Storage stcaldovauw]
  end
  APP -- Azure AI User / Developer --> FDY
  FDY -- AAD connection, Search Index Data Reader --> SRCH
  FDY -- MCP over HTTPS --> APP
  FDY -- tracing connection --> APPI
  APP --> APPI
```

| Resource | Bicep | Notes |
|---|---|---|
| Foundry account, project, model deployment | `bicep/foundry.bicep` | `gpt-5.5` DataZoneStandard, 600K TPM; AI Search and App Insights project connections |
| Azure AI Search | `bicep/aisearch.bicep` | Basic, semantic ranker, AAD auth (`searchLocation` param) |
| App Service plan + backend web app | `bicep/appservice.bicep` | Linux .NET 10, S1, `APP_MCP_URL` set to its own host so Foundry can reach `/mcp` |
| Monitoring, storage, Key Vault | `monitoring.bicep`, `storage.bicep`, `keyvault.bicep` | |
| Role assignments | `bicep/main.bicep` | Backend identity and listed principals → Foundry (OpenAI User, Azure AI User, Azure AI Developer); Foundry identities → Search Index Data Reader + Search Service Contributor; principals → Search Index Data Contributor + Search Service Contributor |

**Security notes.** No keys in code: every call uses Entra ID (`DefaultAzureCredential`, managed identity in App Service). The MCP endpoint is unauthenticated in this demo so Foundry can call it — for production, put it behind API Management or add a token header in the MCP tool definition, and use private networking. Health information in the scenarios is fictional.
