[CmdletBinding()]
param(
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$')]
    [string] $PackageVersion = '0.1.0.0',

    [ValidatePattern('^[A-Za-z0-9.-]{3,50}$')]
    [string] $IdentityName = 'TheNotepad.OpenSource.Unsigned',

    [string] $Publisher = 'CN=UNSIGNED-DEVELOPMENT-ONLY',

    [string] $DisplayName = 'The Notepad (Unsigned)',

    [string] $OutputRoot,

    [string] $MakeAppxPath,

    [switch] $SkipBuild,

    [switch] $StageOnly,

    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$versionParts = $PackageVersion.Split('.')
if ($versionParts.Count -ne 4) {
    throw 'MSIX package versions must contain four numeric components.'
}
foreach ($versionPart in $versionParts) {
    $number = [int] $versionPart
    if ($number -lt 0 -or $number -gt 65535) {
        throw "MSIX package version components must be between 0 and 65535: $PackageVersion"
    }
}
if ([string]::IsNullOrWhiteSpace($Publisher)) {
    throw 'Publisher must not be empty.'
}
if ([string]::IsNullOrWhiteSpace($DisplayName)) {
    throw 'DisplayName must not be empty.'
}

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$nativeRoot = Join-Path $repositoryRoot 'native'
$binRoot = Join-Path $nativeRoot 'artifacts\bin'
$templatePath = Join-Path $nativeRoot 'packaging\msix\AppxManifest.template.xml'
$appIconPng = Join-Path $nativeRoot 'assets\app-icon.png'

if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $nativeRoot 'artifacts\msix'
}

$OutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)
$packageDirectory = [System.IO.Path]::GetFullPath(
    (Join-Path $OutputRoot $PackageVersion))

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

Assert-ChildPath -Parent $OutputRoot -Child $packageDirectory
if (Test-Path -LiteralPath $packageDirectory) {
    if (-not $Force) {
        throw "MSIX output already exists. Choose another version or pass -Force: $packageDirectory"
    }

    Assert-ChildPath -Parent $OutputRoot -Child $packageDirectory
    Remove-Item -LiteralPath $packageDirectory -Recurse -Force
}

if (-not $SkipBuild) {
    & (Join-Path $nativeRoot 'build.ps1')
    if ($LASTEXITCODE -ne 0) {
        throw "Native build failed with exit code $LASTEXITCODE."
    }
}

$appPath = Join-Path $binRoot 'TheNotepad.exe'
$corePath = Join-Path $binRoot 'TheNotepad.Core.dll'
foreach ($requiredFile in @($appPath, $corePath, $templatePath, $appIconPng)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Required MSIX input is missing: $requiredFile"
    }
}

New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null
$stageDirectory = Join-Path $packageDirectory 'staging'
$assetDirectory = Join-Path $stageDirectory 'Assets'
New-Item -ItemType Directory -Path $assetDirectory -Force | Out-Null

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

