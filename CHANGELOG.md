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
- Local session recovery with corrupt-file fallback.
- Multi-monitor placement recovery.
- Automated checks for core note, category, migration, recovery, and placement
  behavior.

### Changed

- Sticky identity is independent from desktop visibility, so hiding a sticky no
  longer turns it into a regular note.

### Known limitations

- Development builds are unsigned.
- There is no installer, uninstaller, or automatic update channel yet.
- No tagged public release has been published.
