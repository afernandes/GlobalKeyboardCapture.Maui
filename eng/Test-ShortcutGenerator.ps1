$ErrorActionPreference = 'Stop'
$directory = [IO.Directory]::CreateTempSubdirectory('gkc-generator-').FullName
$project = Join-Path $directory 'Invalid.csproj'
$generator = (Resolve-Path "$PSScriptRoot/../GlobalKeyboardCapture.Generators/GlobalKeyboardCapture.Generators.csproj").Path
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$generator" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
"@ | Set-Content $project
@"
using GlobalKeyboardCapture.Maui.Generated;
public partial class Invalid
{
    [KeyboardShortcut("Ctrl+Enter")] private void First() { }
    [KeyboardShortcut("Return+Control")] private void Second() { }
    [KeyboardShortcut("Ctrl+F25")] private void Third() { }
    [KeyboardShortcut("B")] private int Fourth() => 1;
}
"@ | Set-Content (Join-Path $directory 'Invalid.cs')
$log = dotnet build $project -c Release
if (!$LASTEXITCODE) { throw 'Generator accepted invalid declarations.' }
foreach ($code in 'GKC001', 'GKC002', 'GKC003') {
    if (!($log -match $code)) { throw "Expected $code. $log" }
}
$global:LASTEXITCODE = 0
'Generator diagnostics passed.'
