[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string] $Version,
    [Parameter(Mandatory)][string] $Directory,
    [int] $Attempts = 1
)

$ErrorActionPreference = 'Stop'
$prefix = "GlobalKeyboardCapture.Maui.$Version"
$files = @{
    package = @("https://api.nuget.org/v3-flatcontainer/globalkeyboardcapture.maui/$Version/globalkeyboardcapture.maui.$Version.nupkg", 'nupkg')
    symbols = @("https://www.nuget.org/api/v2/symbolpackage/GlobalKeyboardCapture.Maui/$Version", 'snupkg')
}
foreach ($kind in 'package', 'symbols') {
    $uri, $extension = $files[$kind]
    $file = "$prefix.$extension"
    $destination = Join-Path $env:RUNNER_TEMP $file
    $available = $false
    for ($i = 1; $i -le $Attempts; $i++) {
        try {
            Invoke-WebRequest -Uri $uri -OutFile $destination -TimeoutSec 60
        }
        catch {
            if ([int]$_.Exception.Response.StatusCode -ne 404) { throw }
            if ($i -lt $Attempts) { Start-Sleep -Seconds 20 }
            continue
        }
        & "$PSScriptRoot/Compare-PackageContent.ps1" -Original (Join-Path $Directory $file) -Published $destination
        $available = $true
        break
    }
    if (!$available -and $Attempts -gt 1) { throw "Timed out waiting for $kind on NuGet." }
    "$kind=$($available.ToString().ToLowerInvariant())" >> $env:GITHUB_OUTPUT
}
