// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using TheNotepad.Core;

namespace TheNotepad.Tests
{
    public static class RecoveryPerformanceTestSuite
    {
        public static void Register(Action<string, Action> run)
        {
            if (run == null)
            {
                throw new ArgumentNullException("run");
            }

            run("clean file recovery omits body", CleanFileRecoveryOmitsBody);
            run("dirty file recovery preserves body", DirtyFileRecoveryPreservesBody);
            run("internal recovery preserves bodies", InternalRecoveryPreservesBodies);
            run("clean file recovery preserves metadata", CleanFileRecoveryPreservesMetadata);
        }

        private static void CleanFileRecoveryOmitsBody()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string recoveryPath = System.IO.Path.Combine(directory, "session.json");
                RecoveryStore store = new RecoveryStore(recoveryPath);
                AppSession session = SingleNoteSession();
                NoteDocument note = session.Notes[0];
                note.FilePath = "C:\\notes\\clean-file.txt";
                note.Body = "CLEAN_FILE_BODY_MUST_NOT_BE_SERIALIZED";
                note.IsDirty = false;
                DateTime originalUpdatedAtUtc = note.UpdatedAtUtc;

                store.Save(session);

                string serialized = File.ReadAllText(recoveryPath);
                True(
                    serialized.IndexOf("CLEAN_FILE_BODY_MUST_NOT_BE_SERIALIZED", StringComparison.Ordinal) < 0,
                    "clean file body content is absent");
                True(
                    serialized.IndexOf("\"Body\"", StringComparison.Ordinal) < 0,
                    "clean file Body member is omitted");
                Equal(
                    "CLEAN_FILE_BODY_MUST_NOT_BE_SERIALIZED",
                    note.Body,
                    "live document body is unchanged");
                Equal(originalUpdatedAtUtc, note.UpdatedAtUtc, "live update timestamp is unchanged");

                AppSession loaded = store.Load();
                Equal(string.Empty, loaded.Notes[0].Body, "omitted body loads as empty");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void DirtyFileRecoveryPreservesBody()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string recoveryPath = System.IO.Path.Combine(directory, "session.json");
                RecoveryStore store = new RecoveryStore(recoveryPath);
                AppSession session = SingleNoteSession();
                NoteDocument note = session.Notes[0];
                note.FilePath = "C:\\notes\\dirty-file.txt";
                note.Body = "Unsaved file-backed text";
                note.IsDirty = true;

                store.Save(session);
                AppSession loaded = store.Load();

                Equal("Unsaved file-backed text", loaded.Notes[0].Body, "dirty body round trip");
                True(loaded.Notes[0].IsDirty, "dirty state round trip");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void InternalRecoveryPreservesBodies()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string recoveryPath = System.IO.Path.Combine(directory, "session.json");
                RecoveryStore store = new RecoveryStore(recoveryPath);
                AppSession session = new AppSession();
                session.Notes.Clear();

                NoteDocument note = new NoteDocument();
                note.Id = "internal-note";
                note.Title = "Internal note";
                note.Body = "Internal note body";
                note.IsDirty = false;
                note.IsOpen = true;
                session.Notes.Add(note);

                NoteDocument sticky = new NoteDocument();
                sticky.Id = "internal-sticky";
                sticky.Title = "Internal sticky";
                sticky.Body = "Internal sticky body";
                sticky.IsSticky = true;
                sticky.IsVisible = true;
                sticky.IsDirty = false;
                session.Notes.Add(sticky);
                session.SelectedNoteId = note.Id;

                store.Save(session);
                AppSession loaded = store.Load();

                Equal("Internal note body", loaded.FindById(note.Id).Body, "internal note body");
                Equal("Internal sticky body", loaded.FindById(sticky.Id).Body, "internal sticky body");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void CleanFileRecoveryPreservesMetadata()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string recoveryPath = System.IO.Path.Combine(directory, "session.json");
                RecoveryStore store = new RecoveryStore(recoveryPath);
                AppSession session = SingleNoteSession();
                session.NavigatorCollapsed = true;
                NoteDocument note = session.Notes[0];
                note.Id = "metadata-note";
                note.Title = "metadata.txt";
                note.Body = "body reloaded from disk";
                note.Tone = "purple";
                note.IsSticky = false;
                note.IsVisible = false;
                note.IsPinned = true;
                note.Left = 321;
                note.Top = 123;
                note.Width = 456;
                note.Height = 234;
                note.FilePath = "C:\\notes\\metadata.txt";
                note.EncodingKind = TextFileEncodingKind.Utf16BigEndian;
                note.LineEnding = DocumentLineEnding.Lf;
                note.IsDirty = false;
                note.IsOpen = true;
                note.TabOrder = 7;
                note.SourceLength = 98765;
                note.SourceLastWriteUtcTicks = 638894521230000000L;
                note.SourceSha256 = "0123456789ABCDEF";
                note.HasExternalConflict = true;
                note.UpdatedAtUtc = new DateTime(2026, 7, 30, 12, 34, 56, DateTimeKind.Utc);
                session.SelectedNoteId = note.Id;

                store.Save(session);
                AppSession loaded = store.Load();
                NoteDocument restored = loaded.FindById(note.Id);

                Equal(note.Id, restored.Id, "id");
                Equal(note.Title, restored.Title, "title");
                Equal(string.Empty, restored.Body, "clean body omitted");
                Equal(note.Tone, restored.Tone, "tone");
                Equal(note.IsSticky, restored.IsSticky, "sticky category");
                Equal(note.IsVisible, restored.IsVisible, "desktop visibility");
                Equal(note.IsPinned, restored.IsPinned, "topmost state");
                Equal(note.Left, restored.Left, "left");
                Equal(note.Top, restored.Top, "top");
                Equal(note.Width, restored.Width, "width");
                Equal(note.Height, restored.Height, "height");
                Equal(note.UpdatedAtUtc, restored.UpdatedAtUtc, "updated timestamp");
                Equal(note.FilePath, restored.FilePath, "file path");
                Equal(note.EncodingKind, restored.EncodingKind, "encoding");
                Equal(note.LineEnding, restored.LineEnding, "line ending");
                Equal(note.IsDirty, restored.IsDirty, "dirty state");
                Equal(note.IsOpen, restored.IsOpen, "open state");
                Equal(note.TabOrder, restored.TabOrder, "tab order");
                Equal(note.SourceLength, restored.SourceLength, "source length");
                Equal(
                    note.SourceLastWriteUtcTicks,
                    restored.SourceLastWriteUtcTicks,
                    "source timestamp");
                Equal(note.SourceSha256, restored.SourceSha256, "source hash");
                Equal(note.HasExternalConflict, restored.HasExternalConflict, "conflict state");
                Equal(session.SelectedNoteId, loaded.SelectedNoteId, "selection");
                Equal(session.NavigatorCollapsed, loaded.NavigatorCollapsed, "navigator state");
                Equal(session.SchemaVersion, loaded.SchemaVersion, "schema");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static AppSession SingleNoteSession()
        {
            AppSession session = AppSession.CreateDefault();
            session.Notes[0].Id = "recovery-note";
            session.SelectedNoteId = session.Notes[0].Id;
            return session;
        }

        private static string CreateTemporaryDirectory()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "TheNotepadRecoveryTests-" + Guid.NewGuid().ToString("N"));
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
