# Privacy

Last updated: July 30, 2026

The Notepad is designed as a local Windows editor. The current native
application has no account system, advertising, analytics, telemetry, crash
reporting, or cloud synchronization. Normal editing does not intentionally make
network requests.

## What stays on your computer

The Notepad stores application data under your Windows user profile:

| Location | Contents | Why it is used |
|---|---|---|
| `%LOCALAPPDATA%\TheNotepad\recovery\session.json` | Note and sticky text, titles, colors, pin and visibility state, desktop position and size, open-tab state, selected item, navigator state, file paths, encoding and line-ending metadata, dirty state, and a source-file fingerprint | Restores work and detects files changed outside the app |
| `%LOCALAPPDATA%\TheNotepad\recent-files.json` | Up to 12 full file paths and the time each file was last opened | Displays the local Recent list |
| `%LOCALAPPDATA%\TheNotepad\recovery\session.json.corrupt-*` and `%LOCALAPPDATA%\TheNotepad\recent-files.json.corrupt-*` | A preserved copy of unreadable local state | Allows troubleshooting without blocking startup |

There is currently no separate `settings.json` file. Editor layout preferences
that persist are part of `session.json`. The optional Windows-startup setting is
stored in the per-user registry as described below.

These files are not uploaded by The Notepad. Full paths can reveal folder and
file names to anyone who already has access to your Windows account, so protect
your Windows profile as you would your documents.

## Documents you open and save

The app reads only documents you select, open from Windows, or pass on its
command line. It reads the file contents to display them and computes a local
SHA-256 fingerprint to detect an external change before overwriting a file.
That fingerprint is not sent anywhere.

Save and Save As write to the location you choose. To reduce data-loss risk,
the app writes a temporary file in the destination folder and then replaces the
destination. Temporary and backup files are normally removed after a completed
save. A forced shutdown or storage failure can leave a file with a name similar
to:

```text
.<document-name>.tmp-<identifier>
.<document-name>.bak-<identifier>
```

The app does not scan unrelated folders or upload document contents.

## Start with Windows

Start with Windows is optional and off unless you enable it. When enabled, the
native startup implementation writes one `REG_SZ` command for The Notepad under:

```text
HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
```

The command points to the selected The Notepad executable and includes
`--background` so the app can start through its tray behavior. This is a
per-user setting and does not require administrator access. Note contents are
never stored in this registry value.

Turning the option off removes the app's value. Do not delete the entire Windows
`Run` key because other applications use it.

## Network behavior

The current native editing path contains no networking, account, advertising,
analytics, or telemetry integration. The local release-packaging scripts also
do not upload or publish artifacts.

Windows itself may perform operating-system services such as SmartScreen,
certificate-revocation, or Microsoft Store checks when an application is
downloaded, installed, or launched. Those Windows services are outside The
Notepad's editing behavior and are governed by Microsoft and your Windows
settings.

If a future version adds optional updates, synchronization, crash reporting, or
another network feature, this document must be updated before that feature is
released.

## How to clear local application data

1. Exit The Notepad completely from its tray menu. Closing only the editor may
   leave the app running so desktop stickies remain available.
2. If Start with Windows is enabled, turn it off first. If the app cannot be
   opened, disable its entry in **Windows Settings > Apps > Startup**, or remove
   only the The Notepad value whose command points to `TheNotepad.exe` from the
   per-user registry key shown above.
3. In File Explorer, enter `%LOCALAPPDATA%\TheNotepad` in the address bar.
4. Delete that folder to remove recovery state, the Recent list, and stored
   editor layout preferences.

Deleting the application-data folder does **not** delete ordinary text files
that you saved elsewhere. Delete those documents separately only if that is
your intention.

The Notepad has no remote account or server-side data to delete.
