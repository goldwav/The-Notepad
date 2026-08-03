// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TheNotepad.Core;

namespace TheNotepad.Tests
{
    public static class DocumentEngineTestSuite
    {
        public static void Register(Action<string, Action> run)
        {
            if (run == null)
            {
                throw new ArgumentNullException("run");
            }

            run("file document identity and dirty state", DocumentIdentityAndDirtyState);
            run("save as and overwrite safety", SaveAsAndOverwriteSafety);
            run("UTF-8 and LF preservation", Utf8AndLfPreservation);
            run("UTF-8 BOM and CRLF preservation", Utf8BomAndCrLfPreservation);
            run("UTF-16 BOM preservation", Utf16BomPreservation);
            run("external file change protection", ExternalFileChangeProtection);
            run("invalid UTF-8 rejection", InvalidUtf8Rejection);
            run("recent files round trip", RecentFilesRoundTrip);
        }

        public static int RunAll()
        {
            int passed = 0;
            List<string> failures = new List<string>();
            Register(delegate (string name, Action test)
            {
                try
                {
                    test();
                    passed++;
                    Console.WriteLine("PASS  " + name);
                }
                catch (Exception exception)
                {
                    failures.Add(name + ": " + exception.Message);
                    Console.WriteLine("FAIL  " + name + ": " + exception.Message);
                }
            });

            if (failures.Count > 0)
            {
                throw new InvalidOperationException(
                    failures.Count + " document engine test(s) failed: " +
                    string.Join(" | ", failures.ToArray()));
            }

            return passed;
        }

        private static void DocumentIdentityAndDirtyState()
        {
            DocumentFileService service = new DocumentFileService();
            TextFileDocument document = service.CreateNew();

            True(!string.IsNullOrWhiteSpace(document.Id), "document has an identity");
            True(!document.HasFilePath, "new document has no path");
            Equal("Untitled", document.DisplayName, "untitled display name");
            True(!document.IsDirty, "blank document starts clean");

            document.Text = "hello\r\nworld";
            Equal("hello\nworld", document.Text, "editor text is normalized");
            True(document.IsDirty, "text edit marks the document dirty");
            Throws<InvalidOperationException>(
                delegate { service.Save(document); },
                "Save requires Save As for an untitled document");
        }

        private static void SaveAsAndOverwriteSafety()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string firstPath = System.IO.Path.Combine(directory, "first.txt");
                string occupiedPath = System.IO.Path.Combine(directory, "occupied.txt");
                File.WriteAllText(occupiedPath, "keep me");

                DocumentFileService service = new DocumentFileService();
                TextFileDocument document = service.CreateNew();
                string identity = document.Id;
                document.Text = "saved";
                service.SaveAs(document, firstPath);

                Equal(identity, document.Id, "Save As preserves document identity");
                Equal(System.IO.Path.GetFullPath(firstPath), document.FilePath, "Save As assigns path");
                True(!document.IsDirty, "successful Save As marks clean");
                Equal("saved", File.ReadAllText(firstPath), "Save As writes content");
                Equal(0, Directory.GetFiles(directory, "*.tmp-*").Length, "temporary files cleaned");

                TextFileDocument second = service.CreateNew();
                second.Text = "replacement";
                Throws<IOException>(
                    delegate { service.SaveAs(second, occupiedPath); },
                    "Save As does not overwrite by default");
                Equal("keep me", File.ReadAllText(occupiedPath), "existing file remains unchanged");

                service.SaveAs(second, occupiedPath, true);
                Equal("replacement", File.ReadAllText(occupiedPath), "confirmed overwrite succeeds");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void Utf8AndLfPreservation()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string path = System.IO.Path.Combine(directory, "utf8-lf.txt");
                UTF8Encoding utf8 = new UTF8Encoding(false, true);
                File.WriteAllBytes(path, utf8.GetBytes("alpha\nbravo\n"));

                DocumentFileService service = new DocumentFileService();
                TextFileDocument document = service.Open(path);
                Equal(TextFileEncodingKind.Utf8, document.EncodingKind, "UTF-8 without BOM detected");
                Equal(DocumentLineEnding.Lf, document.LineEnding, "LF detected");
                Equal("alpha\nbravo\n", document.Text, "LF editor text");
                True(!document.IsDirty, "opened document starts clean");

                document.Text = document.Text + "charlie\n";
                service.Save(document);
                byte[] saved = File.ReadAllBytes(path);
                True(!StartsWith(saved, new byte[] { 0xEF, 0xBB, 0xBF }), "BOM is not introduced");
                string decoded = utf8.GetString(saved);
                True(decoded.IndexOf('\r') < 0, "LF is preserved");
                True(!document.IsDirty, "successful save marks clean");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void Utf8BomAndCrLfPreservation()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string path = System.IO.Path.Combine(directory, "utf8-bom-crlf.txt");
                byte[] content = new UTF8Encoding(false, true).GetBytes("one\r\ntwo\r\n");
                File.WriteAllBytes(path, Combine(new byte[] { 0xEF, 0xBB, 0xBF }, content));

                DocumentFileService service = new DocumentFileService();
                TextFileDocument document = service.Open(path);
                Equal(TextFileEncodingKind.Utf8WithBom, document.EncodingKind, "UTF-8 BOM detected");
                Equal(DocumentLineEnding.CrLf, document.LineEnding, "CRLF detected");
                Equal("one\ntwo\n", document.Text, "editor receives normalized newlines");

