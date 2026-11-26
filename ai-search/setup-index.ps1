# Creates / updates the Azure AI Search index behind Underwriting Team in a Day
# (Caldova Life, a fictional Australian life insurer) and uploads every JSON
# document in ai-search/uw_knowledge/: the underwriting guides, the Southern
# Cross Re treaty summary, the rules and the five case files. The Foundry agents
# query the index with the AzureAISearchTool and cite documents by title.
# Adapted from the caldova-life-advisor ai-search/setup-index.ps1 pattern: one
# index, keyword search with a default semantic configuration, no vector fields.
#
# Usage:  pwsh ./ai-search/setup-index.ps1
# Needs:  az login, with Search Service Contributor (create the index) and
#         Search Index Data Contributor (upload documents) on the search service.

$SearchServiceName = "search-caldovauw"          # aiSearchName output of bicep/main.bicep (search-<baseName>)
$ResourceGroupName = "rg-caldova-underwriting"   # resource group used by bicep/deploy.ps1
$IndexName = "uw_knowledge"                      # AZURE_AI_SEARCH_INDEX_NAME used by the agents

$searchEndpoint = "https://$SearchServiceName.search.windows.net"
$apiVersion = "2024-07-01"
$documentFolder = Join-Path $PSScriptRoot "uw_knowledge"
$requiredFields = @("id", "title", "category", "caseNumber", "owner", "content", "tags", "lastUpdated")

function Stop-WithError([string]$Message) {
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

function Get-ResponseError($ErrorRecord) {
    if ($ErrorRecord.ErrorDetails -and $ErrorRecord.ErrorDetails.Message) { return $ErrorRecord.ErrorDetails.Message }
    return $ErrorRecord.Exception.Message
}

Write-Host "Search service: $SearchServiceName (resource group $ResourceGroupName)"
Write-Host "Index:          $IndexName"

# --- 1. Read and check every document first, so nothing is sent if one is broken.
if (-not (Test-Path $documentFolder)) { Stop-WithError "Document folder not found: $documentFolder" }
$files = @(Get-ChildItem -Path $documentFolder -Filter "*.json" -File | Sort-Object Name)
if ($files.Count -eq 0) { Stop-WithError "No JSON documents found in $documentFolder" }

$documents = @()
foreach ($file in $files) {
    try {
        $doc = Get-Content -Path $file.FullName -Raw -Encoding utf8 | ConvertFrom-Json -ErrorAction Stop
    }
    catch {
        Stop-WithError "$($file.Name) is not valid JSON: $($_.Exception.Message)"
    }
    $missing = @($requiredFields | Where-Object { $doc.PSObject.Properties.Name -notcontains $_ })
    if ($missing.Count -gt 0) { Stop-WithError "$($file.Name) is missing field(s): $($missing -join ', ')" }
    if ($doc.id -ne $file.BaseName) { Stop-WithError "$($file.Name): id '$($doc.id)' must match the file name" }

    # ConvertFrom-Json (PowerShell 7) turns ISO 8601 strings into DateTime; send the date back as UTC ISO 8601.
    $doc.lastUpdated = ([datetime]$doc.lastUpdated).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [cultureinfo]::InvariantCulture)
    $doc | Add-Member -NotePropertyName "@search.action" -NotePropertyValue "upload" -Force
    $documents += $doc
}
Write-Host "Read $($documents.Count) documents from $documentFolder"

# --- 2. Confirm the search service exists (best effort: needs read access to the resource group).
$found = az search service show --name $SearchServiceName --resource-group $ResourceGroupName --query name -o tsv 2>$null
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($found)) {
    Write-Warning "Couldn't confirm search service '$SearchServiceName' in resource group '$ResourceGroupName' with az; continuing."
}

# --- 3. AAD bearer token for Azure AI Search (aisearch.bicep enables aadOrApiKey authentication).
$token = az account get-access-token --resource "https://search.azure.com" --query accessToken -o tsv
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($token)) {
    Stop-WithError "Couldn't get an access token for Azure AI Search. Run 'az login' (and 'az account set --subscription <id>') first."
}
$headers = @{ Authorization = "Bearer $token" }

