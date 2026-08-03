# Support

The Notepad is pre-release, community-supported software. There is currently no
paid support, service-level agreement, installer, or automatic update channel.

## Getting help

Before opening an issue:

1. Read [the native build guide](native/README.md).
2. Run `.\native\build.ps1` from PowerShell and note the complete failure
   message, if any.
3. Check whether the problem is already documented in an existing issue.

For a new issue, include:

- Windows version;
- the revision or build being used;
- steps that reliably reproduce the problem;
- expected and actual behavior;
- whether note contents or recovery data may have been lost;
- a screenshot when it helps and contains no private information.

Do not attach `%LOCALAPPDATA%\TheNotepad\recovery\session.json` unless you have
reviewed and fully sanitized its contents. It can contain the text of your
notes.

Use the bug report for reproducible defects and the feature request for product
ideas. Use the private process in [SECURITY.md](SECURITY.md) for vulnerabilities.
Conduct concerns follow [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
