param(
    [string]$ArtifactsPath = "BenchmarkDotNet.Artifacts/results",
    [string]$PolicyPath = "GlobalKeyboardCapture.Maui.Benchmarks/benchmark-policy.json",
    [string]$BaselinePath,
    [switch]$RequireBaseline
)

$ErrorActionPreference = "Stop"

$policy = Get-Content -LiteralPath $PolicyPath -Raw | ConvertFrom-Json
$reports = Get-ChildItem -LiteralPath $ArtifactsPath -Filter "*-report-full-compressed.json"
if ($reports.Count -eq 0) {
    throw "No BenchmarkDotNet JSON reports were found in $ArtifactsPath."
}

$results = @{}
$hostSignature = $null
foreach ($report in $reports) {
    $document = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json
    $signature = $document.HostEnvironmentInfo | Select-Object OsVersion, ProcessorName, RuntimeVersion, Architecture, DotNetCliVersion, BenchmarkDotNetVersion | ConvertTo-Json -Compress
    if ($hostSignature -and $signature -cne $hostSignature) { throw 'Mixed benchmark environments.' }
    $hostSignature = $signature
    foreach ($benchmark in $document.Benchmarks) {
        $key = "$($benchmark.Type).$($benchmark.Method)"
        if ($benchmark.Parameters) { $key += "($($benchmark.Parameters))" }
        if ($results.ContainsKey($key)) { throw "Duplicate benchmark case '$key'." }
        if ($null -eq $benchmark.Memory.BytesAllocatedPerOperation -or
            ![double]::IsFinite([double]$benchmark.Memory.BytesAllocatedPerOperation) -or
            $benchmark.Memory.BytesAllocatedPerOperation -lt 0 -or
            ![double]::IsFinite([double]$benchmark.Statistics.Mean) -or $benchmark.Statistics.Mean -le 0) {
            throw "Invalid benchmark measurements for '$key'."
        }
        $results[$key] = [pscustomobject]@{
            MeanNanoseconds = [double]$benchmark.Statistics.Mean
            AllocatedBytes = [double]$benchmark.Memory.BytesAllocatedPerOperation
        }
    }
}

foreach ($required in $policy.requiredBenchmarks) {
    if (!$results.ContainsKey($required)) { throw "Required benchmark '$required' is missing." }
}

if ($RequireBaseline -and [string]::IsNullOrWhiteSpace($BaselinePath)) {
    throw 'A reviewed historical baseline is required.'
}
if (-not [string]::IsNullOrWhiteSpace($BaselinePath)) {
    $baseline = Get-Content -LiteralPath $BaselinePath -Raw | ConvertFrom-Json
    if ($baseline.SchemaVersion -ne $policy.schemaVersion) { throw 'Benchmark contract changed.' }
    if ($baseline.HostSignature -ne $hostSignature) {
        throw 'Benchmark environment changed. Review CPU, OS and runtime before accepting a new baseline.'
    }
    foreach ($required in $policy.requiredBenchmarks) {
        $previous = $baseline.Results.$required
        if ($null -eq $previous -or $previous.MeanNanoseconds -le 0) {
            throw "Historical baseline is missing '$required'."
        }
        $current = $results[$required]
        $limit = $previous.MeanNanoseconds * (1 + $policy.regressionThresholdPercent / 100)
        if ($current.MeanNanoseconds -gt $limit) {
            throw "Time regression in '$required': $($current.MeanNanoseconds) ns exceeds $limit ns."
        }
        if ($current.AllocatedBytes -gt $previous.AllocatedBytes + $policy.allocationRegressionBytesPerOperation) {
            throw "Allocation regression in '$required'."
        }
    }
} else {
    Write-Warning 'Bootstrap run: no historical performance comparison was performed.'
}
$disabledAllocation = $results["DispatchBenchmarks.MetricsDisabled"].AllocatedBytes
$enabledAllocation = $results["DispatchBenchmarks.MetricsEnabled"].AllocatedBytes
$additionalAllocation = $enabledAllocation - $disabledAllocation
if ($additionalAllocation -gt $policy.allocationRegressionBytesPerOperation) {
    throw "Metrics add $additionalAllocation B/op; the policy allows at most $($policy.allocationRegressionBytesPerOperation) B/op."
}

[ordered]@{
    SchemaVersion = $policy.schemaVersion
    Commit = $env:GITHUB_SHA
    Run = $env:GITHUB_RUN_ID
    HostSignature = $hostSignature
    Results = [ordered]@{} + $results
} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $ArtifactsPath 'validated-baseline.json') -Encoding utf8

$summary = @(
    "Benchmark baseline: $($policy.baselineVersion)",
    "Required benchmarks: $($policy.requiredBenchmarks.Count)",
    "Metrics-disabled allocation: $disabledAllocation B/op",
    "Metrics-enabled allocation: $enabledAllocation B/op",
    "Additional metrics allocation: $additionalAllocation B/op",
    "Historical time-regression investigation threshold: $($policy.regressionThresholdPercent)%"
) -join [Environment]::NewLine

Write-Output $summary
if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_STEP_SUMMARY)) {
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value "## Benchmark policy"
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value '```text'
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $summary
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value '```'
}
