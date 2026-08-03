// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

namespace TheNotepad.Core
{
    public enum TextFileEncodingKind
    {
        Utf8 = 0,
        Utf8WithBom = 1,
        Utf16LittleEndian = 2,
        Utf16BigEndian = 3
    }

    public enum DocumentLineEnding
    {
        CrLf = 0,
        Lf = 1,
        Cr = 2
    }

    public sealed class TextFileDocument : INotifyPropertyChanged
    {
        private readonly string _id;
        private string _filePath;
        private string _text;
        private bool _isDirty;
        private TextFileEncodingKind _encodingKind;
        private DocumentLineEnding _lineEnding;
        private DocumentFileStamp _fileStamp;

        public TextFileDocument()
        {
            _id = Guid.NewGuid().ToString("N");
            _text = string.Empty;
            _encodingKind = TextFileEncodingKind.Utf8;
            _lineEnding = DocumentLineEnding.CrLf;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public string Id
        {
            get { return _id; }
        }

        public string FilePath
        {
            get { return _filePath; }
        }

        public bool HasFilePath
        {
            get { return !string.IsNullOrWhiteSpace(_filePath); }
        }

        public string DisplayName
        {
            get
            {
                return HasFilePath
                    ? System.IO.Path.GetFileName(_filePath)
                    : "Untitled";
            }
        }

        public string Text
        {
            get { return _text; }
            set
            {
                string normalized = NormalizeLineEndings(value ?? string.Empty);
                if (string.Equals(_text, normalized, StringComparison.Ordinal))
                {
                    return;
                }

                _text = normalized;
                SetDirty(true);
                RaisePropertyChanged("Text");
            }
        }

        public bool IsDirty
        {
            get { return _isDirty; }
        }

        public TextFileEncodingKind EncodingKind
        {
            get { return _encodingKind; }
            set
            {
                if (_encodingKind == value)
                {
                    return;
                }

                _encodingKind = value;
                SetDirty(true);
                RaisePropertyChanged("EncodingKind");
            }
        }

        public DocumentLineEnding LineEnding
        {
            get { return _lineEnding; }
            set
            {
                if (_lineEnding == value)
                {
                    return;
                }

                _lineEnding = value;
                SetDirty(true);
                RaisePropertyChanged("LineEnding");
            }
        }

        internal DocumentFileStamp FileStamp
        {
            get { return _fileStamp; }
        }

        internal void AcceptOpen(
            string path,
            string text,
            TextFileEncodingKind encodingKind,
            DocumentLineEnding lineEnding,
            DocumentFileStamp fileStamp)
        {
            _filePath = path;
            _text = NormalizeLineEndings(text ?? string.Empty);
            _encodingKind = encodingKind;
            _lineEnding = lineEnding;
            _fileStamp = fileStamp;
            _isDirty = false;
            RaiseAllFileProperties();
            RaisePropertyChanged("Text");
            RaisePropertyChanged("EncodingKind");
            RaisePropertyChanged("LineEnding");
            RaisePropertyChanged("IsDirty");
        }

        internal void AcceptSave(string path, DocumentFileStamp fileStamp)
        {
            bool pathChanged = !string.Equals(
                _filePath,
                path,
                StringComparison.OrdinalIgnoreCase);
            _filePath = path;
            _fileStamp = fileStamp;
            SetDirty(false);

            if (pathChanged)
            {
                RaiseAllFileProperties();
            }
        }

        internal string GetTextForSave()
        {
            string newline;
            if (_lineEnding == DocumentLineEnding.Lf)
            {
                newline = "\n";
            }
            else if (_lineEnding == DocumentLineEnding.Cr)
            {
                newline = "\r";
            }
            else
            {
                newline = "\r\n";
            }

            return string.Equals(newline, "\n", StringComparison.Ordinal)
                ? _text
                : _text.Replace("\n", newline);
        }

        internal static string NormalizeLineEndings(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        private void SetDirty(bool value)
        {
            if (_isDirty == value)
            {
                return;
            }

            _isDirty = value;
            RaisePropertyChanged("IsDirty");
        }

        private void RaiseAllFileProperties()
        {
            RaisePropertyChanged("FilePath");
            RaisePropertyChanged("HasFilePath");
            RaisePropertyChanged("DisplayName");
        }

        private void RaisePropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    internal sealed class DocumentFileStamp
    {
        private readonly long _length;
        private readonly byte[] _hash;

        public DocumentFileStamp(long length, byte[] hash)
        {
            _length = length;
            _hash = hash;
        }

        public long Length
        {
            get { return _length; }
        }

        public byte[] Hash
        {
            get { return _hash; }
        }

        public bool Matches(DocumentFileStamp other)
        {
            if (other == null || _length != other._length)
            {
                return false;
            }

            if (_hash == null || other._hash == null || _hash.Length != other._hash.Length)
            {
                return false;
            }

            for (int index = 0; index < _hash.Length; index++)
            {
                if (_hash[index] != other._hash[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
