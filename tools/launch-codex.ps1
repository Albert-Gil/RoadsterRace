[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory)]
    [ValidateSet('pm', 'developer', 'netcode', 'graphics', 'ux-ui', 'unity', 'reviewer')]
    [string] $Agent,

    [Parameter(Mandatory)]
    [ValidatePattern('\A[A-Z]{1,12}-?[0-9]{1,4}[A-Z]?(?:\.(?:[A-Z]|[0-9]{1,4}[A-Z]?))*\z')]
    [string] $Task,

    [ValidateSet('gpt-6.2-sol', 'gpt-6.3-astra')]
    [string] $Model,

    [ValidateSet('medium', 'high')]
    [string] $Effort,

    [switch] $DryRun
)

$Agent = $Agent.ToLowerInvariant()
$repoRoot = Split-Path -Parent $PSScriptRoot
$roleDoc = "docs/roles/$Agent.md"
foreach ($path in @('AGENTS.md', 'AI_HANDOFF.md', 'docs/plans/PROGRESS.md', 'docs/ai/tool-routing.md', $roleDoc)) {
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $path) -PathType Leaf)) {
        throw "Required repository file is missing ($path). Launch from a complete RoadsterRace checkout."
    }
}

if (-not $Model) {
    $Model = if ($Agent -eq 'graphics') { 'gpt-6.3-astra' } else { 'gpt-6.2-sol' }
}
$Model = $Model.ToLowerInvariant()
if (-not $Effort) {
    $Effort = if ($Model -eq 'gpt-6.2-sol') { 'high' } else { 'medium' }
}
$Effort = $Effort.ToLowerInvariant()
if ($Model -eq 'gpt-6.2-sol' -and $Effort -ne 'high') {
    throw 'GPT-6.2 Sol requires high reasoning effort for RoadsterRace.'
}

# Keep the initial prompt free of embedded double quotes for Windows PowerShell native argument passing.
$prompt = @"
Work as the primary RoadsterRace $Agent specialist for $Task on Albert-Gil/RoadsterRace main.
Read the complete AGENTS.md from the repository, including rules past the 32 KiB startup cutoff and linked rules
applicable to this task. Read $roleDoc, AI_HANDOFF.md, docs/plans/PROGRESS.md, the assigned item in its approved
plan, and docs/ai/tool-routing.md. Follow the canonical role and one-item turn. Verify owner assignment, plan
approval, allowed files and dependencies. A launcher invocation names the task and does not approve an unapproved plan.

Before substantive implementation or review, and whenever a new phase needs different capabilities, automatically
search this client's skill catalog and plugin, connector and MCP discovery, even when nothing was tagged.
Choose the smallest approved set that covers implementation and verification. Read selected skill instructions
and required references, apply them and invoke the relevant authorized tools. Follow the routing policy and owner
decisions, including Unity priority and deploy exclusions. Try the approved fallback when blocked, and report
the exact limitation and what you used. Record skills actually read and applied, integrations invoked and checks run.

Fetch and verify GitHub main and the remote handoff. Stop if another agent holds the turn. Continue an existing
claim only when it belongs to this turn. Otherwise publish a claim-only commit based on the verified current head
with a normal non-force push and confirm ownership on GitHub before edits or review. Follow the handoff protocol
if you cannot publish. Use read-only delegates only when explicitly authorized and justified. The primary owns the
turn and checks. Run the required gates, record verified results and open items, and publish the handoff and release
to holder none. Confirm release on GitHub and recommend one next action with platform, model and effort.
"@

# A single-line native argument also works with the npm codex.cmd shim.
$initialMessage = $prompt -replace '\r?\n', ' '
$launchArgs = @('--model', $Model, '-c', "model_reasoning_effort=$Effort", '--', $initialMessage)
if ($DryRun) {
    [pscustomobject]@{
        Agent = $Agent
        Task = $Task
        Model = $Model
        Effort = $Effort
        RoleFile = $roleDoc
        WorkingDirectory = 'RoadsterRace root resolved from the launcher'
        Command = 'codex'
        Arguments = $launchArgs
        Prompt = $prompt
    }
    return
}

$codex = Get-Command codex -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $codex) {
    throw 'Codex CLI is missing from PATH. Open a shell with the supported Codex CLI available.'
}

Push-Location -LiteralPath $repoRoot -ErrorAction Stop
try {
    $catalog = & $codex.Source debug models --bundled 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw 'This Codex CLI cannot read its bundled model catalog. Use a current Codex CLI.'
    }

    try {
        $models = ($catalog -join [Environment]::NewLine | ConvertFrom-Json -ErrorAction Stop).models
    } catch {
        throw 'Codex returned an unreadable model catalog. Check the installed CLI version.'
    }
    $selected = $models | Where-Object slug -EQ $Model | Select-Object -First 1
    if (-not $selected -or $Effort -notin $selected.supported_reasoning_levels.effort) {
        throw "This Codex CLI does not advertise $Model with $Effort effort. Check the installed version and model availability."
    }

    & $codex.Source @launchArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Codex exited with code $LASTEXITCODE for $Model ($Effort). Check the CLI error and account model access."
    }
} finally {
    Pop-Location
}
