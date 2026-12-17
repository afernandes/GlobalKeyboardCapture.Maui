$state = @{ restores = 0; queries = 0; delays = @() }
$ErrorActionPreference = 'Stop'
function Invoke-RestMethod {
    $state.queries++
    if ($state.queries -eq 1) { return @{ versions = @('2.0.0') } }
    return @{ versions = @('2.1.0') }
}
function Start-Sleep([int] $Seconds) { $state.delays += $Seconds }
function dotnet {
    $state.restores++
    $global:LASTEXITCODE = 1
    if ($permanent) { 'error NU1301: service unavailable'; return }
    if ($state.restores -eq 1) {
        'error NU1102: Unable to find package GlobalKeyboardCapture.Maui with version (>= 2.1.0)'
        'error NU1102:   - Found 4 version(s) in nuget.org'
        return
    }
    $path = Join-Path $args[($args.IndexOf('--packages') + 1)] 'globalkeyboardcapture.maui/2.1.0/globalkeyboardcapture.maui.2.1.0.nupkg'
    $null = New-Item -ItemType File -Path $path -Force
    $global:LASTEXITCODE = 0
}
$permanent = $false
$null = & "$PSScriptRoot/Restore-PublishedConsumer.ps1" -Version 2.1.0
if ($state.restores -ne 2 -or ($state.delays -join ',') -ne '5,10') { throw 'Unexpected restore retries.' }
$permanent = $true
try {
    $null = & "$PSScriptRoot/Restore-PublishedConsumer.ps1" -Version 2.1.0
    throw 'Permanent failure ignored.'
}
catch {
    if ($_.Exception.Message -notlike 'Consumer restore failed*' -or $state.restores -ne 3) { throw }
}
$global:LASTEXITCODE = 0
'Index recovery tests passed.'
