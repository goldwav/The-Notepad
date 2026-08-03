// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TheNotepad.Core;

namespace TheNotepad.App
{
    internal sealed class DocumentNeedsFilePathException : InvalidOperationException
    {
        public DocumentNeedsFilePathException()
            : base("Choose a file name before saving this document.")
        {
        }
    }

    internal sealed class EditorWorkspace
    {
        private readonly AppSession _session;
        private readonly DocumentFileService _fileService;
        private readonly RecentFilesStore _recentStore;
        private readonly RecentFilesList _recentFiles;
        private readonly Dictionary<string, TextFileDocument> _runtimeDocuments;
        private readonly List<string> _closedDocumentIds;

        public EditorWorkspace(AppSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            _session = session;
            _fileService = new DocumentFileService();
            _recentStore = new RecentFilesStore(RecentFilesStore.GetDefaultPath());
            _recentFiles = _recentStore.Load();
            _runtimeDocuments = new Dictionary<string, TextFileDocument>();
            _closedDocumentIds = new List<string>();

            for (int index = 0; index < _session.Notes.Count; index++)
            {
                NoteDocument note = _session.Notes[index];
                if (note.IsOpen || note.IsDirty)
                {
                    EnsureRuntime(note);
                }
            }
        }

        public IList<RecentFileEntry> RecentFiles
        {
            get { return _recentFiles.Items.AsReadOnly(); }
        }

        public List<NoteDocument> GetOpenDocuments()
        {
            return _session.Notes
                .Where(delegate (NoteDocument note) { return note.IsOpen; })
                .OrderBy(delegate (NoteDocument note) { return note.TabOrder; })
                .ThenBy(delegate (NoteDocument note) { return note.UpdatedAtUtc; })
                .ToList();
        }

        public NoteDocument CreateRegularNote()
        {
            return CreateNote(false);
        }

        public NoteDocument CreateStickyNote()
        {
            return CreateNote(true);
        }

        public List<NoteDocument> OpenFiles(string[] paths)
        {
            List<NoteDocument> opened = new List<NoteDocument>();
            if (paths == null)
            {
                return opened;
            }

            List<OpenFilePlan> plans = new List<OpenFilePlan>();
            HashSet<string> plannedPaths =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < paths.Length; index++)
            {
                string value = paths[index];
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                string fullPath = System.IO.Path.GetFullPath(value);
                if (plannedPaths.Add(fullPath))
                {
                    plans.Add(CreateOpenFilePlan(fullPath));
                }
            }

            for (int index = 0; index < plans.Count; index++)
            {
                NoteDocument note = CommitOpenFilePlan(plans[index]);
                opened.Add(note);
            }

            SaveRecentFiles();
            return opened;
        }

        public void UpdateText(NoteDocument note, string text)
        {
            if (note == null)
            {
                return;
            }

            TextFileDocument runtime = EnsureRuntime(note);
            runtime.Text = text ?? string.Empty;
            string normalized = runtime.Text;

            if (!string.Equals(note.Body, normalized, StringComparison.Ordinal))
            {
                note.Body = normalized;
            }

            note.IsDirty = true;
            RefreshDisplayTitle(note);
        }

        public void SynchronizeFromNote(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            TextFileDocument runtime = EnsureRuntime(note);
            string normalized = Normalize(note.Body);
            if (!string.Equals(runtime.Text, normalized, StringComparison.Ordinal))
            {
                runtime.Text = normalized;
                note.IsDirty = true;
            }

            RefreshDisplayTitle(note);
        }

        public void Save(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(note.FilePath))
            {
                throw new DocumentNeedsFilePathException();
            }

            if (note.HasExternalConflict)
            {
                throw new DocumentChangedOnDiskException(note.FilePath);
            }

            TextFileDocument runtime = EnsureRuntime(note);
            ApplyNoteToRuntime(note, runtime);
            if (!runtime.HasFilePath)
            {
                throw new DocumentChangedOnDiskException(note.FilePath);
            }

