$ErrorActionPreference = 'Stop'
$previousOutput = $env:GITHUB_OUTPUT
$directory = [IO.Directory]::CreateTempSubdirectory('gkc-recovery-').FullName
$env:GITHUB_OUTPUT = Join-Path $directory 'output'
$prefix = 'GlobalKeyboardCapture.Maui.2.0.1'

function Assert-Rejected([scriptblock] $Operation, [string] $Reason) {
    try { & $Operation }
    catch {
        if ($_.Exception.Message -like "*$Reason*") { return }
        throw
    }
    throw "Expected rejection for $Reason."
}

function New-TestArchive([string] $Name, [string] $Value) {
    $archive = [IO.Compression.ZipFile]::Open((Join-Path $directory $Name), 'Create')
    try {
        $writer = [IO.StreamWriter]::new($archive.CreateEntry('file').Open())
        try { $writer.Write($Value) }
        finally { $writer.Dispose() }
    }
    finally { $archive.Dispose() }
}

# GitHub is simulated. Local archive and checksum validation runs unchanged.
function gh {
    $global:LASTEXITCODE = 0
    switch ("$($args[0]) $($args[1])") {
        'release list' { '[{"tagName":"v2.0.1","isDraft":true}]' }
        'release download' { Copy-Item -LiteralPath $args[-1] -Destination release/ -Force }
        'attestation verify' {
            if ($args -notcontains '--source-digest' -or $args -notcontains '--source-ref' -or
                $args -notcontains '--signer-workflow') { throw 'Missing attestation constraint.' }
            if ($rejectProof) { $global:LASTEXITCODE = 1 }
        }
        default { throw "Unexpected GitHub command $args" }
    }
}

Push-Location $directory
try {
    New-TestArchive "$prefix.snupkg" 'original'
    New-TestArchive "$prefix.nupkg" 'unsigned'
    New-TestArchive 'changed.snupkg' 'changed'
    New-TestArchive 'same.snupkg' 'original'
    & "$PSScriptRoot/Compare-PackageContent.ps1" "$prefix.snupkg" 'same.snupkg'
    Assert-Rejected { & "$PSScriptRoot/Compare-PackageContent.ps1" "$prefix.snupkg" 'changed.snupkg' } 'Different package content'
    Assert-Rejected { & "$PSScriptRoot/Compare-PackageContent.ps1" "$prefix.nupkg" "$prefix.nupkg" } 'Missing repository signature'

    '{}' | Set-Content "$prefix.spdx.json"
    $manifest = Get-ChildItem "$prefix.*" | ForEach-Object {
        "$((Get-FileHash $_.FullName).Hash.ToLowerInvariant())  $($_.Name)"
    }
    $restore = { & "$PSScriptRoot/Restore-ReleaseDraft.ps1" -Version 2.0.1 }
    $manifest[0] | Set-Content SHA256SUMS
    Assert-Rejected $restore 'Unexpected checksum manifest'
    $manifest | Set-Content SHA256SUMS
    $rejectProof = $true
    Assert-Rejected $restore 'Untrusted release artifact'
    $rejectProof = $false
    & $restore
    if ((Get-Content $env:GITHUB_OUTPUT -Raw).Trim() -cne 'reuse=true') { throw 'Draft was not reused.' }
    'changed' | Set-Content "$prefix.spdx.json"
    Assert-Rejected $restore 'Checksum mismatch'
    'Release recovery tests passed.'
}
finally {
    Pop-Location
    $env:GITHUB_OUTPUT = $previousOutput
}
