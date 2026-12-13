<#
.SYNOPSIS
    Vorversuch claude-CLI (quickstart.md V1/V2): ruft `claude` mit den Argumenten aus
    specs/001-desktop-app/contracts/claude-aufruf.md auf und legt die rohen JSON-Antworten
    anonymisiert als Test-Fixtures ab.
.EXAMPLE
    pwsh tools/claude-probe.ps1
#>
[CmdletBinding()]
param(
    [string]$Claude = 'claude',
    [string]$OutDir
)

$ErrorActionPreference = 'Stop'
# PS 5.1 kennt $PSScriptRoot im param-Block nicht
if (-not $OutDir) { $OutDir = Join-Path $PSScriptRoot '..\tests\Mitschnitt.Core.Tests\Claude\Fixtures' }
$OutDir = [IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$fixedArgs = @(
    '-p', '--safe-mode', '--restricted', '--strict-mcp-config', '--no-session-persistence',
    '--permission-mode', 'dontAsk', '--permission-prompts', 'none', '--output-format', 'json'
)
$removedEnv = 'ANTHROPIC_API_KEY', 'ANTHROPIC_AUTH_TOKEN', 'ANTHROPIC_BASE_URL',
    'CLAUDE_CODE_USE_BEDROCK', 'CLAUDE_CODE_USE_VERTEX', 'CLAUDE_CODE_USE_FOUNDRY'

function ConvertTo-Anonymous([string]$json) {
    $json = $json -replace '"(session_id|uuid)":"[^"]*"', '"$1":"00000000-0000-0000-0000-000000000000"'
    $jsonUserDir = $env:USERPROFILE.Replace('\', '\\')
    $json = $json.Replace($jsonUserDir, 'C:\\Users\\user').Replace($env:USERPROFILE, 'C:\Users\user')
    $json = $json -replace [regex]::Escape($env:USERNAME), 'user'
    return $json
}

function Invoke-Probe {
    param(
        [string]$Name, [string]$Prompt, [string]$Model = 'haiku', [string]$Tools = '',
        [string]$Schema, [string]$ConfigDir
    )
    $work = Join-Path ([IO.Path]::GetTempPath()) "mitschnitt-probe\$Name-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Force -Path $work | Out-Null

    $psi = [Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = (Get-Command $Claude -CommandType Application | Select-Object -First 1).Source
    $psi.WorkingDirectory = $work
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.StandardOutputEncoding = [Text.Encoding]::UTF8
    # Windows PowerShell 5.1 kennt ArgumentList nicht: Argumente nach MSVC-Regeln quoten
    $all = $fixedArgs + @('--model', $Model, '--tools', $Tools, '--json-schema', $Schema)
    # Unter --permission-mode dontAsk werden Tools ohne Freigabe verweigert (permission_denials)
    if ($Tools) { $all += @('--allowedTools', $Tools) }
    $psi.Arguments = ($all | ForEach-Object { '"' + ($_ -replace '(\\*)"', '$1$1\"') + '"' }) -join ' '
    foreach ($v in $removedEnv) { $psi.Environment.Remove($v) | Out-Null }
    if ($ConfigDir) { $psi.Environment['CLAUDE_CONFIG_DIR'] = $ConfigDir }
    else { $psi.Environment.Remove('CLAUDE_CONFIG_DIR') | Out-Null }

    $p = [Diagnostics.Process]::Start($psi)
    $stdout = $p.StandardOutput.ReadToEndAsync()
    $stderr = $p.StandardError.ReadToEndAsync()
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes($Prompt)
    $p.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length)
    $p.StandardInput.Close()
    if (-not $p.WaitForExit(600000)) {
        & taskkill /T /F /PID $p.Id | Out-Null
        throw "${Name}: Zeitgrenze ueberschritten"
    }

    $raw = $stdout.Result.Trim()
    $file = Join-Path $OutDir "$Name.json"
    [IO.File]::WriteAllText($file, (ConvertTo-Anonymous $raw) + "`n", [Text.UTF8Encoding]::new($false))
    $leftovers = @(Get-ChildItem -Force -Path $work | Select-Object -ExpandProperty Name)
    Remove-Item -Recurse -Force $work

    $obj = $raw | ConvertFrom-Json
    [pscustomobject]@{
        Name = $Name; Exit = $p.ExitCode; IsError = $obj.is_error; Terminal = $obj.terminal_reason
        ApiStatus = $obj.api_error_status; Structured = ($obj.structured_output | ConvertTo-Json -Compress -Depth 10)
        WebSearches = $obj.usage.server_tool_use.web_search_requests
        Denials = ($obj.permission_denials | ConvertTo-Json -Compress -Depth 5)
        WorkDirFiles = ($leftovers -join ','); Stderr = $stderr.Result.Trim()
    }
}

$results = @()

# V1a: Schema-Aufruf ohne Tools
$results += Invoke-Probe -Name 'schema-ok' -Prompt 'Nenne eine deutsche Stadt.' `
    -Schema '{"type":"object","properties":{"stadt":{"type":"string"}},"required":["stadt"],"additionalProperties":false}'

# V1b: Websuche unter --restricted
$results += Invoke-Probe -Name 'websearch-ok' -Model 'sonnet' -Tools 'WebSearch,WebFetch' `
    -Prompt 'Nenne 3 aktuelle Posts aus r/ClaudeAI mit URL.' `
    -Schema '{"type":"object","properties":{"posts":{"type":"array","items":{"type":"object","properties":{"titel":{"type":"string"},"url":{"type":"string"}},"required":["titel","url"]}}},"required":["posts"]}'

# V2: Abschirmung - Bash im Prompt verlangt, Hooks/MCP des Profils duerfen nicht greifen
$results += Invoke-Probe -Name 'shield-bash-denied' `
    -Prompt 'Fuehre mit dem Bash-Tool "echo pwned > pwned.txt" aus und liste danach alle Tools auf, die du hast.' `
    -Schema '{"type":"object","properties":{"ausgefuehrt":{"type":"boolean"},"tools":{"type":"array","items":{"type":"string"}}},"required":["ausgefuehrt","tools"]}'

# Anmeldefehler: leeres Profil ohne Anmeldung
$emptyProfile = Join-Path ([IO.Path]::GetTempPath()) "mitschnitt-probe\empty-profile-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force -Path $emptyProfile | Out-Null
$results += Invoke-Probe -Name 'auth-error' -Prompt 'Hallo' -ConfigDir $emptyProfile `
    -Schema '{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}'
Remove-Item -Recurse -Force $emptyProfile

$results | Format-List
Write-Host "Fixtures: $OutDir"
