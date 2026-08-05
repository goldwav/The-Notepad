# The Notepad — Product Plan

Status: native alpha integrated; release certification in progress
Platform: Windows 11 first
License: free and open source
Working title: **The Notepad**

## Current implementation

The native Windows alpha lives in `native/` and uses C# with WPF on .NET 10. It
includes file-backed editing and safe saves, keyboard-accessible tabs, recent
files, local recovery, desktop sticky windows sharing one live note model,
monitor-layout recovery, single-instance activation, a notification-area
lifecycle, optional per-user startup, an optional bring-your-own-key assistant
for OpenAI, Anthropic, and OpenRouter, and automated document/session tests.
Normal editing remains offline; AI text is sent only after explicit **Send**.
The native application is the implementation baseline.

This describes source implementation, not public-release readiness. Signing,
final package identity, clean-machine lifecycle testing, installed-artifact QA,
performance evidence, and the full accessibility matrix remain release gates.

## 1. Product idea

The Notepad is a fast, local-first text editor that keeps the instant simplicity of classic Windows Notepad while making files, tabs, and unfinished thoughts much easier to find.

It sits between stock Notepad and full tools such as VS Code or Obsidian:

- simpler than an IDE;
- lighter than a knowledge-management app;
- more organized and recoverable than a single-document editor;
- able to turn any note into a lightweight desktop sticky and back again;
- private by default, with no account, ads, or required cloud service.

### North-star promise

**Open it, find what you need, and start typing immediately.**

The editor must never feel like a dashboard or a setup process. A blank document remains the default experience. Navigation and power features appear progressively when the user needs them.

Any document can also become a desktop sticky without being converted or copied. The sticky is simply another view of the same note.

## 2. Who it is for

Primary users:

- people capturing quick notes, lists, snippets, and temporary text;
- people who want to replace Windows Sticky Notes with an open, local alternative;
- office and operations users opening logs, exports, configuration files, and copied text;
- developers who need a fast editor without opening an IDE;
- keyboard-first and accessibility-focused users;
- privacy-conscious users who want a dependable offline tool.

## 3. Product principles

1. **Instant first.** Startup, typing, opening, and saving are the product.
2. **Calm by default.** One editor, minimal chrome, no permanent clutter.
3. **Progressive disclosure.** The navigator, formatting, workspace tools, and command palette stay out of the way until invoked.
4. **Local and transparent.** Files remain ordinary files. No proprietary notebook database.
5. **One document, many views.** A tab, full editor, and desktop sticky always point to the same content.
6. **Recovery is invisible until needed.** Unsaved work and open sessions survive crashes and restarts.
7. **Keyboard complete.** Every core action works without a mouse.
8. **Native and accessible.** Respect Windows themes, scaling, contrast modes, input methods, and assistive technology.
9. **No feature tax.** Optional features must not slow down the plain-text path.

## 4. What it looks like

### Default window

- **Top:** native title bar and compact document tabs.
- **Left:** an optional Navigator pane, closed by default for a single file.
- **Center:** the editor, with generous whitespace and no floating toolbars.
- **Bottom:** a quiet, clickable status bar.

The UI uses the Windows visual language without becoming decorative:

- Segoe UI Variable for interface text;
- Cascadia Mono or the user’s chosen font in the editor;
- light, dark, and system themes;
- full Windows contrast-theme support;
- soft corners on app chrome, but a clean rectangular writing surface;
- system accent color used only for selection, focus, and the active document;
- restrained motion that follows the Windows reduced-motion setting.

### Navigator

The Navigator is the main improvement over ordinary Notepad. It opens with a toolbar button or `Ctrl+B` and contains four compact sections:

1. **Open** — every active tab, including unsaved documents.
2. **Pinned** — files the user wants one-click access to.
3. **Recent** — recently closed files, with clear/remove controls.
4. **Folder** — an optional folder tree when the user chooses **Open Folder**.

The pane is searchable, resizable, and fully keyboard navigable. It never appears automatically for a one-off file unless the user previously left it open.

### Sticky Notes mode

Any open document can be sent to the desktop with **Pin as Sticky** from its tab menu, the command palette, or the editor toolbar. A new sticky can also be created directly without opening the full editor first.

A sticky is a compact, resizable note window with:

