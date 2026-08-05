# Release checklist

This checklist separates evidence already produced in the local workspace from
work that requires signing infrastructure, external services, clean machines,
assistive technology, or human review.

An unchecked required gate blocks a public release. A successful compile or an
unsigned MSIX build is not, by itself, release approval.

## Locally verified build, packaging, and smoke evidence

The following checks have been exercised against a local native build:

- [x] `scripts/package-portable.ps1` creates a portable ZIP, release manifest,
  and `SHA256SUMS.txt`.
- [x] The generated release manifest records the executable's actual
  Authenticode state and does not claim that an unsigned executable is signed.
- [x] `scripts/verify-release.ps1` recalculates artifact hashes and sizes,
  validates declared files, inspects required ZIP contents, and confirms the
  packaged license exactly matches the repository-level `LICENSE`.
- [x] The verifier accepted an unchanged local release directory.
- [x] The verifier rejected a deliberately modified portable ZIP.
- [x] The installed Windows SDK `MakeAppx.exe` produced an unsigned development
  MSIX from `native/packaging/msix/AppxManifest.template.xml`.
- [x] The MSIX filename and adjacent metadata explicitly report `unsigned`,
  `signed: false`, and `storeReady: false`.
- [x] Authenticode inspection reports the current executable and development
  MSIX as `NotSigned`.
- [x] Source inspection found no account, advertising, analytics, or telemetry.
  Normal editing remains offline; optional AI requests use fixed HTTPS
  endpoints and require an explicit **Send** action.
- [x] Recovery, Recent files, document I/O, protected AI settings, provider data
  flow, and per-user startup behavior are documented in `PRIVACY.md`.
- [x] The inbox-compiler compatibility build completed with 49 tests passed and
  0 failed.
- [ ] Re-run the official nuget.org restore, .NET 10 Release build, and console
  suite against the current AI source; public CI is the current-source SDK gate.
- [x] A two-process handoff delivered a file-open request to the existing primary
  process without opening a second editor process.
- [x] Packaged desktop smoke QA confirmed strict Notes/Stickies separation and
  that double-clicking a sticky header opens the correct full-editor document.
- [x] Packaged desktop smoke QA completed Save As and read the saved text back
  successfully.
- [x] Packaged desktop smoke QA confirmed close-to-tray, second-launch
  single-instance reopen, and a clean explicit Exit.

These checks prove local working-tree builds, artifact construction, internal
consistency, and only the packaged smoke journeys named above. They do not prove
clean-machine installation, accessibility, Store acceptance, publisher identity,
or the broader manual matrix below. The one-blank-note/no-unsolicited-sticky
first-run state is unit-tested only; its live first-run gate remains unchecked.

## Local engineering gates still required

- [ ] Build the latest source from a clean checkout using the pinned supported
  toolchain.
- [ ] Run the complete automated test suite from that same build and record the
  exact pass, fail, and skipped counts.
- [ ] Confirm that no stale executable or test binary was used as evidence.
- [ ] Make the canonical SDK solution build, test, and publish commands succeed
  without relying on developer-machine-only state.
- [ ] Confirm recovery-schema compatibility when upgrading from every released
  development version.
- [ ] Prove that a second app launch cannot overwrite recovery state and that
  file-open arguments reach the existing instance.
- [ ] Exercise interrupted saves, forced process termination, corrupt recovery,
  low-disk-space failure, permission denial, and external file changes.
- [ ] Measure cold launch, typing latency, memory use, and representative large
  files. Record the hardware, file sizes, thresholds, and results.
- [ ] Run a local runtime network capture and confirm normal editing initiates
  no connections.
- [ ] For each configured AI provider, confirm only an explicit **Send** reaches
  the documented endpoint and no credential or note content is written to logs.
- [ ] Review dependencies, licenses, release contents, and the generated
  software bill of materials before publication.

## Manual editor and sticky-note QA

- [ ] First launch creates one blank regular note and does not place unsolicited
  sticky windows on the desktop.
- [x] Notes shows only regular notes; Stickies shows only sticky notes.
- [ ] Convert a note to a sticky and move it back to Notes without losing text.
- [ ] Edit the same sticky in its desktop window and full editor and confirm
  immediate, conflict-free synchronization.
- [x] Double-click a sticky header and confirm that the correct item opens in
  the full editor.
- [ ] Move, resize, pin, hide, show, and delete stickies; restart and verify
  state and placement recovery.
- [ ] Open, edit, Save, Save As, overwrite-confirm, close, reopen, and Recent
  flows work with real files.
- [ ] Unsaved changes produce a clear Save, Don't Save, or Cancel decision
  before close or exit.
- [ ] UTF-8, UTF-8 BOM, UTF-16 little-endian, UTF-16 big-endian, CRLF, LF, and
  CR files round-trip without silent encoding or line-ending changes.
- [ ] Invalid encodings and externally changed files produce understandable,
  non-destructive errors.
- [ ] Tabs, find and replace, go to line, undo and redo, word wrap, zoom,
  drag-and-drop, and printing behave consistently.
- [x] Closing the editor follows the documented tray behavior; explicit Exit
  shuts down the editor, tray icon, and sticky windows cleanly.
- [ ] Start with Windows is opt-in, creates only the expected per-user Run
  value, launches in background, and removes its value when disabled.
- [ ] Dock, undock, add and remove monitors, change primary monitor, use negative
  monitor coordinates, and restart; all stickies remain recoverable.
- [ ] Verify 100%, 125%, 150%, 200%, and mixed-monitor DPI behavior.
- [ ] Verify IME composition, emoji, combining characters, right-to-left text,
  long lines, and large paste operations.

