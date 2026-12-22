param(
    [Parameter(Mandatory = $true)][string]$Database,
    [Parameter(Mandatory = $true)][uri]$BaseUrl,
    [string]$EvidenceDirectory,
    [switch]$NoBuild,
    [switch]$ProbeRed
)
$ErrorActionPreference = 'Stop'
if ($Database -notmatch '^WorkforceTrainingV3_[A-Za-z0-9_]+$') { throw 'Only WorkforceTrainingV3_ fixture databases are allowed.' }
if (-not $BaseUrl.IsLoopback -or $BaseUrl.Scheme -notin @('http', 'https')) { throw 'Only loopback API URLs are allowed.' }
$workspaceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if (-not $EvidenceDirectory) { $EvidenceDirectory = Join-Path $workspaceRoot 'output\training-v3' }
$resolvedEvidence = [IO.Path]::GetFullPath($EvidenceDirectory)
if (-not $resolvedEvidence.StartsWith($workspaceRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Evidence must remain within the workforce workspace.' }
$project = Join-Path $workspaceRoot 'verification\training\TrainingVerification.csproj'
$mode = if ($ProbeRed) { 'probe-red' } else { 'verify' }
$arguments = @('run', '--project', $project, '-c', 'Release')
if ($NoBuild) { $arguments += '--no-build' }
$arguments += @('--', $mode, '--database', $Database, '--base-url', $BaseUrl.AbsoluteUri, '--output', $resolvedEvidence)
Push-Location $workspaceRoot
try {
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw "Training verification exited $LASTEXITCODE. See local evidence; no production database was used." }
} finally { Pop-Location }