            _fileService.Save(runtime);
            ApplySavedRuntime(note, runtime);
        }

        public void SaveAs(NoteDocument note, string path, bool overwriteExisting)
        {
            if (note == null)
            {
                return;
            }

            TextFileDocument runtime = EnsureRuntime(note);
            ApplyNoteToRuntime(note, runtime);
            _fileService.SaveAs(runtime, path, overwriteExisting);
            ApplySavedRuntime(note, runtime);
            TouchRecent(note.FilePath);
            SaveRecentFiles();
        }

        public void DiscardChanges(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(note.FilePath))
            {
                throw new DocumentNeedsFilePathException();
            }

            TextFileDocument diskDocument = _fileService.Open(note.FilePath);
            SourceFingerprint fingerprint = CaptureFingerprint(note.FilePath);

            // Install the fresh runtime before raising Body so a subscribed editor
            // cannot synchronize discarded text into the previous runtime.
            _runtimeDocuments[note.Id] = diskDocument;
            ApplyDiskDocument(note, diskDocument, fingerprint);
        }

        public void Close(NoteDocument note)
        {
            if (note == null || !note.IsOpen)
            {
                return;
            }

            note.IsOpen = false;
            _closedDocumentIds.Remove(note.Id);
            _closedDocumentIds.Add(note.Id);
            NormalizeTabOrder();
        }

        public NoteDocument ReopenLastClosed()
        {
            while (_closedDocumentIds.Count > 0)
            {
                int last = _closedDocumentIds.Count - 1;
                string id = _closedDocumentIds[last];
                _closedDocumentIds.RemoveAt(last);
                NoteDocument note = _session.FindById(id);
                if (note != null)
                {
                    if (!string.IsNullOrWhiteSpace(note.FilePath))
                    {
                        try
                        {
                            return CommitOpenFilePlan(
                                CreateOpenFilePlan(note.FilePath));
                        }
                        catch (IOException)
                        {
                            note.HasExternalConflict = true;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            note.HasExternalConflict = true;
                        }
                    }

                    TextFileDocument runtime;
                    if (!_runtimeDocuments.TryGetValue(note.Id, out runtime))
                    {
                        runtime = _fileService.CreateNew();
                        runtime.EncodingKind = note.EncodingKind;
                        runtime.LineEnding = note.LineEnding;
                        runtime.Text = note.Body;
                        _runtimeDocuments[note.Id] = runtime;
                    }

                    note.IsOpen = true;
                    note.TabOrder = NextTabOrder();
                    return note;
                }
            }

            return null;
        }

        public void Remove(NoteDocument note)
        {
            if (note == null)
            {
                return;
            }

            _runtimeDocuments.Remove(note.Id);
            _closedDocumentIds.Remove(note.Id);
        }

        public static string GetEncodingLabel(NoteDocument note)
        {
            if (note == null)
            {
                return string.Empty;
            }

            if (note.EncodingKind == TextFileEncodingKind.Utf8WithBom)
            {
                return "UTF-8 BOM";
            }

            if (note.EncodingKind == TextFileEncodingKind.Utf16LittleEndian)
            {
                return "UTF-16 LE";
            }

            if (note.EncodingKind == TextFileEncodingKind.Utf16BigEndian)
            {
                return "UTF-16 BE";
            }

            return "UTF-8";
        }

        public static string GetLineEndingLabel(NoteDocument note)
        {
            if (note == null)
            {
                return string.Empty;
            }

            if (note.LineEnding == DocumentLineEnding.Lf)
            {
                return "LF";
            }

            if (note.LineEnding == DocumentLineEnding.Cr)
            {
                return "CR";
            }

            return "CRLF";
        }

        private NoteDocument CreateNote(bool sticky)
        {
            NoteDocument note = new NoteDocument();
            note.Title = sticky ? "Untitled sticky" : "Untitled";
            note.Body = string.Empty;
            note.Tone = sticky ? "amber" : "slate";
            note.IsSticky = sticky;
            note.IsVisible = sticky;
            note.IsPinned = false;
            note.IsDirty = false;
            note.IsOpen = true;
            note.TabOrder = NextTabOrder();
            note.EncodingKind = TextFileEncodingKind.Utf8;
            note.LineEnding = DocumentLineEnding.CrLf;
            _session.Notes.Add(note);
            _runtimeDocuments[note.Id] = _fileService.CreateNew();
            return note;
        }

        private OpenFilePlan CreateOpenFilePlan(string fullPath)
        {
            NoteDocument existing = FindByPath(fullPath);
            if (existing != null && existing.IsDirty)
            {
                if (!File.Exists(fullPath))
                {
                    return new OpenFilePlan(
                        fullPath,
                        existing,
                        null,
                        null,
                        false);
                }

                SourceFingerprint beforeOpen = CaptureFingerprint(fullPath);
                if (!FingerprintMatches(existing, beforeOpen))
                {
                    return new OpenFilePlan(
                        fullPath,
                        existing,
                        null,
                        beforeOpen,
                        false);
                }

                TextFileDocument matchingDocument = _fileService.Open(fullPath);
                SourceFingerprint afterOpen = CaptureFingerprint(fullPath);
                bool stillMatches = FingerprintMatches(existing, afterOpen);
                return new OpenFilePlan(
                    fullPath,
                    existing,
                    stillMatches ? matchingDocument : null,
                    afterOpen,
                    stillMatches);
            }

            TextFileDocument diskDocument = _fileService.Open(fullPath);
            SourceFingerprint fingerprint = CaptureFingerprint(fullPath);
            return new OpenFilePlan(
                fullPath,
                existing,
                diskDocument,
                fingerprint,
                true);
        }

        private NoteDocument CommitOpenFilePlan(OpenFilePlan plan)
        {
            NoteDocument note = plan.Existing;
            if (note == null)
            {
                note = new NoteDocument();
                note.IsSticky = false;
                note.IsVisible = false;
                _runtimeDocuments[note.Id] = plan.DiskDocument;
                ApplyDiskDocument(note, plan.DiskDocument, plan.Fingerprint);
                _session.Notes.Add(note);
            }
            else if (note.IsDirty)
            {
                TextFileDocument runtime = plan.DiskDocument;
                if (runtime == null &&
                    !_runtimeDocuments.TryGetValue(note.Id, out runtime))
                {
                    runtime = _fileService.CreateNew();
                }

                runtime.EncodingKind = note.EncodingKind;
                runtime.LineEnding = note.LineEnding;
                runtime.Text = note.Body;
                _runtimeDocuments[note.Id] = runtime;
                note.HasExternalConflict = !plan.SourceMatches;
            }
            else
            {
                _runtimeDocuments[note.Id] = plan.DiskDocument;
                ApplyDiskDocument(note, plan.DiskDocument, plan.Fingerprint);
            }

            int tabOrder = NextTabOrder();
            note.IsOpen = true;
            note.TabOrder = tabOrder;
            TouchRecent(plan.FullPath);
            return note;
        }

        private static void ApplyDiskDocument(
            NoteDocument note,
            TextFileDocument diskDocument,
            SourceFingerprint fingerprint)
        {
            note.FilePath = diskDocument.FilePath;
            note.Body = diskDocument.Text;
            note.Title = diskDocument.DisplayName;
            note.EncodingKind = diskDocument.EncodingKind;
            note.LineEnding = diskDocument.LineEnding;
            note.IsDirty = false;
            note.HasExternalConflict = false;
            ApplyFingerprint(note, fingerprint);
        }

        private NoteDocument FindByPath(string path)
        {
            for (int index = 0; index < _session.Notes.Count; index++)
            {
                NoteDocument note = _session.Notes[index];
                if (!string.IsNullOrWhiteSpace(note.FilePath) &&
                    string.Equals(note.FilePath, path, StringComparison.OrdinalIgnoreCase))
                {
                    return note;
                }
            }

            return null;
        }

        private TextFileDocument EnsureRuntime(NoteDocument note)
        {
            TextFileDocument existing;
            if (_runtimeDocuments.TryGetValue(note.Id, out existing))
            {
                return existing;
            }

            TextFileDocument runtime;
            if (!string.IsNullOrWhiteSpace(note.FilePath) && File.Exists(note.FilePath))
            {
                bool sourceMatches = FingerprintMatches(note);
                runtime = _fileService.Open(note.FilePath);
                if (note.IsDirty)
                {
                    if (!sourceMatches)
                    {
                        note.HasExternalConflict = true;
                    }

                    runtime.EncodingKind = note.EncodingKind;
                    runtime.LineEnding = note.LineEnding;
                    runtime.Text = note.Body;
                }
                else
                {
                    note.Body = runtime.Text;
                    note.EncodingKind = runtime.EncodingKind;
                    note.LineEnding = runtime.LineEnding;
                    note.IsDirty = false;
                    note.HasExternalConflict = false;
                    UpdateFingerprint(note);
                    RefreshDisplayTitle(note);
                }
            }
            else
            {
                runtime = _fileService.CreateNew();
                runtime.EncodingKind = note.EncodingKind;
                runtime.LineEnding = note.LineEnding;
                runtime.Text = note.Body;
                if (!string.IsNullOrWhiteSpace(note.FilePath))
                {
                    note.HasExternalConflict = true;
                }
            }

            _runtimeDocuments[note.Id] = runtime;
            return runtime;
        }

        private static void ApplyNoteToRuntime(NoteDocument note, TextFileDocument runtime)
        {
            runtime.EncodingKind = note.EncodingKind;
            runtime.LineEnding = note.LineEnding;
            runtime.Text = note.Body;
        }

        private static void ApplySavedRuntime(NoteDocument note, TextFileDocument runtime)
        {
            note.FilePath = runtime.FilePath;
            note.Title = runtime.DisplayName;
            note.EncodingKind = runtime.EncodingKind;
            note.LineEnding = runtime.LineEnding;
            note.IsDirty = false;
            note.HasExternalConflict = false;
            UpdateFingerprint(note);
        }

        private static void RefreshDisplayTitle(NoteDocument note)
        {
            if (!string.IsNullOrWhiteSpace(note.FilePath))
            {
                note.Title = System.IO.Path.GetFileName(note.FilePath);
                return;
            }

            string body = note.Body ?? string.Empty;
            int newline = body.IndexOf('\n');
            int available = newline < 0 ? body.Length : newline;
            int length = Math.Min(48, available);
            string first = length == 0 ? string.Empty : body.Substring(0, length).Trim();
            note.Title = string.IsNullOrWhiteSpace(first)
                ? (note.IsSticky ? "Untitled sticky" : "Untitled")
                : first;
        }
        private int NextTabOrder()
        {
            int maximum = -1;
            for (int index = 0; index < _session.Notes.Count; index++)
            {
                if (_session.Notes[index].IsOpen)
                {
                    maximum = Math.Max(maximum, _session.Notes[index].TabOrder);
                }
            }

            return maximum + 1;
        }

        private void NormalizeTabOrder()
        {
            List<NoteDocument> open = GetOpenDocuments();
            for (int index = 0; index < open.Count; index++)
            {
                open[index].TabOrder = index;
            }
        }

        private void TouchRecent(string path)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                _recentFiles.Touch(path);
            }
        }

        private void SaveRecentFiles()
        {
            try
            {
                _recentStore.Save(_recentFiles);
            }
            catch
            {
                // A recent-file list failure must never make a document save fail.
            }
        }

        private static string Normalize(string text)
        {
            string value = text ?? string.Empty;
            return value.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        private static bool FingerprintMatches(NoteDocument note)
        {
            if (string.IsNullOrWhiteSpace(note.FilePath) ||
                !File.Exists(note.FilePath) ||
                string.IsNullOrWhiteSpace(note.SourceSha256))
            {
                return false;
            }

            FileInfo information = new FileInfo(note.FilePath);
            if (information.Length != note.SourceLength)
            {
                return false;
            }

            return string.Equals(
                ComputeSha256(note.FilePath),
                note.SourceSha256,
                StringComparison.OrdinalIgnoreCase);
        }
        private static bool FingerprintMatches(
            NoteDocument note,
            SourceFingerprint fingerprint)
        {
            return fingerprint != null &&
                !string.IsNullOrWhiteSpace(note.SourceSha256) &&
                fingerprint.Length == note.SourceLength &&
                string.Equals(
                    fingerprint.Sha256,
                    note.SourceSha256,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static SourceFingerprint CaptureFingerprint(string path)
        {
            FileInfo information = new FileInfo(path);
            return new SourceFingerprint(
                information.Length,
                information.LastWriteTimeUtc.Ticks,
                ComputeSha256(path));
        }

        private static void ApplyFingerprint(
            NoteDocument note,
            SourceFingerprint fingerprint)
        {
            note.SourceLength = fingerprint == null ? 0 : fingerprint.Length;
            note.SourceLastWriteUtcTicks =
                fingerprint == null ? 0 : fingerprint.LastWriteUtcTicks;
            note.SourceSha256 =
                fingerprint == null ? string.Empty : fingerprint.Sha256;
        }


        private static void UpdateFingerprint(NoteDocument note)
        {
            if (string.IsNullOrWhiteSpace(note.FilePath) || !File.Exists(note.FilePath))
            {
                note.SourceLength = 0;
                note.SourceLastWriteUtcTicks = 0;
                note.SourceSha256 = string.Empty;
                return;
            }

            FileInfo information = new FileInfo(note.FilePath);
            note.SourceLength = information.Length;
            note.SourceLastWriteUtcTicks = information.LastWriteTimeUtc.Ticks;
            note.SourceSha256 = ComputeSha256(note.FilePath);
        }

        private static string ComputeSha256(string path)
        {
            using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 algorithm = SHA256.Create())
            {
                return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", string.Empty);
            }
        }
        private sealed class OpenFilePlan
        {
            public OpenFilePlan(
                string fullPath,
                NoteDocument existing,
                TextFileDocument diskDocument,
                SourceFingerprint fingerprint,
                bool sourceMatches)
            {
                FullPath = fullPath;
                Existing = existing;
                DiskDocument = diskDocument;
                Fingerprint = fingerprint;
                SourceMatches = sourceMatches;
            }

            public string FullPath { get; private set; }
            public NoteDocument Existing { get; private set; }
            public TextFileDocument DiskDocument { get; private set; }
            public SourceFingerprint Fingerprint { get; private set; }
            public bool SourceMatches { get; private set; }
        }

        private sealed class SourceFingerprint
        {
            public SourceFingerprint(
                long length,
                long lastWriteUtcTicks,
                string sha256)
            {
                Length = length;
                LastWriteUtcTicks = lastWriteUtcTicks;
                Sha256 = sha256;
            }

            public long Length { get; private set; }
            public long LastWriteUtcTicks { get; private set; }
            public string Sha256 { get; private set; }
        }

    }
}