                document.Text = document.Text + "three\n";
                service.Save(document);
                byte[] saved = File.ReadAllBytes(path);
                True(StartsWith(saved, new byte[] { 0xEF, 0xBB, 0xBF }), "UTF-8 BOM preserved");
                string decoded = new UTF8Encoding(false, true).GetString(saved, 3, saved.Length - 3);
                Equal("one\r\ntwo\r\nthree\r\n", decoded, "CRLF preserved");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void Utf16BomPreservation()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                AssertUtf16RoundTrip(
                    directory,
                    "utf16-le.txt",
                    new UnicodeEncoding(false, false, true),
                    new byte[] { 0xFF, 0xFE },
                    TextFileEncodingKind.Utf16LittleEndian);
                AssertUtf16RoundTrip(
                    directory,
                    "utf16-be.txt",
                    new UnicodeEncoding(true, false, true),
                    new byte[] { 0xFE, 0xFF },
                    TextFileEncodingKind.Utf16BigEndian);
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void ExternalFileChangeProtection()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string path = System.IO.Path.Combine(directory, "shared.txt");
                File.WriteAllText(path, "original", new UTF8Encoding(false));
                DocumentFileService service = new DocumentFileService();
                TextFileDocument document = service.Open(path);

                File.WriteAllText(path, "external", new UTF8Encoding(false));
                document.Text = "local";
                True(service.HasChangedOnDisk(document), "external edit is detected");
                Throws<DocumentChangedOnDiskException>(
                    delegate { service.Save(document); },
                    "save refuses to overwrite an external edit");
                Equal("external", File.ReadAllText(path), "external edit remains intact");
                True(document.IsDirty, "failed save leaves local document dirty");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void InvalidUtf8Rejection()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string path = System.IO.Path.Combine(directory, "invalid.txt");
                File.WriteAllBytes(path, new byte[] { 0xC3, 0x28 });
                DocumentFileService service = new DocumentFileService();
                Throws<UnsupportedTextEncodingException>(
                    delegate { service.Open(path); },
                    "invalid UTF-8 is rejected rather than silently replaced");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void RecentFilesRoundTrip()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string storePath = System.IO.Path.Combine(directory, "recent.json");
                string first = System.IO.Path.Combine(directory, "first.txt");
                string second = System.IO.Path.Combine(directory, "second.txt");
                string third = System.IO.Path.Combine(directory, "third.txt");

                RecentFilesList list = new RecentFilesList();
                list.Capacity = 2;
                list.Touch(first, new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc));
                list.Touch(second, new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));
                list.Touch(first.ToUpperInvariant(), new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
                list.Touch(third, new DateTime(2026, 1, 1, 13, 0, 0, DateTimeKind.Utc));

                Equal(2, list.Items.Count, "recent list honors capacity");
                Equal(System.IO.Path.GetFullPath(third), list.Items[0].FilePath, "newest file first");
                Equal(System.IO.Path.GetFullPath(first.ToUpperInvariant()), list.Items[1].FilePath, "touch deduplicates paths");

                RecentFilesStore store = new RecentFilesStore(storePath);
                store.Save(list);
                RecentFilesList loaded = store.Load();
                Equal(2, loaded.Items.Count, "recent files round trip");
                Equal("third.txt", loaded.Items[0].DisplayName, "recent display name");
                True(loaded.Remove(first), "recent item can be removed");
                Equal(1, loaded.Items.Count, "remove updates list");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void AssertUtf16RoundTrip(
            string directory,
            string fileName,
            Encoding encoding,
            byte[] preamble,
            TextFileEncodingKind expectedKind)
        {
            string path = System.IO.Path.Combine(directory, fileName);
            File.WriteAllBytes(path, Combine(preamble, encoding.GetBytes("snowman \u2603\n")));
            DocumentFileService service = new DocumentFileService();
            TextFileDocument document = service.Open(path);
            Equal(expectedKind, document.EncodingKind, fileName + " encoding detected");
            Equal(DocumentLineEnding.Lf, document.LineEnding, fileName + " newline detected");
            document.Text = document.Text + "done\n";
            service.Save(document);
            byte[] saved = File.ReadAllBytes(path);
            True(StartsWith(saved, preamble), fileName + " BOM preserved");
            string decoded = encoding.GetString(saved, preamble.Length, saved.Length - preamble.Length);
            Equal("snowman \u2603\ndone\n", decoded, fileName + " text preserved");
        }

        private static byte[] Combine(byte[] first, byte[] second)
        {
            byte[] result = new byte[first.Length + second.Length];
            Buffer.BlockCopy(first, 0, result, 0, first.Length);
            Buffer.BlockCopy(second, 0, result, first.Length, second.Length);
            return result;
        }

        private static bool StartsWith(byte[] value, byte[] prefix)
        {
            if (value.Length < prefix.Length)
            {
                return false;
            }

            for (int index = 0; index < prefix.Length; index++)
            {
                if (value[index] != prefix[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static string CreateTemporaryDirectory()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "TheNotepadDocumentTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void DeleteTemporaryDirectory(string path)
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }

        private static void Throws<T>(Action action, string message)
            where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }

            throw new InvalidOperationException(message);
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void Equal<T>(T expected, T actual, string message)
        {
            if (!object.Equals(expected, actual))
            {
                throw new InvalidOperationException(
                    message + " (expected " + expected + ", actual " + actual + ")");
            }
        }
    }
}
