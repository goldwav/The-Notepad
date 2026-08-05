THE NOTEPAD __VERSION__
Portable Windows build

This archive has no installer. Keep its files together, then run:

  TheNotepad.exe

The build is framework-dependent and currently targets Windows with
.NET Framework 4.8 or later. The final minimum supported Windows and .NET
versions must still be confirmed on clean machines before public release.

Authenticode status when packaged: __SIGNATURE_STATUS__

If this build is unsigned, Windows may display a reputation warning. Verify the
ZIP against SHA256SUMS.txt from the same release directory before opening it.
A matching checksum proves file integrity; it does not identify the publisher.

The portable package does not install a background updater, register file
associations, or add itself to Windows startup. Application recovery data is
stored under:

  %LOCALAPPDATA%\TheNotepad

The AI assistant is optional and requires your own OpenAI, Anthropic, or
OpenRouter API key. Nothing is sent while you edit. When you press Send, the
current selection—or full note when nothing is selected—and your instruction
are sent to the configured provider. API keys are protected for the current
Windows user. Read PRIVACY.md and SECURITY.md before sending sensitive text.

The Notepad is free and open-source software licensed under the Mozilla Public
License 2.0. See LICENSE in this archive.

Corresponding Source Code for this build is available at:

  __SOURCE_REVISION_URL__

Project repository:

  __SOURCE_REPOSITORY_URL__