## Manual AI assistant QA

- [ ] Gear opens the dedicated Settings window; Editor and AI tabs are clear
  and keyboard-operable.
- [ ] OpenAI, Anthropic, and OpenRouter retain independent editable model IDs.
- [ ] API-key input stays masked; save, restart, replace, and remove work for
  the same Windows user, and raw keys never appear in recovery or settings JSON.
- [ ] The sparkles button and `Ctrl+Shift+A` open and close the assistant without
  changing editor text or making a request.
- [ ] Selection and full-note context labels/counts are accurate; oversized
  full notes require a smaller selection.
- [ ] Prioritize, Rewrite, Improve code, Check, and a custom instruction produce
  understandable responses with the configured provider.
- [ ] Proposed edits remain previews; Copy and Discard do not change the note,
  Replace changes only the captured range, and `Ctrl+Z` restores it.
- [ ] Switching notes, typing, or changing the captured text disables a stale
  proposal instead of overwriting newer work.
- [ ] Cancel, timeout, offline, rejected-key, rate-limit, malformed-response,
  refusal, and truncated-response states stay non-destructive and understandable.
- [ ] Closing the panel or exiting the app cancels an in-flight request.
- [ ] Complete one consented live request with each provider using a non-production
  test note and review the provider account's usage record.

## Accessibility gates

- [ ] Complete every core flow using only the keyboard.
- [ ] Provide visible, consistent focus indicators and a logical tab order.
- [ ] Verify accessible names, roles, states, values, and live announcements
  with Windows Narrator and Accessibility Insights.
- [ ] Verify that sticky controls, editor tabs, menus, dialogs, and tray actions
  remain understandable without relying only on color or icon shape.
- [ ] Test Windows high-contrast themes and confirm required text and controls
  meet contrast expectations in light and dark modes.
- [ ] Verify text resizing and 200% scaling without clipping, overlap, hidden
  controls, or unreachable content.
- [ ] Confirm error, conflict, and unsaved-change dialogs place focus correctly
  and return focus to a predictable control.
- [ ] Document any known accessibility limitations before public beta.

## Clean-machine and lifecycle gates

- [ ] Establish and publish the actual minimum Windows and runtime versions.
  The current `.NET Framework 4.8` portable minimum is provisional.
- [ ] Test each supported architecture on clean virtual or physical machines
  without Visual Studio, the Windows SDK, or developer certificates installed.
- [ ] Verify portable extraction and launch from common user locations,
  including paths containing spaces and non-ASCII characters.
- [ ] Verify offline launch and normal editing.
- [ ] Test install, launch, repair, update, downgrade policy, uninstall, and
  reinstall for every installer format offered.
- [ ] Confirm uninstall never removes user-created documents and clearly defines
  whether `%LOCALAPPDATA%\TheNotepad` is retained.
- [ ] Test standard-user operation without elevation.
- [ ] Check Microsoft Defender and representative reputation warnings using the
  final signed artifacts.
- [ ] Verify crash recovery and sticky placement after restart, sign-out,
  reboot, and forced termination.

## Signing and release-integrity gates

These gates require external credentials or protected infrastructure and have
not been completed:

- [ ] Select the final package identity, publisher, versioning policy, and
  supported architectures.
- [ ] Obtain an appropriate code-signing certificate whose subject matches the
  final sideloaded MSIX publisher.
- [ ] Protect signing keys outside ordinary developer workstations and define
  who is authorized to sign.
- [ ] Sign the final executable, installer, and MSIX as applicable using the
  Windows SDK `SignTool`.
- [ ] Timestamp signatures using an approved service and verify certificate,
  chain, timestamp, and file digest on a clean machine.
- [ ] Generate final SHA-256 checksums and a release manifest from the exact
  signed bytes that will be published.
- [ ] Retain reproducible build logs, source commit, dependency inventory, test
  results, signatures, checksums, and approval record for the release.
- [ ] Define certificate rotation, compromise, and release-revocation
  procedures.

The repository currently produces an explicitly unsigned development MSIX. Do
not rename, distribute, or describe it as signed, install-ready, or Store-ready.

## Microsoft Partner Center and Store gates

These gates require a Partner Center account and Microsoft review and have not
been completed:

- [ ] Reserve the product name and obtain the Store-assigned package identity
  and publisher values.
- [ ] Replace every development placeholder in the MSIX manifest with the exact
  Partner Center identity.
- [ ] Prepare the required Store submission package rather than assuming the
  local unsigned `.msix` is acceptable.
- [ ] Complete description, screenshots, icons, category, age rating, privacy
  policy URL, support contact, licensing, and geographic availability.
- [ ] Review restricted-capability and full-trust desktop application policies.
- [ ] Run Windows App Certification Kit checks against the final candidate.
- [ ] Submit for certification and resolve every policy, identity, packaging,
  security, and usability finding.
- [ ] Validate Store install and update behavior through a private or limited
  audience before broad availability.
- [ ] Define rollout, monitoring, support, rollback, and incident-response
  ownership.

## Release evidence record

Complete this table for each candidate. Do not reuse evidence from a different
binary.

| Evidence | Value |
|---|---|
| Release version | |
| Source commit | |
| Working tree clean | |
| Build command and result | |
| Test command and pass/fail/skip counts | |
| Portable ZIP SHA-256 | |
| Installer or MSIX SHA-256 | |
| Authenticode signer and status | |
| Timestamp status | |
| Supported Windows versions tested | |
| Architectures tested | |
| Accessibility reviewer and date | |
| Manual QA reviewer and date | |
| Clean-machine reviewer and date | |
| Final release approver and date | |
