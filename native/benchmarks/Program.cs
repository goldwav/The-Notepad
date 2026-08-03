// SPDX-License-Identifier: MPL-2.0
using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using TheNotepad.Core;

namespace TheNotepad.Benchmarks;

internal static class Program
{
    private const string TemporaryDirectoryPrefix = "TheNotepad-Benchmarks-";
    private static readonly int[] SizesInMebibytes = { 1, 10, 100 };

    public static int Main(string[] args)
    {
        if (!TryParseArguments(args, out bool writeOutput))
        {
            return 2;
        }

        string temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            TemporaryDirectoryPrefix + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(temporaryDirectory);
            BenchmarkReport report = RunBenchmarks(temporaryDirectory);
            string json = JsonSerializer.Serialize(
                report,
                BenchmarkJsonContext.Default.BenchmarkReport);

            Console.WriteLine(json);

            if (writeOutput)
            {
                string outputPath = WriteReport(json);
                Console.Error.WriteLine("Report: " + outputPath);
            }

            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("Benchmark failed: " + exception.Message);
            return 1;
        }
        finally
        {
            DeleteTemporaryDirectory(temporaryDirectory);
        }
    }

    private static bool TryParseArguments(string[] args, out bool writeOutput)
    {
        writeOutput = false;

        foreach (string argument in args)
        {
            if (string.Equals(argument, "--output", StringComparison.OrdinalIgnoreCase))
            {
                writeOutput = true;
                continue;
            }

            if (string.Equals(argument, "--help", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(argument, "-h", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(
                    "Usage: dotnet run --project native/benchmarks/TheNotepad.Benchmarks.csproj " +
                    "[--output]");
                return false;
            }

            Console.Error.WriteLine("Unknown argument: " + argument);
            return false;
        }

        return true;
    }

    private static BenchmarkReport RunBenchmarks(string temporaryDirectory)
    {
        var results = new List<BenchmarkResult>(SizesInMebibytes.Length);
        var service = new DocumentFileService();

        foreach (int sizeInMebibytes in SizesInMebibytes)
        {
            long sizeInBytes = checked(sizeInMebibytes * 1024L * 1024L);
            string path = Path.Combine(
                temporaryDirectory,
                "utf8-lf-" + sizeInMebibytes + "mib.txt");
            WriteUtf8LfFile(path, sizeInBytes);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            using Process process = Process.GetCurrentProcess();
            process.Refresh();
            long workingSetBefore = process.WorkingSet64;

            Stopwatch stopwatch = Stopwatch.StartNew();
            TextFileDocument document = service.Open(path);
            stopwatch.Stop();

            process.Refresh();
            long workingSetAfter = process.WorkingSet64;

            ValidateDocument(document, sizeInBytes, path);

            double elapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
            results.Add(new BenchmarkResult(
                sizeInMebibytes,
                sizeInBytes,
                document.Text.Length,
                Math.Round(elapsedMilliseconds, 3),
                workingSetAfter - workingSetBefore,
                elapsedMilliseconds <= 0
                    ? 0
                    : Math.Round(
                        sizeInMebibytes / (elapsedMilliseconds / 1000d),
                        2)));
        }

        return new BenchmarkReport(
            DateTimeOffset.UtcNow,
            Environment.Version.ToString(),
            RuntimeInformation.FrameworkDescription,
            RuntimeInformation.OSDescription,
            RuntimeInformation.OSArchitecture.ToString(),
            RuntimeInformation.ProcessArchitecture.ToString(),
            Environment.ProcessorCount,
            GCSettings.IsServerGC,
            results);
    }

    private static void WriteUtf8LfFile(string path, long sizeInBytes)
    {
        const int lineWidth = 80;
        byte[] buffer = new byte[64 * 1024];
        long position = 0;

        using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            buffer.Length,
            FileOptions.SequentialScan);

        while (position < sizeInBytes)
        {
            int count = (int)Math.Min(buffer.Length, sizeInBytes - position);
            for (int index = 0; index < count; index++)
            {
                long absolutePosition = position + index;
                buffer[index] = absolutePosition % (lineWidth + 1) == lineWidth
                    ? (byte)'\n'
                    : (byte)('a' + (absolutePosition % 26));
            }

            if (position + count == sizeInBytes)
            {
                buffer[count - 1] = (byte)'\n';
            }

            stream.Write(buffer, 0, count);
            position += count;
        }
    }

    private static void ValidateDocument(
        TextFileDocument document,
        long expectedCharacterCount,
        string path)
    {
        if ((long)document.Text.Length != expectedCharacterCount)
        {
            throw new InvalidDataException(
                "Character count mismatch for " + path +
                ". Expected " + expectedCharacterCount +
                ", received " + document.Text.Length + ".");
        }

        if (document.EncodingKind != TextFileEncodingKind.Utf8)
        {
            throw new InvalidDataException("Encoding detection failed for " + path + ".");
        }

        if (document.LineEnding != DocumentLineEnding.Lf ||
            document.Text.IndexOf('\r') >= 0)
        {
            throw new InvalidDataException("LF line-ending validation failed for " + path + ".");
        }
    }

    private static string WriteReport(string json)
    {
        string nativeRoot = FindNativeRoot();
        string outputDirectory = Path.Combine(
            nativeRoot,
            "artifacts",
            "benchmarks");
        Directory.CreateDirectory(outputDirectory);

        string outputPath = Path.Combine(
            outputDirectory,
            "file-open-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "Z.json");
        File.WriteAllText(outputPath, json + Environment.NewLine);
        return outputPath;
    }

    private static string FindNativeRoot()
    {
        string? fromWorkingDirectory = FindNativeRootFrom(
            Directory.GetCurrentDirectory());
        if (fromWorkingDirectory != null)
        {
            return fromWorkingDirectory;
        }

        string? fromApplicationDirectory = FindNativeRootFrom(
            AppContext.BaseDirectory);
        if (fromApplicationDirectory != null)
        {
            return fromApplicationDirectory;
        }

        throw new DirectoryNotFoundException(
            "Could not locate native/src/Core/TheNotepad.Core.csproj.");
    }

    private static string? FindNativeRootFrom(string startDirectory)
    {
        DirectoryInfo? directory = new DirectoryInfo(
            Path.GetFullPath(startDirectory));

        while (directory != null)
        {
            string directCandidate = Path.Combine(
                directory.FullName,
                "src",
                "Core",
                "TheNotepad.Core.csproj");
            if (File.Exists(directCandidate))
            {
                return directory.FullName;
            }

            string nestedCandidate = Path.Combine(
                directory.FullName,
                "native",
                "src",
                "Core",
                "TheNotepad.Core.csproj");
            if (File.Exists(nestedCandidate))
            {
                return Path.Combine(directory.FullName, "native");
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static void DeleteTemporaryDirectory(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            string fullPath = Path.GetFullPath(path);
            string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
            string name = Path.GetFileName(
                fullPath.TrimEnd(Path.DirectorySeparatorChar));
            bool isUnderTemporaryRoot = fullPath.StartsWith(
                temporaryRoot.TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);

            if (!isUnderTemporaryRoot ||
                !name.StartsWith(
                    TemporaryDirectoryPrefix,
                    StringComparison.Ordinal))
            {
                Console.Error.WriteLine(
                    "Temporary benchmark data was not removed because its path was unexpected: " +
                    fullPath);
                return;
            }

            Directory.Delete(fullPath, true);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                "Could not remove temporary benchmark data: " + exception.Message);
        }
    }
}

internal sealed record BenchmarkReport(
    DateTimeOffset TimestampUtc,
    string RuntimeVersion,
    string Framework,
    string OperatingSystem,
    string OperatingSystemArchitecture,
    string ProcessArchitecture,
    int LogicalProcessorCount,
    bool ServerGarbageCollection,
    IReadOnlyList<BenchmarkResult> Results);

internal sealed record BenchmarkResult(
    int SizeMiB,
    long FileBytes,
    long CharacterCount,
    double OpenElapsedMilliseconds,
    long WorkingSetDeltaBytes,
    double OpenThroughputMiBPerSecond);

[JsonSerializable(typeof(BenchmarkReport))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true)]
internal sealed partial class BenchmarkJsonContext : JsonSerializerContext
{
}
