# Changelog

All notable project changes will be recorded in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and releases will use [Semantic Versioning](https://semver.org/) once versioned
public releases begin.

## [Unreleased]

### Added

- Native Windows editor shell.
- Separate Notes and Stickies views.
- Desktop sticky windows with movement, resizing, hiding, and keep-on-top.
- Shared live note model between the full editor and sticky windows.
- Optional bring-your-own-key AI assistant for selections or full notes.
- OpenAI Responses, Anthropic Messages, and OpenRouter Chat Completions support.
- Quick actions for task priority, clear rewriting, code improvement, and review.
- Preview, copy, discard, stale-text protection, and explicit replacement controls.
- Windows-user-protected API-key storage outside note recovery.
- Local session recovery with corrupt-file fallback.
- Multi-monitor placement recovery.
- 49 automated checks for document safety, categories, migration, recovery,
  provider contracts, protected settings, cancellation, prompt boundaries, and
  stale-edit rejection.

### Changed

- Sticky identity is independent from desktop visibility, so hiding a sticky no
  longer turns it into a regular note.

### Known limitations

- Development builds are unsigned.
- There is no installer, uninstaller, or automatic update channel yet.
- No tagged public release has been published.
- AI requires a user-supplied provider account and API key; availability,
  pricing, routing, and provider-side retention are outside The Notepad.
- Automated tests use provider contract doubles, not live billable requests.
