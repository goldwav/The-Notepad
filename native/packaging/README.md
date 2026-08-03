# Release packaging

This directory contains the source templates for local release artifacts. The
scripts deliberately separate a usable portable ZIP from an **unsigned**
development MSIX.

No script publishes files, uploads data, creates certificates, or changes the
Windows trust store.

## Portable ZIP

From the repository root:

```powershell
.\scripts\package-portable.ps1 `
  -Version 0.1.0-alpha.1 `
  -Channel alpha
```

The script builds and tests the application, then creates:

```text
native\artifacts\release\0.1.0-alpha.1\
  TheNotepad-0.1.0-alpha.1-win-anycpu-portable.zip
  TheNotepad-0.1.0-alpha.1-release-manifest.json
  SHA256SUMS.txt
```

Validate a completed directory independently:

```powershell
.\scripts\verify-release.ps1 `
  -ReleaseDirectory .\native\artifacts\release\0.1.0-alpha.1
```

The ZIP is framework-dependent and currently stages the output of the inbox-
compiler compatibility build (`native\build.ps1`), not the .NET 10 SDK output.
Its provisional runtime floor is Windows with .NET Framework 4.8 or later.
Choose and document the final public-package runtime, then confirm its minimum
Windows and .NET versions on clean virtual machines before release.

The script records the executable's actual Authenticode state. At present that
state is `NotSigned`; the ZIP filename does not imply trust or certification.

## Unsigned MSIX skeleton

Create and inspect an unpacked staging directory:

```powershell
.\scripts\package-msix-unsigned.ps1 `
  -PackageVersion 0.1.0.0 `
  -StageOnly
```

Create an unsigned `.msix` when the Windows SDK `MakeAppx.exe` is available:

```powershell
.\scripts\package-msix-unsigned.ps1 `
  -PackageVersion 0.1.0.0
```

The output is intentionally named `*-unsigned.msix`, and its adjacent metadata
states that it is not ready for ordinary installation or Store submission.
The default publisher and package identity are development placeholders.

### External gates before shipping MSIX

Sideloaded public distribution requires work outside this repository:

1. Obtain a code-signing certificate whose subject exactly matches the final
   manifest `Publisher`, and keep its private key in protected signing
   infrastructure.
2. Sign the final package with the Windows SDK `SignTool`, use an approved
   timestamp service, and verify the signature on a clean machine.
3. Replace the placeholder identity and publisher with the reserved identity
   from Microsoft Partner Center for a Store release.
4. Produce the Store submission artifact required by Partner Center, complete
   listing, privacy, support, age-rating, and policy declarations, and pass
   certification.
5. Run Windows App Certification Kit checks and clean-machine install, update,
   repair, and uninstall tests.

Portable executable signing is also recommended. An unsigned portable build can
trigger Windows reputation warnings even when its SHA-256 checksum is correct.

## Source files

- `portable\README.txt` is rendered into each portable ZIP.
- the authoritative repository-level `LICENSE` is copied into every staged
  portable ZIP and MSIX directory;
- `msix\AppxManifest.template.xml` is the classic desktop package skeleton;
- `release-manifest.schema.json` documents the generated release manifest.

These templates are packaging inputs. Generated packages remain under
`native\artifacts` and should not be treated as source.
