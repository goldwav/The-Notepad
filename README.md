<h1 align="center">The Notepad</h1>

<p align="center">
  <strong>A dependable Windows text editor with tabs, recovery, and desktop stickies.</strong>
</p>

<p align="center">
  <a href="https://github.com/goldwav/The-Notepad/actions/workflows/windows-ci.yml">
    <img src="https://github.com/goldwav/The-Notepad/actions/workflows/windows-ci.yml/badge.svg?branch=main" alt="Windows CI">
  </a>
  <img src="https://img.shields.io/badge/platform-Windows-0078D4?logo=windows11&logoColor=white" alt="Windows">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white" alt=".NET 10">
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/license-MPL--2.0-blue" alt="MPL 2.0 license">
  </a>
</p>

![The Notepad showing its Stickies navigator and tabbed full editor](docs/media/the-notepad-overview.png)

The Notepad keeps plain-text editing direct while adding the safeguards and
organization expected from a modern desktop application. Open ordinary text
files, work across tabs, recover unsaved notes, and keep selected notes visible
as independent desktop stickies.

A sticky window and its full-editor tab share the same note model. Changes stay
synchronized, and double-clicking the sticky header returns that note to the
editor without creating a copy.

The optional AI assistant can work with a selection or the full note using
your own OpenAI, Anthropic, or OpenRouter API key. It always previews proposed
edits and waits for you to approve a replacement.

## Highlights

- **Plain-text fidelity** — opens and preserves UTF-8, UTF-8 BOM, UTF-16 LE/BE,
  and CRLF/LF/CR line endings.
- **Safer file editing** — atomic writes, visible dirty state, and external-file
  change detection reduce accidental data loss.
- **Automatic recovery** — open and unsaved work is restored locally, with
  corrupt-state fallback rather than a blocked startup.
- **Desktop stickies** — move, resize, pin, hide, restore, and reopen stickies
  in the full editor.
- **Native Windows behavior** — single-instance activation, notification-area
  controls, close-to-tray behavior, printing, and optional per-user startup.
- **Optional AI, under your control** — selection-aware rewriting, task
  prioritization, code improvement, and quality checks with bring-your-own-key
  providers and explicit preview/apply controls.
- **Local by default** — no account, ads, analytics, telemetry, or required
  cloud service; normal editing makes no network requests.

## Sticky to editor

![A desktop sticky being reopened in the full editor](docs/media/sticky-to-editor.gif)

Create a sticky with `Ctrl+Shift+N`. Edit it from either surface, then
double-click its header to continue in the full editor. Regular notes and
stickies remain separated in their respective navigator views.

## Try it

> [!IMPORTANT]
> The Notepad is currently an alpha engineering preview. No signed, versioned
> release download is offered yet. Existing package outputs are unsigned; code signing,
> clean-machine lifecycle testing, accessibility review, and broader release
> certification remain open gates.

To run the current application from source, use Windows with the .NET 10 SDK:

```powershell
git clone https://github.com/goldwav/The-Notepad.git
cd The-Notepad
dotnet restore .\TheNotepad.sln --configfile .\NuGet.Config
dotnet run --project .\native\src\App\TheNotepad.Desktop.csproj
```

Useful shortcuts:

| Action | Shortcut |
|---|---|
| New regular note | `Ctrl+N` |
| New desktop sticky | `Ctrl+Shift+N` |
| Open text files | `Ctrl+O` |
| Save / Save As | `Ctrl+S` / `Ctrl+Shift+S` |
| Reopen closed tab | `Ctrl+Shift+T` |
| Find / Replace / Go to line | `Ctrl+F` / `Ctrl+H` / `Ctrl+G` |
| Move between major UI regions | `F6` |
| Open AI assistant | `Ctrl+Shift+A` |

## Engineering highlights

| Area | Implementation |
|---|---|
| Document engine | UI-independent model for text decoding, line-ending preservation, fingerprints, and safe writes |
| Recovery | Local session snapshots for open tabs, unsaved content, sticky state, and window placement |
| Shared note model | Editor tabs and sticky windows observe the same document state |
| Desktop lifecycle | Single-instance handoff, tray lifecycle, startup registration, and visible-monitor placement recovery |
| AI boundary | Fixed HTTPS provider contracts, protected local credentials, explicit send, stale-text checks, and preview-before-replace |
| Verification | 49 document, recovery, provider-contract, privacy, cancellation, and stale-edit tests pass through the local compatibility path; the same suite is wired into .NET 10 CI |
| Release integrity | Portable packaging creates a ZIP, SHA-256 checksums, and a machine-verifiable release manifest |

## Architecture

The application separates document safety from Windows presentation so the
most important behavior can be tested without constructing the WPF interface.

| Component | Responsibility |
|---|---|
| [`native/src/Core`](native/src/Core) | Documents, recovery, provider contracts, prompt boundaries, protected-settings persistence, and safe writes |
| [`native/src/App`](native/src/App) | WPF editor shell, sticky windows, AI settings/drawer, Windows credential protection, tray behavior, and activation |
| [`native/tests`](native/tests) | Dependency-free document and recovery test harness |
| [`native/benchmarks`](native/benchmarks) | Isolated 1 MiB, 10 MiB, and 100 MiB file-open measurements |
| [`scripts`](scripts) | Portable/MSIX staging and release-integrity verification |

The rationale for WPF on .NET 10, including its tradeoffs and the criteria for
reconsidering WinUI 3, is recorded in
[ADR 0001](docs/adr/0001-modern-wpf-for-v0.1.md).

## Current evidence and release boundary

| Surface | Verified now | Still pending |
|---|---|---|
| Build and tests | Windows CI is configured for both build paths; the current compatibility build passes 49 document, recovery, provider-contract, privacy, cancellation, and stale-edit tests locally | Current-source .NET 10/public CI rerun, broader App/UI automation, and coverage reporting |
| Packaged workflows | Notes/Stickies separation, sticky-to-editor reopening, Save As, tray lifecycle, and single-instance reopening were manually smoke-tested in packaged builds | Full editor, multi-monitor, DPI, IME, and failure-injection matrix |
| Artifact integrity | Portable ZIP, manifest, checksum generation, and independent verification are implemented | Signed executable, final installer identity, and durable public release |
| Privacy | Normal editing remains offline; AI sends note text only after explicit Send, and API keys are protected for the Windows user | Provider-side retention/billing review and recorded runtime network-capture evidence |
| Accessibility | Keyboard shortcuts and region navigation are implemented | Narrator, high contrast, focus, and 200% scaling certification |

The complete, deliberately candid gate list is in
[`docs/release-checklist.md`](docs/release-checklist.md). Performance methodology
and its limits are documented in
[`docs/performance-benchmarks.md`](docs/performance-benchmarks.md).

## Build and verify

```powershell
dotnet restore .\TheNotepad.sln --configfile .\NuGet.Config
dotnet build .\TheNotepad.sln --configuration Release --no-restore
dotnet run --project .\native\tests\TheNotepad.Tests.csproj `
  --configuration Release --no-build --no-restore
.\native\build.ps1
```

CI runs the SDK and package-free compatibility paths separately. Packaging and
verification commands are documented in
[`native/packaging/README.md`](native/packaging/README.md).

## Contributing

The project is free and open source. Start with
[`CONTRIBUTING.md`](CONTRIBUTING.md), review the longer direction in
[`PRODUCT_PLAN.md`](PRODUCT_PLAN.md), and use the repository issue forms for
bugs or feature proposals.

Security reports should follow [`SECURITY.md`](SECURITY.md).

## License

The Notepad is available under the
[Mozilla Public License 2.0](LICENSE).
