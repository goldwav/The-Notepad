// SPDX-License-Identifier: MPL-2.0
using System;
using System.ComponentModel;
using System.IO;
using TheNotepad.Core;

namespace TheNotepad.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Run("default session", DefaultSession);
            Run("open-tab schema migration", OpenTabSchemaMigration);
            Run("empty session normalization", EmptySessionNormalization);
            Run("note and sticky categories", NoteAndStickyCategories);
            Run("legacy category migration", LegacyCategoryMigration);
            Run("shared note model", SharedNoteModel);
            Run("recovery round trip", RecoveryRoundTrip);
            Run("corrupt recovery fallback", CorruptRecoveryFallback);
            Run("desktop placement recovery", DesktopPlacementRecovery);
            RecoveryPerformanceTestSuite.Register(Run);
            DocumentEngineTestSuite.Register(Run);
            AiTestSuite.Register(Run);

            Console.WriteLine();
            Console.WriteLine("{0} passed, {1} failed", _passed, _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception exception)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name + ": " + exception.Message);
            }
        }

        private static void DefaultSession()
        {
            AppSession session = AppSession.CreateDefault();
            Equal(AppSession.CurrentSchemaVersion, session.SchemaVersion, "schema version");
            Equal(1, session.Notes.Count, "first-run note count");

            NoteDocument note = session.Notes[0];
            Equal(note.Id, session.SelectedNoteId, "blank note is selected");
            Equal("Untitled", note.Title, "blank note title");
            Equal(string.Empty, note.Body, "blank note body");
            Equal(string.Empty, note.FilePath, "blank note has no file path");
            True(!note.IsSticky, "first-run note is regular");
            True(!note.IsVisible, "first-run note does not open on the desktop");
            True(!note.IsPinned, "first-run note is not topmost");
            True(!note.IsDirty, "blank first-run note starts clean");
            True(note.IsOpen, "blank first-run note has an editor tab");
            Equal(0, note.TabOrder, "blank note is first tab");
        }

        private static void NoteAndStickyCategories()
        {
            AppSession session = AppSession.CreateDefault();
            NoteDocument regular = session.Notes[0];
            regular.IsVisible = true;

            NoteDocument sticky = new NoteDocument();
            sticky.Id = "hidden-sticky";
            sticky.IsSticky = true;
            sticky.IsVisible = false;
            session.Notes.Add(sticky);

            True(!regular.IsSticky, "desktop visibility does not turn a regular note into a sticky");
            True(sticky.IsSticky, "hidden sticky keeps sticky identity");
            True(!sticky.IsVisible, "sticky visibility is independent from category");

            int notes = 0;
            int stickies = 0;
            for (int index = 0; index < session.Notes.Count; index++)
            {
                if (session.Notes[index].IsSticky)
                {
                    stickies++;
                }
                else
                {
                    notes++;
                }
            }

            Equal(1, notes, "Notes category uses IsSticky false");
            Equal(1, stickies, "Stickies category uses IsSticky true");
        }

        private static void LegacyCategoryMigration()
        {
            AppSession session = new AppSession();
            session.SchemaVersion = 0;

            NoteDocument seededNote = new NoteDocument();
            seededNote.Id = "sprint";
            seededNote.IsVisible = true;
            session.Notes.Add(seededNote);

            NoteDocument hiddenLegacySticky = new NoteDocument();
            hiddenLegacySticky.Id = "user-created";
            hiddenLegacySticky.IsVisible = false;
            hiddenLegacySticky.Body = "Recovered sticky text";
            session.Notes.Add(hiddenLegacySticky);

            session.SelectedNoteId = seededNote.Id;
            session.Normalize();

            True(!seededNote.IsSticky, "legacy seeded note stays a note");
            True(!seededNote.IsVisible, "legacy seeded note leaves the desktop");
            True(hiddenLegacySticky.IsSticky, "legacy user-created item stays a sticky");
            True(seededNote.IsOpen, "legacy selected note becomes the open tab");
            True(!hiddenLegacySticky.IsOpen, "non-selected legacy note stays out of the tab strip");
            True(hiddenLegacySticky.IsDirty, "unsaved legacy body remains recoverable");
            Equal(AppSession.CurrentSchemaVersion, session.SchemaVersion, "schema version");
        }

        private static void OpenTabSchemaMigration()
        {
            AppSession session = new AppSession();
            session.SchemaVersion = 2;

            NoteDocument recovered = new NoteDocument();
            recovered.Id = "recovered";
            recovered.Title = "Recovered";
            recovered.Body = "Unsaved text";
            recovered.IsOpen = true;
            recovered.TabOrder = 99;
            session.Notes.Add(recovered);

            NoteDocument selected = new NoteDocument();
            selected.Id = "selected";
            selected.Title = "Selected";
            selected.Body = string.Empty;
            selected.IsOpen = false;
            selected.TabOrder = 99;
            session.Notes.Add(selected);

            NoteDocument saved = new NoteDocument();
            saved.Id = "saved";
            saved.FilePath = "C:\\notes\\saved.txt";
            saved.Body = "Saved text";
            saved.IsDirty = true;
            session.Notes.Add(saved);

            session.SelectedNoteId = selected.Id;
            session.Normalize();

            True(!recovered.IsOpen, "schema migration closes non-selected legacy tab");
            True(selected.IsOpen, "schema migration opens selected legacy tab");
            True(!saved.IsOpen, "saved non-selected note stays closed");
            Equal(0, recovered.TabOrder, "first legacy tab order normalized");
            Equal(1, selected.TabOrder, "selected legacy tab order normalized");
            Equal(2, saved.TabOrder, "last legacy tab order normalized");
            True(recovered.IsDirty, "unsaved recovered text is dirty");
            True(!selected.IsDirty, "blank untitled note stays clean");
            True(!saved.IsDirty, "file-backed legacy note is not marked dirty without evidence");
            Equal(AppSession.CurrentSchemaVersion, session.SchemaVersion, "schema upgraded");
        }

        private static void EmptySessionNormalization()
        {
            AppSession session = new AppSession();
            session.SchemaVersion = 2;
            session.SelectedNoteId = "missing";
            session.Normalize();

            Equal(1, session.Notes.Count, "empty session receives one blank note");
            NoteDocument note = session.Notes[0];
            True(!note.IsSticky, "normalized blank note is regular");
            True(!note.IsVisible, "normalized blank note creates no desktop window");
            True(note.IsOpen, "normalized blank note is open");
            Equal(note.Id, session.SelectedNoteId, "normalized blank note is selected");
        }

        private static void SharedNoteModel()
        {
            NoteDocument note = new NoteDocument();
            int bodyNotifications = 0;
            note.PropertyChanged += delegate (object sender, PropertyChangedEventArgs args)
            {
                if (args.PropertyName == "Body")
                {
                    bodyNotifications++;
                }
            };

            NoteDocument editorReference = note;
            NoteDocument stickyReference = note;
            stickyReference.Body = "Edited on desktop";

            Equal("Edited on desktop", editorReference.Body, "editor sees desktop edit");
            Equal(1, bodyNotifications, "single body notification");
        }

        private static void RecoveryRoundTrip()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string path = System.IO.Path.Combine(directory, "session.json");
                RecoveryStore store = new RecoveryStore(path);
                AppSession session = AppSession.CreateDefault();
                NoteDocument note = session.Notes[0];
                note.Body = "One source of truth";
                note.IsSticky = true;
                note.IsVisible = false;
                note.IsDirty = true;
                note.IsOpen = true;
                note.TabOrder = 3;
                note.FilePath = "C:\\notes\\round-trip.txt";
                note.EncodingKind = TextFileEncodingKind.Utf8WithBom;
                note.LineEnding = DocumentLineEnding.Lf;
                note.SourceLength = 42;
                note.SourceLastWriteUtcTicks = 123456;
                note.SourceSha256 = "ABC123";
                note.Left = 840;
                note.Top = 140;
                note.Width = 310;
                note.Height = 260;
                store.Save(session);

                AppSession loaded = store.Load();
                NoteDocument restored = loaded.FindById(note.Id);
                Equal("One source of truth", restored.Body, "body round trip");
                True(restored.IsSticky, "sticky identity round trip");
                True(!restored.IsVisible, "hidden sticky state round trip");
                True(restored.IsDirty, "dirty recovery state round trip");
                True(restored.IsOpen, "open tab state round trip");
                Equal(3, restored.TabOrder, "tab order round trip");
                Equal("C:\\notes\\round-trip.txt", restored.FilePath, "file path round trip");
                Equal(TextFileEncodingKind.Utf8WithBom, restored.EncodingKind, "encoding round trip");
                Equal(DocumentLineEnding.Lf, restored.LineEnding, "line ending round trip");
                Equal(42L, restored.SourceLength, "source length round trip");
                Equal(123456L, restored.SourceLastWriteUtcTicks, "source timestamp round trip");
                Equal("ABC123", restored.SourceSha256, "source hash round trip");
                Equal(840.0, restored.Left, "left round trip");
                Equal(260.0, restored.Height, "height round trip");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void CorruptRecoveryFallback()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                string path = System.IO.Path.Combine(directory, "session.json");
                File.WriteAllText(path, "{ this is not valid json");
                RecoveryStore store = new RecoveryStore(path);
                AppSession session = store.Load();

                Equal(1, session.Notes.Count, "fallback session");
                True(!session.Notes[0].IsSticky, "fallback note is regular");
                True(!session.Notes[0].IsVisible, "fallback creates no desktop sticky");
                True(session.Notes[0].IsOpen, "fallback note has an editor tab");
                string[] corruptCopies = Directory.GetFiles(directory, "session.json.corrupt-*");
                Equal(1, corruptCopies.Length, "preserved corrupt recovery");
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        private static void DesktopPlacementRecovery()
        {
            NoteDocument note = new NoteDocument();
            note.Left = 9000;
            note.Top = -800;
            note.Width = 1000;
            note.Height = 20;

            PlacementRecovery.ClampToVisibleDesktop(note, new DesktopBounds(-1920, 0, 3840, 1040));

            True(note.Left >= -1920, "left is visible");
            True(note.Left + note.Width <= 1920, "right is visible");
            True(note.Top >= 0, "top is visible");
            True(note.Top + note.Height <= 1040, "bottom is visible");
            True(note.Height >= 160, "minimum height");
        }

        private static string CreateTemporaryDirectory()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "TheNotepadTests-" + Guid.NewGuid().ToString("N"));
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