- an optional title derived from its filename or first line;
- a minimal header for moving, expanding, changing appearance, hiding, or deleting the note;
- a clean editable text area;
- optional **Keep on top** behavior;
- light, dark, system, and contrast-aware color choices;
- automatic local saving and crash recovery.

The core interaction is:

1. Create a note in the full editor or as a new sticky.
2. Edit it from either surface; both views update the same document live.
3. Double-click the sticky’s header or non-text background to open that document in the full editor.
4. Use the visible **Open in editor** button or its keyboard command for the same action.

Double-clicking text still selects a word, preserving normal text-editing behavior. This avoids making the sticky frustrating to edit while retaining the requested double-click path back to the full editor.

Sticky placement, size, color, monitor, visibility, and always-on-top state survive restarts. If a monitor is disconnected or display scaling changes, the app moves stranded notes back into a visible work area.

Desktop notes use normal supported Windows windows rather than attaching themselves to undocumented File Explorer wallpaper layers. By default, they behave like ordinary note windows and can sit behind other apps; **Keep on top** is optional per note. A single taskbar or tray control provides **New sticky**, **Show all**, and **Hide all** without creating taskbar clutter for every note.

New unsaved stickies live in the same local recovery area as other untitled documents. **Save As** promotes one to an ordinary `.txt` or `.md` file, while pinning an existing file never creates a second copy. When the first sticky is created, the app offers an optional **Start with Windows** setting so desktop notes can return after sign-in.

Closing a sticky hides its desktop view but does not delete the document. Deletion is a separate action with a short undo window. The Navigator gains a **Stickies** section for finding hidden or off-screen notes.

### Editor

The editor remains plain text at its core:

- current line is subtly highlighted;
- line numbers are optional and off by default;
- word wrap follows the last-used setting;
- selection and find matches are visually distinct;
- Markdown can switch between source and lightweight preview without changing the underlying file;
- spelling and autocorrect can be enabled by file type;
- dragging text, files, and tabs behaves like a native Windows app.

### Status bar

The status bar shows only useful, actionable state:

- line and column;
- character/selection count;
- encoding;
- line endings;
- language mode or Plain Text;
- zoom;
- word wrap;
- save/recovery state.

Each item opens its relevant choice directly instead of sending the user into Settings.

### Command palette

`Ctrl+Shift+P` opens a fast, searchable list of actions. This makes advanced features discoverable without adding toolbar clutter. It includes file actions, navigation, view settings, text transformations, and keyboard-shortcut hints.

## 5. Feature scope

### Version 0.1 — dependable Notepad

Ship the smallest version that is already worth using:

- create, open, edit, save, Save As, and print;
- correct Unicode, encoding, BOM, and line-ending detection/preservation;
- tabs with reorder, close, reopen, and move to a new window;
- crash-safe session restore for saved and unsaved documents;
- Navigator with Open, Stickies, Pinned, and Recent sections;
- create a sticky, pin or unpin an open document, and reopen it in the full editor by double-clicking;
- live synchronization between sticky and full-editor views;
- restored sticky size, position, visibility, and optional always-on-top state;
- one-command New sticky, Show all stickies, and Hide all stickies actions;
- optional Start with Windows behavior so desktop notes return after sign-in;
- find, replace, go to line, and multi-level undo/redo;
- word wrap, zoom, fonts, light/dark/system themes;
- optional line numbers and a useful status bar;
- complete keyboard navigation and shortcut reference;
- Windows file associations;
- no network access in the normal editing path.

### Version 0.5 — organized work

Add features that make the app meaningfully easier to navigate:

- Open Folder and a lightweight folder tree;
- quick-open search across recent, pinned, open, and folder files;
- search across files, with preview before replace;
- command palette;
- reopen recently closed tabs;
- named workspaces that store paths and layout, not file contents;
- sticky color presets, compact/collapsed notes, and search across all stickies;
- reliable multi-monitor and display-scaling recovery for sticky placement;
- Markdown source/preview toggle;
- configurable spellcheck by file type;
- automatic local snapshots with a simple recovery timeline;
- safe text actions: sort lines, remove duplicates, trim whitespace, change case, and format JSON.

### Version 1.0 — trustworthy daily driver

- polished installer and uninstall experience;
- Microsoft Store package plus direct-download and portable options;
- opt-in update checks;
- localization infrastructure and initial translations;
- signed release artifacts and reproducible-build documentation;
- performance, recovery, accessibility, and security release gates;
- import/export of settings and keyboard shortcuts;
- stable extension boundary documented, but no broad plugin marketplace yet.

