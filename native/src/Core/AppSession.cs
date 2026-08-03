// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace TheNotepad.Core
{
    [DataContract]
    public sealed class AppSession
    {
        public const int CurrentSchemaVersion = 3;

        public AppSession()
        {
            Notes = new List<NoteDocument>();
            SelectedNoteId = string.Empty;
            SchemaVersion = CurrentSchemaVersion;
        }

        [DataMember(Order = 1)]
        public List<NoteDocument> Notes { get; set; }

        [DataMember(Order = 2)]
        public string SelectedNoteId { get; set; }

        [DataMember(Order = 3)]
        public bool NavigatorCollapsed { get; set; }

        [DataMember(Order = 4)]
        public int SchemaVersion { get; set; }

        public static AppSession CreateDefault()
        {
            AppSession session = new AppSession();
            NoteDocument note = NewNote(
                Guid.NewGuid().ToString("N"),
                "Untitled",
                string.Empty,
                "slate",
                false,
                false);
            note.IsOpen = true;
            note.TabOrder = 0;
            session.Notes.Add(note);
            session.SelectedNoteId = note.Id;
            return session;
        }

        public void Normalize()
        {
            bool needsCategoryMigration = SchemaVersion < 1;
            bool needsSeedCategoryRepair = SchemaVersion < 2;
            bool needsTabMigration = SchemaVersion < 3;
            if (Notes == null)
            {
                Notes = new List<NoteDocument>();
            }

            for (int index = Notes.Count - 1; index >= 0; index--)
            {
                if (Notes[index] == null)
                {
                    Notes.RemoveAt(index);
                    continue;
                }

                Notes[index].Normalize();
                if (needsCategoryMigration)
                {
                    // Before schema 1 every user-created item was made through
                    // "New sticky". The seeded sprint note is the sole exception.
                    Notes[index].IsSticky =
                        !string.Equals(Notes[index].Id, "sprint", StringComparison.Ordinal);
                }

                if (needsSeedCategoryRepair &&
                    string.Equals(Notes[index].Id, "sprint", StringComparison.Ordinal))
                {
                    // The pre-category Show all action could accidentally mark
                    // the seeded regular note as desktop-visible.
                    Notes[index].IsSticky = false;
                    Notes[index].IsVisible = false;
                }

                if (needsTabMigration)
                {
                    Notes[index].IsOpen = string.Equals(
                        Notes[index].Id,
                        SelectedNoteId,
                        StringComparison.Ordinal);
                    Notes[index].TabOrder = index;
                    Notes[index].IsDirty = string.IsNullOrWhiteSpace(Notes[index].FilePath) &&
                        !string.IsNullOrEmpty(Notes[index].Body);
                }
            }

            SchemaVersion = CurrentSchemaVersion;

            if (Notes.Count == 0)
            {
                AppSession defaults = CreateDefault();
                Notes.AddRange(defaults.Notes);
                SelectedNoteId = defaults.SelectedNoteId;
            }

            if (FindById(SelectedNoteId) == null)
            {
                SelectedNoteId = Notes[0].Id;
            }

            NoteDocument selected = FindById(SelectedNoteId);
            if (selected != null)
            {
                selected.IsOpen = true;
            }

            int openCount = 0;
            for (int index = 0; index < Notes.Count; index++)
            {
                if (Notes[index].IsOpen)
                {
                    openCount++;
                }
            }

            if (openCount == 0 && Notes.Count > 0)
            {
                Notes[0].IsOpen = true;
                Notes[0].TabOrder = 0;
                SelectedNoteId = Notes[0].Id;
            }
        }

        public NoteDocument FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            for (int index = 0; index < Notes.Count; index++)
            {
                if (string.Equals(Notes[index].Id, id, StringComparison.Ordinal))
                {
                    return Notes[index];
                }
            }

            return null;
        }

        private static NoteDocument NewNote(
            string id,
            string title,
            string body,
            string tone,
            bool visible,
            bool pinned)
        {
            NoteDocument note = new NoteDocument();
            note.Id = id;
            note.Title = title;
            note.Body = body;
            note.Tone = tone;
            note.IsSticky = visible;
            note.IsVisible = visible;
            note.IsPinned = pinned;
            return note;
        }
    }
}
