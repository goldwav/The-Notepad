# Performance benchmarks

The file-open benchmark measures the text file engine in isolation. It creates
temporary UTF-8 files with LF line endings at exactly 1 MiB, 10 MiB, and
100 MiB, opens each through `DocumentFileService.Open`, verifies the decoded
character count and file format, and removes the temporary data.

## Run

From the repository root:

```powershell
dotnet run --configuration Release --project .\native\benchmarks\TheNotepad.Benchmarks.csproj
```

The JSON result is printed to the console. Add `--output` to also save a
timestamped report under `native\artifacts\benchmarks`:

```powershell
dotnet run --configuration Release --project .\native\benchmarks\TheNotepad.Benchmarks.csproj -- --output
```

The project uses only the .NET runtime and references the production Core
project directly.

## What the numbers mean

- `openElapsedMilliseconds` measures the synchronous
  `DocumentFileService.Open` call. It includes reading the file, strict UTF-8
  decoding, line-ending detection, text normalization, and the file-change
  hash.
- `workingSetDeltaBytes` is the process working-set value immediately after
  open minus the value immediately before it. It is useful for spotting large
  regressions, but it is not a precise allocation count and may vary between
  runs.
- `openThroughputMiBPerSecond` is based on file size divided by open elapsed
  time.
- File generation, validation, JSON serialization, and cleanup are outside the
  timed interval.

Run the Release benchmark more than once on an otherwise idle machine, and
compare results from the same hardware and power profile. The first result may
include additional runtime warm-up. Keep the generated report with release QA
evidence when evaluating a performance change.

## Not measured: time to first editable UI

These results are file-engine parse time, not the user-visible time until a
document can be edited. This console benchmark does not start WPF, construct the
editor, copy text into a text control, perform layout and rendering, restore
window state, or wait for the input queue.

Time to first editable UI needs a separate installed-app measurement. Start the
packaged application with a known file, capture the interval from process launch
until the editor is visible, focused, and accepts a sentinel keystroke, and
report that result separately from this benchmark.
