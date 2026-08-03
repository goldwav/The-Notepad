# Contributing to The Notepad

Thank you for helping build a fast, local-first Windows editor and desktop
sticky-note replacement.

The project is still pre-release. Small, focused changes with a clear test path
are easier to review than broad rewrites.

## Before you start

- Read the [Code of Conduct](CODE_OF_CONDUCT.md).
- Search existing issues before opening a new one.
- For a large feature or architecture change, open an issue first so the scope
  can be agreed before implementation.
- Never include real recovery files, personal notes, credentials, or other
  private data in an issue, test fixture, screenshot, or commit.

## Build the native app

The current implementation targets Windows with WPF on .NET 10.

Requirements:

- Windows 10 or Windows 11;
- Windows PowerShell 5.1 or PowerShell 7;
- the .NET 10 SDK selected by `global.json`.

From the repository root:

```powershell
dotnet restore .\TheNotepad.sln
dotnet build .\TheNotepad.sln -c Release --no-restore
dotnet run --project .\native\tests\TheNotepad.Tests.csproj -c Release --no-build
```

Launch a contributor build with:

```powershell
dotnet run --project .\native\src\App\TheNotepad.Desktop.csproj
```

Also run `.\native\build.ps1` before opening a pull request. It is the
package-free inbox-compiler compatibility check used by the second CI job. The
current executables and packages are unsigned development builds.

## Make a change

1. Create a short-lived branch from the latest default branch.
2. Keep the change limited to one behavior or concern.
3. Add or update a test when changing model, recovery, migration, or placement
   behavior.
4. Run the .NET 10 build/tests and `.\native\build.ps1`.
5. Manually exercise any affected Windows interaction, especially sticky
   movement, resizing, focus, keyboard behavior, and recovery after restart.
6. Update user-facing documentation when behavior or limitations change.

Keep native C# changes compatible with the inbox compiler while the
compatibility job remains a required release check. If that policy changes,
update the build script, CI, and contributor guidance together.

## Pull requests

A pull request should explain:

- what user problem it solves;
- what changed;
- how it was verified;
- any data-loss, privacy, accessibility, or compatibility risk;
- screenshots for visible UI changes;
- remaining limitations.

Do not commit generated output from `native/artifacts`, local SDK downloads,
build output, local recovery data, internal QA captures, or editor-specific
files.

By contributing, you agree that your contribution is licensed under the
[Mozilla Public License 2.0](LICENSE).
