# The Notepad — native Windows app

This folder contains the working Windows implementation of The Notepad. The
current build is an alpha for contributor and hands-on QA, not a signed public
release.

## Run from source

From the repository root with the .NET 10 SDK installed:

```powershell
dotnet restore .\TheNotepad.sln
dotnet run --project .\native\src\App\TheNotepad.Desktop.csproj
```

After a Release build, the SDK output is under
`native\src\App\bin\Release\`. Keep all files in that output directory
together when running the application.

The app stores local state under `%LOCALAPPDATA%\TheNotepad`. Recovery and
recent-file metadata are local to the Windows user. There is no account,
telemetry service, cloud dependency, or background updater.

## Everyday controls

- `Ctrl+N` creates a regular note; `Ctrl+Shift+N` creates a desktop sticky.
- `Ctrl+O` opens one or more text files; `Ctrl+S` saves and `Ctrl+Shift+S`
  opens Save As.
- `Ctrl+W` closes the current tab; `Ctrl+Shift+T` reopens the most recently
  closed tab; `Ctrl+Tab` and `Ctrl+Shift+Tab` move between tabs.
- `Ctrl+F`, `Ctrl+H`, and `Ctrl+G` open find, replace, and go-to-line actions.
- `Ctrl+B` collapses or expands the navigator; `F6` moves keyboard focus among
  the main regions.
- `Ctrl+P` prints. Standard undo/redo and zoom shortcuts work in the editor.
- **Notes** contains regular notes only. **Stickies** contains sticky notes,
  including ones temporarily hidden from the desktop.
- Edit a sticky or its full-editor tab and the other surface updates from the
  same note model. Double-click the sticky header to return to the editor.
- Closing a sticky hides its desktop view; deleting it is a separate action.
- Closing the editor keeps the app available from its notification-area icon
  when that icon is available. Use **Exit** there to end the app.
- The app menu can show/hide all stickies, reset their layout, and opt the
  current user in or out of **Start with Windows**.

## Build and test

The authoritative solution uses SDK-style projects targeting .NET 10:

```powershell
dotnet restore .\TheNotepad.sln
dotnet build .\TheNotepad.sln -c Release --no-restore
dotnet run --project .\native\tests\TheNotepad.Tests.csproj -c Release --no-build
```

For an additional package-free compatibility check on Windows:

```powershell
.\native\build.ps1
```

That script uses the inbox .NET Framework C# compiler and WPF assemblies,
produces `native\artifacts\bin\TheNotepad.exe`, and runs the same console test
suite. CI runs the SDK build/tests and this compatibility path separately.

The automated suite covers session migration and recovery, note/sticky
categories, off-screen sticky placement, encoding and BOM round trips, line
ending preservation, atomic-save failure behavior, external-change detection,
and recent-file persistence.

## Architecture

- `src\Core` owns the UI-independent note/file model, encoding and line-ending
  handling, atomic writes, recent files, recovery, and placement correction.
- `src\App` owns the WPF editor shell, tabs, desktop sticky windows,
  single-instance activation, notification-area lifecycle, and startup option.
- `tests` is a dependency-free console test harness shared by both build paths.
- `packaging` contains portable and unsigned-MSIX source templates; release
  scripts live in the repository-level `scripts` folder.

WPF on .NET 10 is the current implementation baseline. Windows App SDK
integration remains an option for specific platform capabilities, but a shell
rewrite is not a prerequisite for hardening the document and sticky workflows.

## Package locally

See [`packaging/README.md`](packaging/README.md) for portable ZIP, checksum,
release-manifest, unsigned MSIX staging, and verification commands. These tools
do not publish, sign, create certificates, or modify the Windows trust store.

## Release boundary

The source and automated checks are not a release certificate. Before a public
build, the project still needs a protected signing identity, final MSIX/Store
identity, clean-machine install/uninstall testing, installed-artifact QA, and
recorded keyboard, Narrator, contrast, 200% scaling, IME, bidirectional-text,
large-file, crash-recovery, and multi-monitor results.

## License

Mozilla Public License 2.0. See the authoritative repository
[`LICENSE`](../LICENSE).
