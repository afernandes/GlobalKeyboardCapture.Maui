[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string] $Version)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:NUGET_API_KEY)) { throw 'Missing NuGet credential.' }
$symbols = Get-Item -LiteralPath "release/GlobalKeyboardCapture.Maui.$Version.snupkg"
# SymbolPackagePublish/4.9.0 accepts the archive as the first multipart file.
# The CLI can silently skip a standalone .snupkg when used with a v2 endpoint.
$request = @{
    Uri = 'https://www.nuget.org/api/v2/symbolpackage'
    Method = 'Put'
    Headers = @{ 'X-NuGet-ApiKey' = $env:NUGET_API_KEY }
    Form = @{ package = $symbols }
    MaximumRedirection = 0
    TimeoutSec = 120
    SkipHttpErrorCheck = $true
}
for ($attempt = 1; $attempt -le 6; $attempt++) {
    $response = Invoke-WebRequest @request
    # A conflict indicates pending indexing. The next step verifies the indexed payload.
    if ($response.StatusCode -in 201, 409) { return }
    if ($response.StatusCode -ne 404 -or $attempt -eq 6) {
        throw "NuGet rejected the symbol package (HTTP $($response.StatusCode))."
    }
    Start-Sleep -Seconds 10
}
