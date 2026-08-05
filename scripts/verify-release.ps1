[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $ReleaseDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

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
$schemaVersion = [int] $manifest.schemaVersion
if (@(1, 2) -notcontains $schemaVersion) {
    throw "Unsupported release manifest schema: $($manifest.schemaVersion)"
}
if ($manifest.product -ne 'The Notepad') {
    throw "Unexpected product in release manifest: $($manifest.product)"
}
if ($manifest.security.checksumAlgorithm -ne 'SHA-256') {
    throw "Unsupported checksum algorithm: $($manifest.security.checksumAlgorithm)"
}

$artifacts = @($manifest.artifacts)
if ($artifacts.Count -eq 0) {
    throw 'Release manifest must declare at least one artifact.'
}
if ($schemaVersion -eq 2 -and $artifacts.Count -ne 1) {
    throw 'Schema v2 releases must declare exactly one portable artifact.'
}


$verifiedArtifacts = New-Object System.Collections.Generic.List[string]
foreach ($artifact in $artifacts) {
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

    if ([string] $artifact.type -ne 'portable-zip') {
        throw "Unsupported artifact type: $($artifact.type)"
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
            if ($schemaVersion -eq 2) {
                $requiredEntries += @(
                    'TheNotepad.exe.config',
                    'PRIVACY.md',
                    'SECURITY.md'
                )
            }
            foreach ($requiredEntry in $requiredEntries) {
                if ($entryNames -notcontains $requiredEntry) {
                    throw "Portable ZIP is missing '$requiredEntry': $fileName"
                }
            }

            if ($schemaVersion -eq 2) {
                $declaredContents = @($manifest.packageContents)
                if ($declaredContents.Count -eq 0) {
                    throw 'Schema v2 must declare every portable ZIP entry.'
                }

                $declaredByName = @{}
                foreach ($declaredContent in $declaredContents) {
                    $declaredName = [string] $declaredContent.fileName
                    if ([string]::IsNullOrWhiteSpace($declaredName) -or
                        [System.IO.Path]::GetFileName($declaredName) -ne $declaredName) {
                        throw "Invalid package-content name: $declaredName"
                    }
                    if ($declaredByName.ContainsKey($declaredName)) {
                        throw "Duplicate package-content declaration: $declaredName"
                    }
                    if ([long] $declaredContent.bytes -lt 0 -or
                        [string] $declaredContent.sha256 -notmatch '^[A-Fa-f0-9]{64}$') {
                        throw "Invalid package-content metadata: $declaredName"
                    }
                    $declaredByName[$declaredName] = $declaredContent
                }

                if ($entryNames.Count -ne $declaredByName.Count) {
                    throw 'Portable ZIP entry count does not match the schema-v2 manifest.'
                }

                $seenEntries = @{}
                foreach ($entry in $archive.Entries) {
                    $entryName = $entry.FullName.Replace('\', '/')
                    if ($seenEntries.ContainsKey($entryName)) {
                        throw "Portable ZIP contains a duplicate entry: $entryName"
                    }
                    $seenEntries[$entryName] = $true
                    if (-not $declaredByName.ContainsKey($entryName)) {
                        throw "Portable ZIP contains an undeclared entry: $entryName"
                    }

                    $declaredContent = $declaredByName[$entryName]
                    if ($entry.Length -ne [long] $declaredContent.bytes) {
                        throw "Portable ZIP entry size mismatch: $entryName"
                    }

                    $entryStream = $entry.Open()
                    $sha256 = [System.Security.Cryptography.SHA256]::Create()
                    try {
                        $entryHashBytes = $sha256.ComputeHash($entryStream)
                    }
                    finally {
                        $entryStream.Dispose()
                        $sha256.Dispose()
                    }
                    $entryHash = ([System.BitConverter]::ToString($entryHashBytes)).
                        Replace('-', '').ToLowerInvariant()
                    if ($entryHash -ne ([string] $declaredContent.sha256).ToLowerInvariant()) {
                        throw "Portable ZIP entry SHA-256 mismatch: $entryName"
                    }
                }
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
            if ($schemaVersion -eq 2) {
                $repositoryUrl = [string] $manifest.source.repositoryUrl
                $sourceCommit = [string] $manifest.source.commit
                if ([string]::IsNullOrWhiteSpace($repositoryUrl)) {
                    throw 'Schema v2 source repository URL is missing.'
                }
                $expectedSourceUrl = $repositoryUrl
                if (-not [string]::IsNullOrWhiteSpace($sourceCommit)) {
                    $expectedSourceUrl = "$repositoryUrl/tree/$sourceCommit"
                }
                if ([string] $releaseInfo.sourceRepository -ne $repositoryUrl -or
                    [string] $releaseInfo.sourceRevision -ne $sourceCommit -or
                    [string] $releaseInfo.sourceUrl -ne $expectedSourceUrl) {
                    throw 'Portable release-info source provenance does not match the manifest.'
                }

                $readmeEntry = $archive.GetEntry('README.txt')
                $readmeReader = New-Object System.IO.StreamReader($readmeEntry.Open())
                try {
                    $packagedReadme = $readmeReader.ReadToEnd()
                }
                finally {
                    $readmeReader.Dispose()
                }
                if ($packagedReadme.IndexOf($expectedSourceUrl, [System.StringComparison]::Ordinal) -lt 0) {
                    throw 'Portable README does not identify the corresponding source code.'
                }
            }
        }
        finally {
            $archive.Dispose()
        }
    }

    $verifiedArtifacts.Add($fileName)
}

$checksumFileName = [string] $manifest.checksumFile
if ([string]::IsNullOrWhiteSpace($checksumFileName) -or
    $checksumFileName -eq '.' -or $checksumFileName -eq '..' -or
    [System.IO.Path]::GetFileName($checksumFileName) -ne $checksumFileName) {
    throw "Invalid checksum filename: $checksumFileName"
}
$checksumPath = [System.IO.Path]::GetFullPath((Join-Path $ReleaseDirectory $checksumFileName))
$releasePrefix = $ReleaseDirectory.TrimEnd(
    [System.IO.Path]::DirectorySeparatorChar,
    [System.IO.Path]::AltDirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
if (-not $checksumPath.StartsWith($releasePrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Checksum file must remain inside the release directory: $checksumFileName"
}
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
