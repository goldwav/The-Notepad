## User outcome

<!-- What user problem does this solve? -->

## Changes

<!-- Keep this focused. List the important behavior changes. -->

## Verification

- [ ] `dotnet build .\TheNotepad.sln -c Release` completes successfully
- [ ] The .NET 10 console test harness passes
- [ ] `.\native\build.ps1` compatibility check completes successfully
- [ ] Automated checks pass
- [ ] Affected Windows interactions were exercised manually
- [ ] UI changes include sanitized before/after screenshots
- [ ] Documentation was updated when behavior or limitations changed

Verification evidence:

<!-- Commands, scenarios, Windows version, and results. -->

## Risk review

- [ ] I considered note loss, corruption, and recovery behavior
- [ ] I did not add credentials, private note text, recovery data, or generated artifacts
- [ ] I considered keyboard and accessibility behavior
- [ ] Any new network access or persistence behavior is documented and user-controlled

Remaining limitations:

<!-- State known gaps honestly, or write "None known." -->
