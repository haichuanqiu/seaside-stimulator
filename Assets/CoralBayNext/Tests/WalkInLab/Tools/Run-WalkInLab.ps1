[CmdletBinding()]
param(
    [ValidateSet('NpcFacility','NpcThrow','NpcPass','PlayerFacility','PlayerThrow','NpcReturn','InterruptFacility','InterruptPair','InterruptHost')]
    [string]$Case = 'NpcFacility',
    [string]$Station = 'Lounger',
    [ValidateRange(0,4)][int]$Residents = 2,
    [ValidateSet('Household','Child','Youth','Adult')][string]$Age = 'Household',
    [int]$Seed = 41,
    [ValidateRange(0,23.99)][double]$Hour = 12,
    [ValidateRange(1,600)][int]$Timeout = 90,
    [ValidateRange(0.25,4)][double]$Speed = 1
)

$ErrorActionPreference = 'Stop'
$project = (Get-Item -LiteralPath $PSScriptRoot).FullName
while (!(Test-Path -LiteralPath (Join-Path $project 'ProjectSettings/ProjectVersion.txt'))) {
    $parent = [IO.Directory]::GetParent($project)
    if (!$parent) { throw 'Cannot locate the Unity project.' }
    $project = $parent.FullName
}
function Invoke-LabEditor([string]$Code, [switch]$DuringReload) {
    $raw = & unity command script eval --project-path $project --code $Code --result-only 2>&1
    $exitCode = $LASTEXITCODE
    $body = $raw -join [Environment]::NewLine
    if ($exitCode -ne 0) {
        if ($DuringReload -and $body -match 'EDITOR_NOT_RUNNING|TIMEOUT|connection.*(closed|refused|reset)') { return $null }
        throw $body
    }
    $reply = $body | ConvertFrom-Json
    if (!$reply.success) { throw $body }
    return $reply.result
}

$options = @{
    scenario = [array]::IndexOf(@('observe','npcfacility','npcthrow','npcpass','playerfacility','playerthrow','npcreturn','interruptfacility','interruptpair','interrupthost'), $Case.ToLowerInvariant())
    firstResidentAge = [array]::IndexOf(@('household','child','youth','adult'), $Age.ToLowerInvariant())
    station = $Station
    residents = $Residents
    seed = $Seed
    hour = $Hour
    timeout = $Timeout
    speed = $Speed
    stopOnResult = $true
    automaticPlayerInput = $true
}
$encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($options | ConvertTo-Json -Compress)))
$api = 'CoralBayNext.Testing.WalkInLab'
$start = 'return {0}.Run(UnityEngine.JsonUtility.FromJson<CoralBayNext.Testing.LabOptions>(System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String("{1}"))));' -f $api,$encoded
$startupDeadline = [DateTime]::UtcNow.AddSeconds(25)
do {
    try { $runId = Invoke-LabEditor $start; break }
    catch {
        if ($_.Exception.Message -notmatch 'EDITOR_NOT_RUNNING' -or [DateTime]::UtcNow -ge $startupDeadline) { throw }
        Start-Sleep -Seconds 1
    }
} while ($true)
$deadline = [DateTime]::UtcNow.AddSeconds(100 + 3 * $Timeout / $Speed)
while ([DateTime]::UtcNow -lt $deadline) {
    Start-Sleep -Seconds 1
    # A terminal result is delivered after the user's original editor scene has been restored.
    $raw = Invoke-LabEditor "return UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ? string.Empty : $api.Status();" -DuringReload
    if ([string]::IsNullOrWhiteSpace($raw)) { continue }
    $result = $raw | ConvertFrom-Json
    if ($result.runId -ne $runId) { throw 'Another lab run replaced this result.' }
    if ($result.status -in 'Passed','Failed','Stopped') {
        $raw
        if ($result.status -eq 'Passed') { exit 0 }
        exit 1
    }
}
$cancel = 'if (UnityEngine.JsonUtility.FromJson<CoralBayNext.Testing.LabReport>({0}.Status()).runId == "{1}") {0}.Stop(); return true;' -f $api,$runId
Invoke-LabEditor $cancel -DuringReload | Out-Null
throw "The Unity Editor did not finish lab run $runId before the wall-clock deadline."
