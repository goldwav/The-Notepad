[CmdletBinding()]
param(
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?$')]
    [string] $Version = '0.1.0-alpha.1',

    [ValidateSet('development', 'alpha', 'beta', 'stable')]
    [string] $Channel = 'alpha',

    [string] $OutputRoot,

    [switch] $SkipBuild,

    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$nativeRoot = Join-Path $repositoryRoot 'native'
$binRoot = Join-Path $nativeRoot 'artifacts\bin'
$packagingRoot = Join-Path $nativeRoot 'packaging'

if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $nativeRoot 'artifacts\release'
}

$OutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)
$releaseDirectory = [System.IO.Path]::GetFullPath((Join-Path $OutputRoot $Version))

function Assert-ChildPath {
    param(
        [Parameter(Mandatory = $true)]
        [string] $Parent,

        [Parameter(Mandatory = $true)]
        [string] $Child
    )

    $parentPath = [System.IO.Path]::GetFullPath($Parent).TrimEnd(
        [System.IO.Path]::DirectorySeparatorChar,
        [System.IO.Path]::AltDirectorySeparatorChar)
    $childPath = [System.IO.Path]::GetFullPath($Child)
    $prefix = $parentPath + [System.IO.Path]::DirectorySeparatorChar

    if (-not $childPath.StartsWith(
        $prefix,
        [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to modify a path outside '$parentPath': '$childPath'."
    }
}

Assert-ChildPath -Parent $OutputRoot -Child $releaseDirectory

if (Test-Path -LiteralPath $releaseDirectory) {
    if (-not $Force) {
        throw "Release directory already exists. Choose another version or pass -Force: $releaseDirectory"
    }

    Assert-ChildPath -Parent $OutputRoot -Child $releaseDirectory
    Remove-Item -LiteralPath $releaseDirectory -Recurse -Force
}

if (-not $SkipBuild) {
    & (Join-Path $nativeRoot 'build.ps1')
    if ($LASTEXITCODE -ne 0) {
        throw "Native build failed with exit code $LASTEXITCODE."
    }
}

$appPath = Join-Path $binRoot 'TheNotepad.exe'
$corePath = Join-Path $binRoot 'TheNotepad.Core.dll'
foreach ($requiredFile in @($appPath, $corePath)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Required runtime file is missing: $requiredFile"
    }
}

New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
$stageDirectory = Join-Path $releaseDirectory 'portable-stage'
New-Item -ItemType Directory -Path $stageDirectory -Force | Out-Null

$runtimeExtensions = @('.exe', '.dll', '.config', '.json')
$runtimeFiles = Get-ChildItem -LiteralPath $binRoot -File |
    Where-Object {
        $_.Name -notlike 'TheNotepad.Tests*' -and
        $_.Extension -ne '.pdb' -and
        $runtimeExtensions -contains $_.Extension.ToLowerInvariant()
    }

foreach ($runtimeFile in $runtimeFiles) {
    Copy-Item -LiteralPath $runtimeFile.FullName -Destination $stageDirectory
}

Copy-Item `
    -LiteralPath (Join-Path $repositoryRoot 'LICENSE') `
    -Destination (Join-Path $stageDirectory 'LICENSE')

$signature = Get-AuthenticodeSignature -LiteralPath $appPath
$isSigned = $signature.Status -eq [System.Management.Automation.SignatureStatus]::Valid
$signatureStatus = [string] $signature.Status

$portableReadmeTemplate = Get-Content `
    -LiteralPath (Join-Path $packagingRoot 'portable\README.txt') `
    -Raw
$portableReadme = $portableReadmeTemplate.
    Replace('__VERSION__', $Version).
    Replace('__SIGNATURE_STATUS__', $signatureStatus)
[System.IO.File]::WriteAllText(
    (Join-Path $stageDirectory 'README.txt'),
    $portableReadme,
    (New-Object System.Text.UTF8Encoding($false)))

$releaseInfo = [ordered] @{
    product = 'The Notepad'
    version = $Version
    channel = $Channel
    packageType = 'portable'
    executable = 'TheNotepad.exe'
    installed = $false
    selfContained = $false
    authenticodeStatus = $signatureStatus
}
[System.IO.File]::WriteAllText(
    (Join-Path $stageDirectory 'release-info.json'),
    ($releaseInfo | ConvertTo-Json -Depth 5),
    (New-Object System.Text.UTF8Encoding($false)))

$portableFileName = "TheNotepad-$Version-win-anycpu-portable.zip"
$portablePath = Join-Path $releaseDirectory $portableFileName
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $stageDirectory,
    $portablePath,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $false)

