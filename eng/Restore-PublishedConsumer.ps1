[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string] $Version,
    [ValidateRange(1,30)][int] $Attempts = 10
)
$ErrorActionPreference = 'Stop'
$index = 'https://api.nuget.org/v3-flatcontainer/globalkeyboardcapture.maui/index.json'
$project = 'GlobalKeyboardCapture.Maui.Sample/GlobalKeyboardCapture.Maui.Sample.csproj'
$cache = [IO.Directory]::CreateTempSubdirectory('gkc-smoke-').FullName
for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
    $versions = (Invoke-RestMethod -Uri $index -TimeoutSec 45).versions
    if ($versions -contains $Version) {
        $output = @(dotnet restore $project --no-http-cache --packages $cache --source https://api.nuget.org/v3/index.json -p:Configuration=Release -p:TargetFrameworks=net10.0-android "-p:PackageSmokeVersion=$Version" -p:PublishTrimmed=true)
        $status = $LASTEXITCODE
        $output | Write-Output
        if ($status -eq 0) {
            $package = "globalkeyboardcapture.maui/$Version/globalkeyboardcapture.maui.$Version.nupkg"
            if (!(Test-Path -LiteralPath (Join-Path $cache $package))) { throw 'Expected exact package version in isolated cache.' }
            return
        }
        $errors = @($output -match '\berror\b')
        if (!$errors.Count -or ($errors -notmatch 'NU1102:.*(GlobalKeyboardCapture\.Maui with version|Found \d+ version)')) {
            throw 'Consumer restore failed independently of NuGet indexing.'
        }
    }
    if ($attempt -eq $Attempts) { throw "NuGet indexing did not converge for $Version." }
    Start-Sleep -Seconds ([Math]::Min(60, 5 * [Math]::Pow(2, $attempt - 1)))
}
