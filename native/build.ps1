$ErrorActionPreference = 'Stop'

$nativeRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceRoot = Join-Path $nativeRoot 'src'
$artifactRoot = Join-Path $nativeRoot 'artifacts'
$binRoot = Join-Path $artifactRoot 'bin'
$coreOutput = Join-Path $binRoot 'TheNotepad.Core.dll'
$appOutput = Join-Path $binRoot 'TheNotepad.exe'
$testOutput = Join-Path $binRoot 'TheNotepad.Tests.exe'
$appManifest = Join-Path $nativeRoot 'app.manifest'
$appIcon = Join-Path $nativeRoot 'assets\app-icon.ico'
$appConfig = Join-Path $nativeRoot 'app.config'

New-Item -ItemType Directory -Path $binRoot -Force | Out-Null
if (-not (Test-Path -LiteralPath $appIcon -PathType Leaf)) {
    throw "Application icon is missing: $appIcon"
}
if (-not (Test-Path -LiteralPath $appConfig -PathType Leaf)) {
    throw "Application runtime configuration is missing: $appConfig"
}

$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$presentationFramework = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll'
$windowsBase = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'
$presentationCore = 'C:\Windows\Microsoft.NET\assembly\GAC_64\PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll'

$commonReferences = @(
    ('/reference:' + (Join-Path $framework 'System.dll')),
    ('/reference:' + (Join-Path $framework 'System.Core.dll')),
    ('/reference:' + (Join-Path $framework 'System.Net.Http.dll')),
    ('/reference:' + (Join-Path $framework 'System.Runtime.Serialization.dll'))
)

$wpfReferences = $commonReferences + @(
    ('/reference:' + (Join-Path $framework 'System.Xaml.dll')),
    ('/reference:' + $presentationFramework),
    ('/reference:' + $windowsBase),
    ('/reference:' + $presentationCore)
)

function Invoke-Compiler {
    param(
        [Parameter(Mandatory = $true)]
        [string[]] $Arguments
    )

    & $compiler $Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE."
    }
}

$coreSources = Get-ChildItem -LiteralPath (Join-Path $sourceRoot 'Core') -Filter '*.cs' |
    ForEach-Object { $_.FullName }
Invoke-Compiler (@(
    '/nologo',
    '/target:library',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/warn:4',
    ('/out:' + $coreOutput)
) + $commonReferences + $coreSources)

$appSources = Get-ChildItem -LiteralPath (Join-Path $sourceRoot 'App') -Filter '*.cs' |
    ForEach-Object { $_.FullName }
Invoke-Compiler (@(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/warn:4',
    ('/out:' + $appOutput),
    ('/win32manifest:' + $appManifest),
    ('/win32icon:' + $appIcon),
    ('/reference:' + $coreOutput)
) + $wpfReferences + $appSources)

Copy-Item -LiteralPath $appConfig -Destination ($appOutput + '.config') -Force

$testSources = Get-ChildItem -LiteralPath (Join-Path $nativeRoot 'tests') -Filter '*.cs' |
    ForEach-Object { $_.FullName }
Invoke-Compiler (@(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/warn:4',
    ('/out:' + $testOutput),
    ('/reference:' + $coreOutput)
) + $commonReferences + $testSources)

& $testOutput
if ($LASTEXITCODE -ne 0) {
    throw "Tests failed with exit code $LASTEXITCODE."
}

Write-Host ''
Write-Host 'Native build ready:'
Write-Host $appOutput
