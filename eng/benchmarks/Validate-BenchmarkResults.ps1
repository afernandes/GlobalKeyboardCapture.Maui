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
    $hostSignature = $document.HostEnvironmentInfo | Select-Object OsVersion, ProcessorName, RuntimeVersion, Architecture | ConvertTo-Json -Compress
    foreach ($benchmark in $document.Benchmarks) {
        $results[$benchmark.Method] = [pscustomobject]@{
            MeanNanoseconds = [double]$benchmark.Statistics.Mean
            AllocatedBytes = [double]$benchmark.Memory.BytesAllocatedPerOperation
        }
    }
}

if ($RequireBaseline -and [string]::IsNullOrWhiteSpace($BaselinePath)) {
    throw 'A reviewed historical baseline is required.'
}
if (-not [string]::IsNullOrWhiteSpace($BaselinePath)) {
    $baseline = Get-Content -LiteralPath $BaselinePath -Raw | ConvertFrom-Json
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
@{ HostSignature = $hostSignature; Results = $results } | ConvertTo-Json -Depth 6 |
    Set-Content -LiteralPath (Join-Path $ArtifactsPath 'validated-baseline.json') -Encoding utf8

foreach ($required in $policy.requiredBenchmarks) {
    if (-not $results.ContainsKey($required)) {
        throw "Required benchmark '$required' is missing."
    }
    if ($results[$required].MeanNanoseconds -le 0) {
        throw "Required benchmark '$required' did not produce a positive mean."
    }
}

$disabledAllocation = $results["MetricsDisabled"].AllocatedBytes
$enabledAllocation = $results["MetricsEnabled"].AllocatedBytes
$additionalAllocation = $enabledAllocation - $disabledAllocation
if ($additionalAllocation -gt $policy.allocationRegressionBytesPerOperation) {
    throw "Metrics add $additionalAllocation B/op; the policy allows at most $($policy.allocationRegressionBytesPerOperation) B/op."
}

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