### Later, only if users validate the need

- split view for two files;
- tail/follow mode for live logs;
- side-by-side text comparison;
- a small, permissioned extension model;
- optional local-model support, kept separate from the current remote
  bring-your-own-key providers.

AI is not a core dependency. The optional bring-your-own-key assistant keeps
normal editing offline, names the selected remote provider and model, sends text
only after an explicit **Send** action, and previews every proposed edit before
replacement. Provider-side processing and retention remain the user's choice.

## 6. Explicit non-goals

The Notepad will not become:

- a word processor with page layout;
- an IDE with debugging, terminals, or project builds;
- a proprietary notes database;
- a collaboration or account platform;
- an ad-supported app;
- a cloud sync service;
- a mandatory AI wrapper;
- a second Windows File Explorer.

These boundaries protect startup speed, trust, and clarity.

## 7. Recommended technical direction

### Application shell

The current foundation is **C# with WPF on .NET 10** using SDK-style projects.
That keeps the already-working editor/sticky shell while providing a supported
LTS runtime, deterministic builds, modern CI, and a clean route to Windows
packaging. Use Windows App SDK capabilities selectively when they solve a
specific platform need; a shell rewrite is not required before the deep core is
reliable and accessible.

Keep the implementation layered along its existing boundaries:

- `src/Core` — note and file models, encodings, line endings, atomic writes,
  recent files, recovery, and placement correction;
- `src/App` — editor window, tabs, commands, sticky windows, dialogs,
  accessibility surfaces, and Windows lifecycle adapters;
- `tests` — dependency-free document, recovery, migration, and platform-contract
  checks that run under both build paths;
- `packaging` and repository `scripts` — portable/MSIX staging, manifests,
  checksums, and release verification.

Add platform services behind small interfaces so single-instance activation,
startup registration, notification-area behavior, file associations, and
future package APIs remain independently testable.

The editor control is the highest-risk technical decision. Run a short benchmark spike before committing to a control:

- open and scroll 1 MB, 10 MB, 100 MB, and 1 GB test files;
- test Unicode, very long lines, mixed line endings, IME input, and bidirectional text;
- validate Narrator, keyboard selection, touch, pen, and high-DPI behavior;
- measure time to first editable content, memory, typing latency, and undo cost.

Choose an existing open-source editor component only after the performance, accessibility, and license checks pass. Avoid building a custom text renderer in the first milestone unless no existing option meets the requirements.

### Local data and privacy

- Store settings, session metadata, and recovery snapshots under the user’s local app-data directory.
- Encrypting recovery data is optional for the first release, but provide a one-click **Clear recovery data** action and a setting to disable snapshots.
- Never copy saved document contents into analytics or logs.
- Disable telemetry by default. If anonymous diagnostics are later offered, make them opt-in and document the exact payload.
- Use atomic writes and retain the original file until a save succeeds.

### Distribution

- Primary: signed MSIX through the Microsoft Store and GitHub Releases.
- Secondary: self-contained portable package for users who cannot install MSIX.
- Add `winget` distribution after the release process is stable.
- Publish SHA-256 checksums, an SBOM, changelogs, and source tags for every release.

## 8. Open-source model

Recommended license: **MPL-2.0**. It keeps changes to the app’s source files open while remaining friendly to broad adoption and compatible integrations. Use MIT only if maximum reuse matters more than keeping modified core files open.

Repository essentials:

- `README.md` with the product promise and screenshots;
- `CONTRIBUTING.md` with setup and pull-request guidance;
- `CODE_OF_CONDUCT.md`;
- `SECURITY.md` with private vulnerability reporting;
- issue and feature-request templates;
- public roadmap and decision records;
- dependency license and SBOM checks in CI;
- lightweight DCO sign-off instead of a custom contributor agreement.

## 9. Quality gates

The first release should be blocked unless all of these are proven on reference hardware:

| Area | Release target |
| --- | --- |
| Launch | Blank editor becomes usable within 1.2 seconds from a cold launch and 600 ms warm |
| Typing | No visible input lag during normal editing |
| Files | 100 MB text file opens without freezing the whole window; first content appears within 2 seconds |
| Recovery | Forced-crash tests recover the latest unsaved state without corrupting the source file |
| Stickies | Sticky and full-editor views never diverge; notes restore on a visible monitor after restart, scaling, docking, and monitor changes |
| Compatibility | UTF-8, UTF-16, BOM, CRLF, and LF round-trip without silent conversion |
| Accessibility | Core flows pass keyboard-only, Narrator, 200% scaling, and Windows contrast-theme checks |
| Privacy | Normal editing works offline and makes no network requests |
| Reliability | Save failures are visible, actionable, and never overwrite the last known-good file |

