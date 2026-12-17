$ErrorActionPreference = 'Stop'
$taskDirectory = Join-Path ([IO.Path]::GetTempPath()) ("gkc-benchmark-policy-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $taskDirectory | Out-Null
$validator = Join-Path $PSScriptRoot 'Validate-BenchmarkResults.ps1'
$policyPath = Join-Path $PSScriptRoot '../../GlobalKeyboardCapture.Maui.Benchmarks/benchmark-policy.json'
$policy = Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json
$report = @{
    HostEnvironmentInfo = @{ OsVersion = 'test-os'; ProcessorName = 'test-cpu'; RuntimeVersion = 'test-runtime'; Architecture = 'X64' }
    Benchmarks = @($policy.requiredBenchmarks | ForEach-Object {
        $type, $method, $parameters = $_ -split '[.()]'
        @{ Type = $type; Method = $method; Parameters = [string]($parameters -join '').Trim(); Statistics = @{ Mean = 100 }; Memory = @{ BytesAllocatedPerOperation = 32 } }
    })
}
$reportPath = Join-Path $taskDirectory 'policy-report-full-compressed.json'
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath
& $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath
$baselinePath = Join-Path $taskDirectory 'validated-baseline.json'
$savedBaseline = Get-Content -LiteralPath $baselinePath -Raw
& $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath -BaselinePath $baselinePath -RequireBaseline

function Assert-PolicyRejects([scriptblock]$action, [string]$message) {
    $rejected = $false
    try { & $action } catch { $rejected = $true }
    if (-not $rejected) { throw $message }
}

$report.Benchmarks[0].Statistics.Mean = 200
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath
Assert-PolicyRejects { & $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath -BaselinePath $baselinePath } 'Time regression was accepted.'
$report.Benchmarks[0].Statistics.Mean = 100
$report.Benchmarks[0].Memory.BytesAllocatedPerOperation = 128
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath
Assert-PolicyRejects { & $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath -BaselinePath $baselinePath } 'Allocation regression was accepted.'
$report.Benchmarks[0].Memory.BytesAllocatedPerOperation = 32
$report.Benchmarks[-4].Statistics.Mean = 150
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath
Assert-PolicyRejects { & $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath -BaselinePath $baselinePath } 'First scale was overwritten.'
$report.Benchmarks[-4].Statistics.Mean = 100
$report.Benchmarks += $report.Benchmarks[-1]
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath
Assert-PolicyRejects { & $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath } 'Duplicate was accepted.'
$report.Benchmarks = $report.Benchmarks[0..($report.Benchmarks.Count - 2)]
$savedBaseline | Set-Content -LiteralPath $baselinePath
$report.HostEnvironmentInfo.ProcessorName = 'different-cpu'
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath
Assert-PolicyRejects { & $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath -BaselinePath $baselinePath } 'Environment change was accepted.'
Assert-PolicyRejects { & $validator -ArtifactsPath $taskDirectory -PolicyPath $policyPath -RequireBaseline } 'Missing required baseline was accepted.'
Write-Output "PASS: bootstrap, matching baseline, time/allocation rejection, environment mismatch and required baseline. Evidence: $taskDirectory"