$portableFile = Get-Item -LiteralPath $portablePath
$portableHash = (Get-FileHash -LiteralPath $portablePath -Algorithm SHA256).Hash.ToLowerInvariant()

$sourceCommit = $null
$workingTreeDirty = $null
$gitCommand = Get-Command git -ErrorAction SilentlyContinue
if ($null -ne $gitCommand -and
    (Test-Path -LiteralPath (Join-Path $repositoryRoot '.git'))) {
    $commitOutput = @(
        & $gitCommand.Source -C $repositoryRoot rev-parse --verify --quiet HEAD
    )
    if ($LASTEXITCODE -eq 0 -and $commitOutput.Count -gt 0) {
        $sourceCommit = ([string] $commitOutput[0]).Trim()
    }
    # An initialized repository can legitimately have no commit yet. In that
    # case the manifest keeps commit=null and records the working tree as dirty.
    $workingTreeStatus = & $gitCommand.Source -C $repositoryRoot status --porcelain
    if ($LASTEXITCODE -ne 0) {
        throw 'Git repository metadata exists, but working tree status could not be read.'
    }
    $workingTreeDirty = @($workingTreeStatus).Count -gt 0
}

$manifest = [ordered] @{
    schemaVersion = 1
    product = 'The Notepad'
    version = $Version
    channel = $Channel
    generatedAtUtc = [System.DateTime]::UtcNow.ToString('o')
    source = [ordered] @{
        commit = $sourceCommit
        workingTreeDirty = $workingTreeDirty
    }
    runtime = [ordered] @{
        platform = 'Windows'
        architecture = 'AnyCPU'
        framework = '.NET Framework'
        minimumFrameworkVersion = '4.8'
        minimumVersionStatus = 'provisional'
        selfContained = $false
    }
    security = [ordered] @{
        authenticodeStatus = $signatureStatus
        signed = $isSigned
        checksumAlgorithm = 'SHA-256'
    }
    artifacts = @(
        [ordered] @{
            fileName = $portableFileName
            type = 'portable-zip'
            installMode = 'extract-and-run'
            bytes = $portableFile.Length
            sha256 = $portableHash
        }
    )
    checksumFile = 'SHA256SUMS.txt'
}

$manifestFileName = "TheNotepad-$Version-release-manifest.json"
$manifestPath = Join-Path $releaseDirectory $manifestFileName
[System.IO.File]::WriteAllText(
    $manifestPath,
    ($manifest | ConvertTo-Json -Depth 10),
    (New-Object System.Text.UTF8Encoding($false)))

$manifestHash = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToLowerInvariant()
$checksumLines = @(
    "$portableHash  $portableFileName"
    "$manifestHash  $manifestFileName"
)
[System.IO.File]::WriteAllText(
    (Join-Path $releaseDirectory 'SHA256SUMS.txt'),
    (($checksumLines -join "`n") + "`n"),
    (New-Object System.Text.UTF8Encoding($false)))

Assert-ChildPath -Parent $releaseDirectory -Child $stageDirectory
Remove-Item -LiteralPath $stageDirectory -Recurse -Force

Write-Host ''
Write-Host 'Portable release ready:'
Write-Host $releaseDirectory
Write-Host "Authenticode: $signatureStatus"

[pscustomobject] @{
    ReleaseDirectory = $releaseDirectory
    PortableZip = $portablePath
    ReleaseManifest = $manifestPath
    Checksums = Join-Path $releaseDirectory 'SHA256SUMS.txt'
    AuthenticodeStatus = $signatureStatus
}
