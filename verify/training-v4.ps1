param(
    [Parameter(Mandatory = $true)][string]$Database,
    [Parameter(Mandatory = $true)][uri]$BaseUrl,
    [string]$EvidenceDirectory,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
if ($Database -notmatch '^WorkforceTrainingV4_[A-Za-z0-9_]+$') { throw 'Only WorkforceTrainingV4_ fixture databases are allowed.' }
if (-not $BaseUrl.IsLoopback -or $BaseUrl.Scheme -notin @('http', 'https')) { throw 'Only loopback API URLs are allowed.' }
$workspaceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if (-not $EvidenceDirectory) { $EvidenceDirectory = Join-Path $workspaceRoot 'output\training-v4' }
$resolvedEvidence = [IO.Path]::GetFullPath($EvidenceDirectory)
if (-not $resolvedEvidence.StartsWith($workspaceRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Evidence must stay within workforce workspace.' }
$project = Join-Path $workspaceRoot 'verification\training-v4\TrainingVerificationV4.csproj'
$arguments = @('run', '--project', $project, '-c', 'Release')
if ($NoBuild) { $arguments += '--no-build' }
$arguments += @('--', 'verify', '--database', $Database, '--base-url', $BaseUrl.AbsoluteUri, '--output', $resolvedEvidence)
Push-Location $workspaceRoot
try {
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw "V4 verification failed ($LASTEXITCODE). See isolated fixture evidence." }
} finally { Pop-Location }
