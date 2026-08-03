# ADR 0001: Modern WPF on .NET 10 for v0.1

- Status: Accepted
- Date: 2026-07-30
- Decision owners: The Notepad maintainers

## Context

The native vertical slice is already implemented in WPF and demonstrates the
product's central interaction: a full editor and independent desktop sticky
windows sharing one local note model.

The initial build script uses the C# compiler and WPF assemblies included with
.NET Framework. That made it possible to prove the experience without a
separate developer toolchain, but it is not a sufficient long-term foundation
for packaging, accessibility work, automated releases, or outside
contributions.

WinUI 3 remains a credible future shell technology. Moving to it before the
editor, file-safety, sticky lifecycle, and accessibility contracts are stable
would add migration risk without changing the core product promise.

## Decision

The Notepad v0.1 will use:

- WPF for the Windows desktop shell;
- .NET 10 as the supported application and core runtime;
- SDK-style projects collected in `TheNotepad.sln`;
- a UI-independent core project referenced by both the desktop app and tests;
- Windows 10 version 1809 (`10.0.17763.0`) as the minimum declared platform;
- Windows SDK `10.0.26100.0` as the compile-time target.

The existing inbox-compiler build remains a transition path until the modern
SDK build and distribution flow are fully verified. It does not define the
long-term architecture.

## Consequences

### Benefits

- The current, tested sticky-window behavior can evolve without a shell rewrite.
- Contributors get conventional solution and project files.
- The core model remains reusable and independently testable.
- Modern .NET tooling enables later packaging, analyzers, CI, and performance
  measurement.
- WPF provides mature desktop-window behavior needed for movable, resizable,
  keep-on-top stickies.

### Costs and constraints

- The app remains Windows-only.
- The UI must deliberately implement modern styling, accessibility, DPI, and
  high-contrast behavior rather than inheriting all of it automatically.
- Supporting Windows 10 requires testing beyond the newest Windows SDK.
- The team temporarily carries both the legacy build script and SDK project
  definitions.

## WinUI 3 reevaluation

WinUI 3 will be reevaluated after the v0.1 workflows and data contracts are
stable, not on a calendar date alone. The review should consider:

- whether WPF blocks a required Windows capability or accessibility outcome;
- installed size, startup time, memory use, and packaging evidence;
- sticky-window behavior across monitors, DPI changes, and virtual desktops;
- migration cost for custom editor behavior and automated tests;
- Windows-version support and deployment reliability;
- contributor and maintenance burden.

A later migration should preserve the core project and user data format where
possible. A new ADR is required before changing the shell technology.
