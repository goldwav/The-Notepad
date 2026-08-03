// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace TheNotepad.Core
{
    [DataContract]
    public sealed class RecentFileEntry
    {
        [DataMember(Order = 1)]
        public string FilePath { get; set; }

        [DataMember(Order = 2)]
        public DateTime LastOpenedAtUtc { get; set; }

        public string DisplayName
        {
            get
            {
                return string.IsNullOrWhiteSpace(FilePath)
                    ? string.Empty
                    : System.IO.Path.GetFileName(FilePath);
            }
        }
    }

    [DataContract]
    public sealed class RecentFilesList
    {
        public const int DefaultCapacity = 12;

        private int _capacity;
        private List<RecentFileEntry> _items;

        public RecentFilesList()
        {
            _capacity = DefaultCapacity;
            _items = new List<RecentFileEntry>();
        }

        [DataMember(Order = 1)]
        public int Capacity
        {
            get { return _capacity; }
            set { _capacity = value; }
        }

        [DataMember(Order = 2)]
        public List<RecentFileEntry> Items
        {
            get
            {
                if (_items == null)
                {
                    _items = new List<RecentFileEntry>();
                }

                return _items;
            }
            set { _items = value; }
        }

        public void Touch(string path)
        {
            Touch(path, DateTime.UtcNow);
        }

        public void Touch(string path, DateTime openedAtUtc)
        {
            string fullPath = RequireFullPath(path);
            Normalize();

            for (int index = _items.Count - 1; index >= 0; index--)
            {
                if (string.Equals(
                    _items[index].FilePath,
                    fullPath,
                    StringComparison.OrdinalIgnoreCase))
                {
                    _items.RemoveAt(index);
                }
            }

            RecentFileEntry entry = new RecentFileEntry();
            entry.FilePath = fullPath;
            entry.LastOpenedAtUtc = openedAtUtc.Kind == DateTimeKind.Utc
                ? openedAtUtc
                : openedAtUtc.ToUniversalTime();
            _items.Insert(0, entry);
            Trim();
        }

        public bool Remove(string path)
        {
            string fullPath = RequireFullPath(path);
            Normalize();
            bool removed = false;
            for (int index = _items.Count - 1; index >= 0; index--)
            {
                if (string.Equals(
                    _items[index].FilePath,
                    fullPath,
                    StringComparison.OrdinalIgnoreCase))
                {
                    _items.RemoveAt(index);
                    removed = true;
                }
            }

            return removed;
        }

        public void Clear()
        {
            Items.Clear();
        }

        public void Normalize()
        {
            if (_capacity < 1)
            {
                _capacity = DefaultCapacity;
            }

            if (_items == null)
            {
                _items = new List<RecentFileEntry>();
            }

            List<RecentFileEntry> normalized = new List<RecentFileEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < _items.Count; index++)
            {
                RecentFileEntry item = _items[index];
                if (item == null || string.IsNullOrWhiteSpace(item.FilePath))
                {
                    continue;
                }

                string fullPath;
                try
                {
                    fullPath = System.IO.Path.GetFullPath(item.FilePath);
                }
                catch
                {
                    continue;
                }

                if (!seen.Add(fullPath))
                {
                    continue;
                }

                item.FilePath = fullPath;
                if (item.LastOpenedAtUtc == default(DateTime))
                {
                    item.LastOpenedAtUtc = DateTime.UtcNow;
                }
                else if (item.LastOpenedAtUtc.Kind != DateTimeKind.Utc)
                {
                    item.LastOpenedAtUtc = item.LastOpenedAtUtc.ToUniversalTime();
                }

                normalized.Add(item);
            }

            _items = normalized;
            _items.Sort(delegate (RecentFileEntry left, RecentFileEntry right)
            {
                return right.LastOpenedAtUtc.CompareTo(left.LastOpenedAtUtc);
            });
            Trim();
        }

        private void Trim()
        {
            while (_items.Count > _capacity)
            {
                _items.RemoveAt(_items.Count - 1);
            }
        }

        private static string RequireFullPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A recent file path is required.", "path");
            }

            return System.IO.Path.GetFullPath(path);
        }
    }

    public sealed class RecentFilesStore
    {
        private readonly string _path;
        private readonly DataContractJsonSerializer _serializer;

        public RecentFilesStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A recent-files path is required.", "path");
            }

            _path = System.IO.Path.GetFullPath(path);
            _serializer = new DataContractJsonSerializer(typeof(RecentFilesList));
        }

        public string Path
        {
            get { return _path; }
        }

        public static string GetDefaultPath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(root, "TheNotepad", "recent-files.json");
        }

        public RecentFilesList Load()
        {
            if (!File.Exists(_path))
            {
                return new RecentFilesList();
            }

            try
            {
                using (FileStream stream = File.Open(
                    _path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read))
                {
                    RecentFilesList list = _serializer.ReadObject(stream) as RecentFilesList;
                    if (list == null)
                    {
                        return new RecentFilesList();
                    }

                    list.Normalize();
                    return list;
                }
            }
            catch
            {
                PreserveCorruptFile();
                return new RecentFilesList();
            }
        }

        public void Save(RecentFilesList list)
        {
            if (list == null)
            {
                throw new ArgumentNullException("list");
            }

            list.Normalize();
            byte[] bytes;
            using (MemoryStream stream = new MemoryStream())
            {
                _serializer.WriteObject(stream, list);
                bytes = stream.ToArray();
            }

            AtomicFileWriter.WriteAllBytes(_path, bytes, true, true);
        }

        private void PreserveCorruptFile()
        {
            try
            {
                string corruptPath = _path + ".corrupt-" + DateTime.UtcNow.Ticks;
                File.Copy(_path, corruptPath, true);
            }
            catch
            {
                // An unreadable recent list must never prevent app startup.
            }
        }
    }
}
