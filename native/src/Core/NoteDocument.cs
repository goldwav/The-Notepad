// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.Serialization;

namespace TheNotepad.Core
{
    [DataContract]
    public sealed class NoteDocument : INotifyPropertyChanged
    {
        private string _id;
        private string _title;
        private string _body;
        private string _tone;
        private bool _isSticky;
        private bool _isVisible;
        private bool _isPinned;
        private double _left;
        private double _top;
        private double _width;
        private double _height;
        private DateTime _updatedAtUtc;
        private string _filePath;
        private TextFileEncodingKind _encodingKind;
        private DocumentLineEnding _lineEnding;
        private bool _isDirty;
        private bool _isOpen;
        private int _tabOrder;
        private long _sourceLength;
        private long _sourceLastWriteUtcTicks;
        private string _sourceSha256;
        private bool _hasExternalConflict;

        public NoteDocument()
        {
            _id = Guid.NewGuid().ToString("N");
            _title = "Untitled sticky";
            _body = string.Empty;
            _tone = "amber";
            _left = -1;
            _top = -1;
            _width = 284;
            _height = 224;
            _updatedAtUtc = DateTime.UtcNow;
            _filePath = string.Empty;
            _encodingKind = TextFileEncodingKind.Utf8;
            _lineEnding = DocumentLineEnding.CrLf;
            _sourceSha256 = string.Empty;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        [DataMember(Order = 1)]
        public string Id
        {
            get { return _id; }
            set { SetField(ref _id, value, "Id", false); }
        }

        [DataMember(Order = 2)]
        public string Title
        {
            get { return _title; }
            set { SetField(ref _title, value, "Title", true); }
        }

        [DataMember(Order = 3, EmitDefaultValue = false)]
        public string Body
        {
            get { return _body; }
            set { SetField(ref _body, value, "Body", true); }
        }

        [DataMember(Order = 4)]
        public string Tone
        {
            get { return _tone; }
            set { SetField(ref _tone, value, "Tone", true); }
        }

        [DataMember(Order = 5)]
        public bool IsSticky
        {
            get { return _isSticky; }
            set { SetField(ref _isSticky, value, "IsSticky", true); }
        }

        [DataMember(Order = 6)]
        public bool IsVisible
        {
            get { return _isVisible; }
            set { SetField(ref _isVisible, value, "IsVisible", true); }
        }

        [DataMember(Order = 7)]
        public bool IsPinned
        {
            get { return _isPinned; }
            set { SetField(ref _isPinned, value, "IsPinned", true); }
        }

        [DataMember(Order = 8)]
        public double Left
        {
            get { return _left; }
            set { SetField(ref _left, value, "Left", true); }
        }

        [DataMember(Order = 9)]
        public double Top
        {
            get { return _top; }
            set { SetField(ref _top, value, "Top", true); }
        }

        [DataMember(Order = 10)]
        public double Width
        {
            get { return _width; }
            set { SetField(ref _width, value, "Width", true); }
        }

        [DataMember(Order = 11)]
        public double Height
        {
            get { return _height; }
            set { SetField(ref _height, value, "Height", true); }
        }

        [DataMember(Order = 12)]
        public DateTime UpdatedAtUtc
        {
            get { return _updatedAtUtc; }
            set { SetField(ref _updatedAtUtc, value, "UpdatedAtUtc", false); }
        }

        [DataMember(Order = 13)]
        public string FilePath
        {
            get { return _filePath; }
            set { SetField(ref _filePath, value ?? string.Empty, "FilePath", false); }
        }

        [DataMember(Order = 14)]
        public TextFileEncodingKind EncodingKind
        {
            get { return _encodingKind; }
            set { SetField(ref _encodingKind, value, "EncodingKind", false); }
        }

        [DataMember(Order = 15)]
        public DocumentLineEnding LineEnding
        {
            get { return _lineEnding; }
            set { SetField(ref _lineEnding, value, "LineEnding", false); }
        }

        [DataMember(Order = 16)]
        public bool IsDirty
        {
            get { return _isDirty; }
            set { SetField(ref _isDirty, value, "IsDirty", false); }
        }

        [DataMember(Order = 17)]
        public bool IsOpen
        {
            get { return _isOpen; }
            set { SetField(ref _isOpen, value, "IsOpen", false); }
        }

        [DataMember(Order = 18)]
        public int TabOrder
        {
            get { return _tabOrder; }
            set { SetField(ref _tabOrder, value, "TabOrder", false); }
        }

        [DataMember(Order = 19)]
        public long SourceLength
        {
            get { return _sourceLength; }
            set { SetField(ref _sourceLength, value, "SourceLength", false); }
        }

        [DataMember(Order = 20)]
        public long SourceLastWriteUtcTicks
        {
            get { return _sourceLastWriteUtcTicks; }
            set { SetField(ref _sourceLastWriteUtcTicks, value, "SourceLastWriteUtcTicks", false); }
        }

        [DataMember(Order = 21)]
        public string SourceSha256
        {
            get { return _sourceSha256; }
            set { SetField(ref _sourceSha256, value ?? string.Empty, "SourceSha256", false); }
        }

        [DataMember(Order = 22)]
        public bool HasExternalConflict
        {
            get { return _hasExternalConflict; }
            set { SetField(ref _hasExternalConflict, value, "HasExternalConflict", false); }
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(_id))
            {
                _id = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(_title))
            {
                _title = "Untitled sticky";
            }

            if (_body == null)
            {
                _body = string.Empty;
            }

            if (_filePath == null)
            {
                _filePath = string.Empty;
            }

            if (_sourceSha256 == null)
            {
                _sourceSha256 = string.Empty;
            }

            if (!Enum.IsDefined(typeof(TextFileEncodingKind), _encodingKind))
            {
                _encodingKind = TextFileEncodingKind.Utf8;
            }

            if (!Enum.IsDefined(typeof(DocumentLineEnding), _lineEnding))
            {
                _lineEnding = DocumentLineEnding.CrLf;
            }

            if (_tabOrder < 0)
            {
                _tabOrder = 0;
            }

            if (_tone != "amber" && _tone != "purple" && _tone != "teal" && _tone != "slate")
            {
                _tone = "amber";
            }

            if (_width < 220)
            {
                _width = 284;
            }

            if (_height < 160)
            {
                _height = 224;
            }

            if (_updatedAtUtc == default(DateTime))
            {
                _updatedAtUtc = DateTime.UtcNow;
            }
        }

        private void SetField<T>(ref T field, T value, string propertyName, bool touch)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            if (touch)
            {
                _updatedAtUtc = DateTime.UtcNow;
                RaisePropertyChanged("UpdatedAtUtc");
            }

            RaisePropertyChanged(propertyName);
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
}
