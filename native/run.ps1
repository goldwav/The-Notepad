$ErrorActionPreference = 'Stop'

$nativeRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
& (Join-Path $nativeRoot 'build.ps1')

$appPath = Join-Path $nativeRoot 'artifacts\bin\TheNotepad.exe'
Start-Process -FilePath $appPath
