[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string] $Version)

$ErrorActionPreference = 'Stop'
$tag = "v$Version"
$releases = gh release list --limit 100 --json tagName,isDraft | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect releases.' }
$existing = $releases | Where-Object tagName -CEQ $tag
if (!$existing) {
    'reuse=false' >> $env:GITHUB_OUTPUT
    return
}
if (!$existing.isDraft) { throw 'Public releases are immutable.' }

$null = New-Item -ItemType Directory -Path release -Force
$prefix = "GlobalKeyboardCapture.Maui.$Version"
$files = @("$prefix.nupkg", "$prefix.snupkg", "$prefix.spdx.json")
foreach ($name in ($files + 'SHA256SUMS')) {
    gh release download $tag --dir release --pattern $name
    if ($LASTEXITCODE -ne 0) { throw "Missing draft asset $name." }
}
$checksums = @(Get-Content -LiteralPath release/SHA256SUMS)
if ($checksums.Count -ne $files.Count) { throw 'Unexpected checksum manifest.' }
foreach ($name in $files) {
    $hash = (Get-FileHash -LiteralPath "release/$name" -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($checksums -cnotcontains "$hash  $name") { throw "Checksum mismatch for $name." }
    $workflow = "$env:GITHUB_REPOSITORY/.github/workflows/release.yml"
    gh attestation verify "release/$name" --repo $env:GITHUB_REPOSITORY --signer-workflow $workflow --source-ref $env:GITHUB_REF --source-digest $env:GITHUB_SHA
    if ($LASTEXITCODE -ne 0) { throw "Untrusted release artifact $name." }
}
'reuse=true' >> $env:GITHUB_OUTPUT
