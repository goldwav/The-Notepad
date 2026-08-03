[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $ReleaseDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$sourceLicensePath = Join-Path $repositoryRoot 'LICENSE'
if (-not (Test-Path -LiteralPath $sourceLicensePath -PathType Leaf)) {
    throw "The authoritative repository license is missing: $sourceLicensePath"
}
$ReleaseDirectory = [System.IO.Path]::GetFullPath($ReleaseDirectory)
if (-not (Test-Path -LiteralPath $ReleaseDirectory -PathType Container)) {
    throw "Release directory was not found: $ReleaseDirectory"
}

$manifestFiles = @(
    Get-ChildItem `
        -LiteralPath $ReleaseDirectory `
        -Filter 'TheNotepad-*-release-manifest.json' `
        -File
)
if ($manifestFiles.Count -ne 1) {
    throw "Expected exactly one release manifest, found $($manifestFiles.Count)."
}

$manifestFile = $manifestFiles[0]
$manifest = Get-Content -LiteralPath $manifestFile.FullName -Raw | ConvertFrom-Json
if ($manifest.schemaVersion -ne 1) {
    throw "Unsupported release manifest schema: $($manifest.schemaVersion)"
}
if ($manifest.product -ne 'The Notepad') {
    throw "Unexpected product in release manifest: $($manifest.product)"
}
if ($manifest.security.checksumAlgorithm -ne 'SHA-256') {
    throw "Unsupported checksum algorithm: $($manifest.security.checksumAlgorithm)"
}

$verifiedArtifacts = New-Object System.Collections.Generic.List[string]
foreach ($artifact in @($manifest.artifacts)) {
    $fileName = [string] $artifact.fileName
    if ([System.IO.Path]::GetFileName($fileName) -ne $fileName) {
        throw "Artifact names must not contain a directory: $fileName"
    }

    $artifactPath = Join-Path $ReleaseDirectory $fileName
    if (-not (Test-Path -LiteralPath $artifactPath -PathType Leaf)) {
        throw "Artifact is missing: $artifactPath"
    }

    $artifactFile = Get-Item -LiteralPath $artifactPath
    if ($artifactFile.Length -ne [long] $artifact.bytes) {
        throw "Artifact size mismatch: $fileName"
    }

    $actualHash = (Get-FileHash -LiteralPath $artifactPath -Algorithm SHA256).Hash
    if ($actualHash -ne [string] $artifact.sha256) {
        throw "Artifact SHA-256 mismatch: $fileName"
    }

    if ($artifact.type -eq 'portable-zip') {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [System.IO.Compression.ZipFile]::OpenRead($artifactPath)
        try {
            $entryNames = @(
                $archive.Entries |
                    ForEach-Object { $_.FullName.Replace('\', '/') }
            )
            $requiredEntries = @(
                'TheNotepad.exe',
                'TheNotepad.Core.dll',
                'LICENSE',
                'README.txt',
                'release-info.json'
            )
            foreach ($requiredEntry in $requiredEntries) {
                if ($entryNames -notcontains $requiredEntry) {
                    throw "Portable ZIP is missing '$requiredEntry': $fileName"
                }
            }

            $licenseEntry = $archive.GetEntry('LICENSE')
            $licenseReader = New-Object System.IO.StreamReader(
                $licenseEntry.Open(),
                (New-Object System.Text.UTF8Encoding($false, $true)))
            try {
                $packagedLicense = $licenseReader.ReadToEnd()
            }
            finally {
                $licenseReader.Dispose()
            }
            $sourceLicense = [System.IO.File]::ReadAllText(
                $sourceLicensePath,
                (New-Object System.Text.UTF8Encoding($false, $true)))
            if ($packagedLicense -ne $sourceLicense) {
                throw 'Portable ZIP license does not match the repository LICENSE.'
            }

            $releaseInfoEntry = $archive.GetEntry('release-info.json')
            $reader = New-Object System.IO.StreamReader($releaseInfoEntry.Open())
            try {
                $releaseInfo = $reader.ReadToEnd() | ConvertFrom-Json
            }
            finally {
                $reader.Dispose()
            }
            if ($releaseInfo.version -ne $manifest.version) {
                throw "Portable release-info version does not match the manifest."
            }
        }
        finally {
            $archive.Dispose()
        }
    }

    $verifiedArtifacts.Add($fileName)
}

$checksumPath = Join-Path $ReleaseDirectory ([string] $manifest.checksumFile)
if (-not (Test-Path -LiteralPath $checksumPath -PathType Leaf)) {
    throw "Checksum file is missing: $checksumPath"
}

$checksumEntries = @{}
foreach ($line in Get-Content -LiteralPath $checksumPath) {
    if ([string]::IsNullOrWhiteSpace($line)) {
        continue
    }
    if ($line -notmatch '^([A-Fa-f0-9]{64})  ([^\\/]+)$') {
        throw "Malformed SHA256SUMS line: $line"
    }
    if ($checksumEntries.ContainsKey($Matches[2])) {
        throw "Duplicate SHA256SUMS entry: $($Matches[2])"
    }
    $checksumEntries[$Matches[2]] = $Matches[1]
}

$expectedChecksumFiles = @($verifiedArtifacts) + @($manifestFile.Name)
foreach ($fileName in $expectedChecksumFiles) {
    if (-not $checksumEntries.ContainsKey($fileName)) {
        throw "SHA256SUMS does not include: $fileName"
    }
    $filePath = Join-Path $ReleaseDirectory $fileName
    $actualHash = (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash
    if ($actualHash -ne $checksumEntries[$fileName]) {
        throw "SHA256SUMS mismatch: $fileName"
    }
}

if ($checksumEntries.Count -ne $expectedChecksumFiles.Count) {
    throw "SHA256SUMS contains files that are not declared by the release."
}

Write-Host "Release verified: $($manifest.version)"
Write-Host "Artifacts verified: $($verifiedArtifacts.Count)"
Write-Host "Authenticode recorded as: $($manifest.security.authenticodeStatus)"

[pscustomobject] @{
    Version = $manifest.version
    ArtifactCount = $verifiedArtifacts.Count
    Signed = [bool] $manifest.security.signed
    ReleaseDirectory = $ReleaseDirectory
}