[xml] $manifest = Get-Content -LiteralPath $templatePath -Raw
$namespaceManager = New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
$namespaceManager.AddNamespace(
    'f',
    'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
$namespaceManager.AddNamespace(
    'uap',
    'http://schemas.microsoft.com/appx/manifest/uap/windows10')

$identityNode = $manifest.SelectSingleNode(
    '/f:Package/f:Identity',
    $namespaceManager)
$identityNode.SetAttribute('Name', $IdentityName)
$identityNode.SetAttribute('Publisher', $Publisher)
$identityNode.SetAttribute('Version', $PackageVersion)

$displayNameNode = $manifest.SelectSingleNode(
    '/f:Package/f:Properties/f:DisplayName',
    $namespaceManager)
$displayNameNode.InnerText = $DisplayName

$publisherDisplayNode = $manifest.SelectSingleNode(
    '/f:Package/f:Properties/f:PublisherDisplayName',
    $namespaceManager)
$publisherDisplayNode.InnerText = 'Unsigned development build'

$visualNode = $manifest.SelectSingleNode(
    '/f:Package/f:Applications/f:Application/uap:VisualElements',
    $namespaceManager)
$visualNode.SetAttribute('DisplayName', $DisplayName)

$manifestOutputPath = Join-Path $stageDirectory 'AppxManifest.xml'
$xmlSettings = New-Object System.Xml.XmlWriterSettings
$xmlSettings.Indent = $true
$xmlSettings.Encoding = New-Object System.Text.UTF8Encoding($false)
$xmlWriter = [System.Xml.XmlWriter]::Create($manifestOutputPath, $xmlSettings)
try {
    $manifest.Save($xmlWriter)
}
finally {
    $xmlWriter.Dispose()
}

Add-Type -AssemblyName System.Drawing
function New-PackageLogo {
    param(
        [Parameter(Mandatory = $true)]
        [string] $SourcePath,

        [Parameter(Mandatory = $true)]
        [string] $Path,

        [Parameter(Mandatory = $true)]
        [int] $Width,

        [Parameter(Mandatory = $true)]
        [int] $Height
    )

    $sourceImage = [System.Drawing.Image]::FromFile($SourcePath)
    $bitmap = New-Object System.Drawing.Bitmap($Width, $Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $graphics.DrawImage($sourceImage, 0, 0, $Width, $Height)
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
        $sourceImage.Dispose()
    }
}

New-PackageLogo `
    -SourcePath $appIconPng `
    -Path (Join-Path $assetDirectory 'StoreLogo.png') `
    -Width 50 `
    -Height 50
New-PackageLogo `
    -SourcePath $appIconPng `
    -Path (Join-Path $assetDirectory 'Square44x44Logo.png') `
    -Width 44 `
    -Height 44
New-PackageLogo `
    -SourcePath $appIconPng `
    -Path (Join-Path $assetDirectory 'Square150x150Logo.png') `
    -Width 150 `
    -Height 150
$buildMetadata = [ordered] @{
    schemaVersion = 1
    product = 'The Notepad'
    packageVersion = $PackageVersion
    identityName = $IdentityName
    publisher = $Publisher
    generatedAtUtc = [System.DateTime]::UtcNow.ToString('o')
    signed = $false
    signatureStatus = 'Unsigned'
    storeReady = $false
    ordinaryInstallationReady = $false
    developmentPlaceholderIdentity = (
        $IdentityName -eq 'TheNotepad.OpenSource.Unsigned' -or
        $Publisher -eq 'CN=UNSIGNED-DEVELOPMENT-ONLY')
    notes = @(
        'This package has not been digitally signed.',
        'Replace the development identity before Store submission.',
        'Run certification and clean-machine lifecycle tests before release.'
    )
}
$metadataPath = Join-Path $packageDirectory 'unsigned-build.json'
[System.IO.File]::WriteAllText(
    $metadataPath,
    ($buildMetadata | ConvertTo-Json -Depth 8),
    (New-Object System.Text.UTF8Encoding($false)))

if ($StageOnly) {
    Write-Host ''
    Write-Host 'Unsigned MSIX staging directory ready:'
    Write-Host $stageDirectory
    Write-Warning 'No installable package was produced. Identity and publisher are development placeholders.'

    [pscustomobject] @{
        StageDirectory = $stageDirectory
        Metadata = $metadataPath
        Signed = $false
        StoreReady = $false
    }
    return
}

if (-not [string]::IsNullOrWhiteSpace($MakeAppxPath)) {
    $MakeAppxPath = [System.IO.Path]::GetFullPath($MakeAppxPath)
}
else {
    $makeAppxCommand = Get-Command makeappx.exe -ErrorAction SilentlyContinue
    if ($null -ne $makeAppxCommand) {
        $MakeAppxPath = $makeAppxCommand.Source
    }
    else {
        $windowsKitBin = 'C:\Program Files (x86)\Windows Kits\10\bin'
        if (Test-Path -LiteralPath $windowsKitBin) {
            $MakeAppxPath = Get-ChildItem -LiteralPath $windowsKitBin -Directory |
                Sort-Object Name -Descending |
                ForEach-Object {
                    Join-Path $_.FullName 'x64\makeappx.exe'
                } |
                Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
                Select-Object -First 1
        }
    }
}

if ([string]::IsNullOrWhiteSpace($MakeAppxPath) -or
    -not (Test-Path -LiteralPath $MakeAppxPath -PathType Leaf)) {
    throw "Windows SDK MakeAppx.exe was not found. Staging remains at '$stageDirectory'. Install a Windows 10/11 SDK or rerun with -StageOnly."
}

$msixFileName = "TheNotepad-$PackageVersion-unsigned.msix"
$msixPath = Join-Path $packageDirectory $msixFileName
& $MakeAppxPath pack /d $stageDirectory /p $msixPath /o
if ($LASTEXITCODE -ne 0) {
    throw "MakeAppx failed with exit code $LASTEXITCODE."
}

$msixHash = (Get-FileHash -LiteralPath $msixPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText(
    ($msixPath + '.sha256'),
    "$msixHash  $msixFileName`n",
    (New-Object System.Text.UTF8Encoding($false)))

Write-Host ''
Write-Host 'Unsigned MSIX development artifact ready:'
Write-Host $msixPath
Write-Warning 'This package is not signed, not Store-ready, and not approved for public distribution.'

[pscustomobject] @{
    Msix = $msixPath
    Sha256 = $msixHash
    Metadata = $metadataPath
    Signed = $false
    StoreReady = $false
}