# --- 4. Create or update the index: keyword search (en.microsoft analyzer) plus a default semantic configuration.
$indexDefinition = [ordered]@{
    name     = $IndexName
    fields   = @(
        [ordered]@{ name = "id"; type = "Edm.String"; key = $true; searchable = $false; filterable = $true; sortable = $false; facetable = $false }
        [ordered]@{ name = "title"; type = "Edm.String"; searchable = $true; filterable = $true; sortable = $true; facetable = $false; analyzer = "en.microsoft" }
        [ordered]@{ name = "category"; type = "Edm.String"; searchable = $true; filterable = $true; sortable = $false; facetable = $true }
        [ordered]@{ name = "caseNumber"; type = "Edm.String"; searchable = $true; filterable = $true; sortable = $false; facetable = $false }
        [ordered]@{ name = "owner"; type = "Edm.String"; searchable = $false; filterable = $true; sortable = $false; facetable = $true }
        [ordered]@{ name = "content"; type = "Edm.String"; searchable = $true; filterable = $false; sortable = $false; facetable = $false; analyzer = "en.microsoft" }
        [ordered]@{ name = "tags"; type = "Collection(Edm.String)"; searchable = $true; filterable = $true; sortable = $false; facetable = $true }
        [ordered]@{ name = "lastUpdated"; type = "Edm.DateTimeOffset"; searchable = $false; filterable = $true; sortable = $true; facetable = $false }
    )
    semantic = [ordered]@{
        defaultConfiguration = "semantic-config-uw"
        configurations       = @(
            [ordered]@{
                name              = "semantic-config-uw"
                prioritizedFields = [ordered]@{
                    titleField                = @{ fieldName = "title" }
                    prioritizedContentFields  = @(@{ fieldName = "content" })
                    prioritizedKeywordsFields = @(@{ fieldName = "category" }, @{ fieldName = "tags" })
                }
            }
        )
    }
}

$indexBody = $indexDefinition | ConvertTo-Json -Depth 20
try {
    Invoke-RestMethod -Method Put -Uri "$searchEndpoint/indexes/${IndexName}?api-version=$apiVersion" -Headers $headers `
        -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($indexBody)) -ErrorAction Stop | Out-Null
    Write-Host "Index '$IndexName' created or updated (default semantic configuration 'semantic-config-uw')."
}
catch {
    Stop-WithError ("Couldn't create or update index '$IndexName': $(Get-ResponseError $_)" +
        "`nIf the index already exists with a different schema, delete it (Azure portal, or REST DELETE /indexes/$IndexName) and run this script again.")
}

# --- 5. Upload every document in one batch. The body is sent as UTF-8 bytes so em dashes and other characters survive.
$batchBody = @{ value = $documents } | ConvertTo-Json -Depth 20
try {
    $response = Invoke-RestMethod -Method Post -Uri "$searchEndpoint/indexes/${IndexName}/docs/index?api-version=$apiVersion" -Headers $headers `
        -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($batchBody)) -ErrorAction Stop
}
catch {
    Stop-WithError "Couldn't upload documents to '$IndexName': $(Get-ResponseError $_)"
}

$results = @($response.value)
$succeeded = @($results | Where-Object { $_.status })
$failed = @($results | Where-Object { -not $_.status })

Write-Host ""
Write-Host "Uploaded $($succeeded.Count) of $($documents.Count) documents to '$IndexName':"
$documents | Group-Object category | Sort-Object Name | ForEach-Object { Write-Host ("  {0,-20} {1,3}" -f $_.Name, $_.Count) }
if ($failed.Count -gt 0) {
    foreach ($f in $failed) { Write-Host ("  FAILED {0}: {1}" -f $f.key, $f.errorMessage) -ForegroundColor Red }
    Stop-WithError "$($failed.Count) document(s) failed to upload."
}
if ($succeeded.Count -ne $documents.Count) {
    Stop-WithError "The service confirmed $($succeeded.Count) of $($documents.Count) documents."
}

# --- 6. Document count reported by the service (indexing is near real time, so allow a moment).
Start-Sleep -Seconds 2
try {
    $count = Invoke-RestMethod -Method Get -Uri "$searchEndpoint/indexes/${IndexName}/docs/`$count?api-version=$apiVersion" -Headers $headers -ErrorAction Stop
    Write-Host "Documents in '$IndexName' now: $("$count".Trim([char]0xFEFF, ' '))"
}
catch {
    Write-Warning "Couldn't read the document count: $(Get-ResponseError $_)"
}

Write-Host "Done. The agents query '$IndexName' through the Foundry project connection 'ai-search-connection-project'."
exit 0