These are initial performance budgets, not current measurements. Adjust them only from recorded benchmarks on documented hardware.

## 10. Delivery roadmap

### Phase 0 — two-week proof

- confirm the name and visual direction;
- prototype the editor shell, optional Navigator, and pin-to-desktop sticky flow;
- benchmark candidate editor controls;
- prove atomic save, crash recovery, and synchronized editing between sticky and full-editor views;
- select the license and create the public repository.

Exit condition: a real Windows build can open, edit, save, restore, and navigate between several files without data loss.

### Phase 1 — six-week alpha

- complete the 0.1 feature set;
- add automated document, encoding, save, and recovery tests;
- validate sticky placement and restoration across single-monitor, multi-monitor, docking, and DPI changes;
- run keyboard and Narrator reviews continuously;
- publish unsigned preview builds for contributors.

Exit condition: the team can use it daily for ordinary text files without returning to stock Notepad for a missing core action.

### Phase 2 — six-to-eight-week beta

- add folder navigation, quick open, cross-file search, Markdown, and snapshots;
- tune large-file performance;
- add localization and packaging;
- run structured usability tests with quick-note, office, developer, and accessibility users.

Exit condition: no critical data-loss, accessibility, installer, or navigation defects remain.

### Phase 3 — 1.0 release

- complete signing, Store/GitHub distribution, SBOM, and release automation;
- freeze scope and resolve release blockers;
- publish performance and privacy documentation;
- open the post-1.0 roadmap to community voting.

## 11. Validation plan

Test seven real journeys:

1. Double-click a `.txt` file, edit it, and save without changing its encoding or line endings.
2. Start an unsaved note, close the app, restart Windows, and recover it exactly.
3. Reopen a file from Recent, pin it, and switch among several open documents using only the keyboard.
4. Open a folder, quick-open a file by name, and search across the folder.
5. Toggle a Markdown file between source and preview without modifying the source unexpectedly.
6. Open a very large log, search it, and keep the rest of the window responsive.
7. Pin a note to the desktop, edit it as a sticky, double-click it back into the full editor, restart the PC, and find the note restored in the same visible location.

Recruit 8–12 testers across the primary user groups. Observe time-to-complete, wrong turns, recovery confidence, and whether the Navigator and Sticky Notes mode feel helpful or intrusive. Do not add more features until these flows are consistently clear.

## 12. The reason to build it

Modern Windows Notepad already includes tabs, session restore, recent files, spellcheck, and increasingly rich Markdown support. A new open-source editor will not win by copying that checklist.

The Notepad’s credible wedge is:

**the speed and familiarity of Notepad, with excellent file navigation, desktop stickies, transparent local recovery, and community-owned privacy.**

## Research basis

- [Tabs in Notepad](https://blogs.windows.com/windows-insider/2023/01/19/tabs-in-notepad-begins-rolling-out-to-windows-insiders/)
- [Session restore in Notepad](https://blogs.windows.com/windows-insider/2023/08/31/new-updates-for-snipping-tool-and-notepad-for-windows-insiders/)
- [Spellcheck and autocorrect in Notepad](https://blogs.windows.com/windows-insider/2024/03/21/spellcheck-in-notepad-begins-rolling-out-to-windows-insiders/)
- [Recent files in Notepad](https://blogs.windows.com/windows-insider/2025/03/13/snipping-tool-and-notepad-app-updates-begin-rolling-out-to-windows-insiders/)
- [Markdown formatting in Notepad](https://blogs.windows.com/windows-insider/2025/05/30/text-formatting-in-notepad-begin-rolling-out-to-windows-insiders/)
- [2026 Notepad formatting updates](https://blogs.windows.com/windows-insider/2026/01/21/notepad-and-paint-updates-begin-rolling-out-to-windows-insiders/)
- [Windows app platform guidance](https://learn.microsoft.com/en-us/windows/apps/)
- [Windows app accessibility guidance](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/accessibility-overview)
- [Windows app packaging options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/)
