[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Original,
    [Parameter(Mandatory)][string] $Published
)

$ErrorActionPreference = 'Stop'

function Get-PackageEntryHashes([string] $Path) {
    $hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
    try {
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            try {
                $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))
                $hashes.Add($entry.FullName, $digest)
            }
            finally { $stream.Dispose() }
        }
    }
    finally { $archive.Dispose() }
    return $hashes
}

$expected = Get-PackageEntryHashes $Original
$actual = Get-PackageEntryHashes $Published
if ($expected.Count -eq 0) { throw 'Empty package.' }
if ($Original.EndsWith('.nupkg', [StringComparison]::OrdinalIgnoreCase)) {
    if (!$actual.ContainsKey('.signature.p7s')) { throw 'Missing repository signature.' }
    dotnet nuget verify $Published --all
    if ($LASTEXITCODE -ne 0) { throw 'Invalid NuGet signature.' }
    if (!$expected.ContainsKey('.signature.p7s')) {
        [void]$actual.Remove('.signature.p7s')
    }
}
if ($actual.Count -ne $expected.Count) { throw 'Different package entry count.' }
foreach ($name in $expected.Keys) {
    if (!$actual.ContainsKey($name) -or $actual[$name] -cne $expected[$name]) {
        throw "Different package content at $name. Preserve the tag and release evidence."
    }
}
