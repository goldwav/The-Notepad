// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Runtime.Serialization.Json;

namespace TheNotepad.Core
{
    public sealed class RecoveryStore
    {
        private readonly string _path;
        private readonly DataContractJsonSerializer _serializer;

        public RecoveryStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A recovery path is required.", "path");
            }

            _path = path;
            _serializer = new DataContractJsonSerializer(typeof(AppSession));
        }

        public string Path
        {
            get { return _path; }
        }

        public static string GetDefaultPath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(root, "TheNotepad", "recovery", "session.json");
        }

        public AppSession Load()
        {
            if (!File.Exists(_path))
            {
                return AppSession.CreateDefault();
            }

            try
            {
                using (FileStream stream = File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    AppSession session = _serializer.ReadObject(stream) as AppSession;
                    if (session == null)
                    {
                        return AppSession.CreateDefault();
                    }

                    session.Normalize();
                    return session;
                }
            }
            catch
            {
                PreserveCorruptRecoveryFile();
                return AppSession.CreateDefault();
            }
        }

        public void Save(AppSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            AppSession recoverySnapshot = CreateRecoverySnapshot(session);
            string directory = System.IO.Path.GetDirectoryName(_path);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = _path + ".tmp-" + Guid.NewGuid().ToString("N");
            string backupPath = _path + ".bak";

            try
            {
                using (FileStream stream = File.Open(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    _serializer.WriteObject(stream, recoverySnapshot);
                    stream.Flush(true);
                }

                if (File.Exists(_path))
                {
                    try
                    {
                        File.Replace(temporaryPath, _path, backupPath, true);
                        if (File.Exists(backupPath))
                        {
                            File.Delete(backupPath);
                        }
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(temporaryPath, _path, true);
                        File.Delete(temporaryPath);
                    }
                    catch (IOException)
                    {
                        File.Copy(temporaryPath, _path, true);
                        File.Delete(temporaryPath);
                    }
                }
                else
                {
                    File.Move(temporaryPath, _path);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        private static AppSession CreateRecoverySnapshot(AppSession session)
        {
            AppSession snapshot = new AppSession();
            snapshot.Notes.Clear();
            snapshot.SelectedNoteId = session.SelectedNoteId;
            snapshot.NavigatorCollapsed = session.NavigatorCollapsed;
            snapshot.SchemaVersion = session.SchemaVersion;

            if (session.Notes != null)
            {
                for (int index = 0; index < session.Notes.Count; index++)
                {
                    snapshot.Notes.Add(CloneNote(session.Notes[index]));
                }
            }

            snapshot.Normalize();
            for (int index = 0; index < snapshot.Notes.Count; index++)
            {
                NoteDocument note = snapshot.Notes[index];
                if (!string.IsNullOrWhiteSpace(note.FilePath) && !note.IsDirty)
                {
                    DateTime updatedAtUtc = note.UpdatedAtUtc;
                    note.Body = null;
                    note.UpdatedAtUtc = updatedAtUtc;
                }
            }

            return snapshot;
        }

        private static NoteDocument CloneNote(NoteDocument source)
        {
            if (source == null)
            {
                return null;
            }

            NoteDocument clone = new NoteDocument();
            clone.Id = source.Id;
            clone.Title = source.Title;
            clone.Body = source.Body;
            clone.Tone = source.Tone;
            clone.IsSticky = source.IsSticky;
            clone.IsVisible = source.IsVisible;
            clone.IsPinned = source.IsPinned;
            clone.Left = source.Left;
            clone.Top = source.Top;
            clone.Width = source.Width;
            clone.Height = source.Height;
            clone.FilePath = source.FilePath;
            clone.EncodingKind = source.EncodingKind;
            clone.LineEnding = source.LineEnding;
            clone.IsDirty = source.IsDirty;
            clone.IsOpen = source.IsOpen;
            clone.TabOrder = source.TabOrder;
            clone.SourceLength = source.SourceLength;
            clone.SourceLastWriteUtcTicks = source.SourceLastWriteUtcTicks;
            clone.SourceSha256 = source.SourceSha256;
            clone.HasExternalConflict = source.HasExternalConflict;
            clone.UpdatedAtUtc = source.UpdatedAtUtc;
            return clone;
        }
        private void PreserveCorruptRecoveryFile()
        {
            try
            {
                string corruptPath = _path + ".corrupt-" + DateTime.UtcNow.Ticks;
                File.Copy(_path, corruptPath, true);
            }
            catch
            {
                // Loading must still recover into a clean session.
            }
        }
    }
}
