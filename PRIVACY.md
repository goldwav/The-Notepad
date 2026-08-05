# Privacy

Last updated: August 5, 2026

The Notepad is a local-first Windows editor. It has no account system,
advertising, analytics, telemetry, crash reporting, or cloud synchronization.
Normal editing makes no network requests. An optional bring-your-own-key AI
assistant can send text to a provider only after you press **Send**, as
described below.

## What stays on your computer

The Notepad stores application data under your Windows user profile:

| Location | Contents | Why it is used |
|---|---|---|
| `%LOCALAPPDATA%\TheNotepad\recovery\session.json` | Note and sticky text, titles, colors, pin and visibility state, desktop position and size, open-tab state, selected item, navigator state, file paths, encoding and line-ending metadata, dirty state, and a source-file fingerprint | Restores work and detects files changed outside the app |
| `%LOCALAPPDATA%\TheNotepad\recent-files.json` | Up to 12 full file paths and the time each file was last opened | Displays the local Recent list |
| `%LOCALAPPDATA%\TheNotepad\settings\ai.json` | Active provider, model IDs, and API keys encrypted for the current Windows user | Restores optional AI configuration without placing raw keys in note recovery |
| `%LOCALAPPDATA%\TheNotepad\recovery\session.json.corrupt-*` and `%LOCALAPPDATA%\TheNotepad\recent-files.json.corrupt-*` | A preserved copy of unreadable local state | Allows troubleshooting without blocking startup |

Editor layout preferences that persist remain part of `session.json`. AI
provider and model preferences are stored in `settings\ai.json`. API keys in
that file are encrypted with Windows Data Protection and can be decrypted only
under the same Windows user account. Raw keys are not written to note recovery,
recent-file history, logs, or the project folder.

The optional Windows-startup setting is stored in the per-user registry as
described below.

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

The app does not scan unrelated folders. Normal editing does not upload
document contents. Text is sent externally only through the optional AI flow
described below.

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

Normal editing remains offline. The AI assistant makes an outbound HTTPS request
only when you press **Send**. Opening the panel, changing a selection, typing,
saving, recovering notes, and applying a preview do not contact a provider.

The selected provider receives:

- your instruction;
- the current selected text, or the full current note when nothing is selected;
- the configured model ID and an output-length limit; and
- the provider's API key as an authentication header.

The Notepad does not intentionally send the note's file path, recovery data,
other notes, recent-file history, or the on-screen conversation history. The
provider response stays in memory unless you copy it or approve a replacement;
AI conversations are not written to recovery.

Requests use fixed endpoints:

- OpenAI: `https://api.openai.com/v1/responses`
- Anthropic: `https://api.anthropic.com/v1/messages`
- OpenRouter: `https://openrouter.ai/api/v1/chat/completions`

OpenAI Responses requests explicitly set `store: false`. This limits optional
response storage but does not override any provider security, abuse-monitoring,
or legal-retention obligations.

OpenRouter may route a request to another model provider. Each provider controls
its own billing, processing, retention, and abuse-monitoring practices. Review
the provider's current terms and privacy documentation before sending sensitive
or regulated text. The Notepad cannot inspect or delete provider-side records.

The app does not send analytics, telemetry, crash reports, or background AI
requests. Its local release-packaging scripts also do not upload or publish
artifacts.

Windows itself may perform operating-system services such as SmartScreen,
certificate-revocation, or Microsoft Store checks when an application is
downloaded, installed, or launched. Those services are outside The Notepad's
editing behavior and are governed by Microsoft and your Windows settings.

If a future version adds updates, synchronization, crash reporting, or another
network feature, this document must be updated before that feature is released.

## How to clear local application data

1. Exit The Notepad completely from its tray menu. Closing only the editor may
   leave the app running so desktop stickies remain available.
2. If Start with Windows is enabled, turn it off first. If the app cannot be
   opened, disable its entry in **Windows Settings > Apps > Startup**, or remove
   only the The Notepad value whose command points to `TheNotepad.exe` from the
   per-user registry key shown above.
3. In File Explorer, enter `%LOCALAPPDATA%\TheNotepad` in the address bar.
4. Delete that folder to remove recovery state, the Recent list, editor layout
   preferences, AI provider/model choices, and locally protected API keys.

Deleting the application-data folder does **not** delete ordinary text files
that you saved elsewhere. Delete those documents separately only if that is
your intention.

The Notepad has no remote account or its own server-side data to delete.
Clearing local data does not delete records held by an AI provider; manage
those records through the provider account and policies you chose.
