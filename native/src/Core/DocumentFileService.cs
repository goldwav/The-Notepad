// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace TheNotepad.Core
{
    public sealed class UnsupportedTextEncodingException : IOException
    {
        public UnsupportedTextEncodingException(string message)
            : base(message)
        {
        }

        public UnsupportedTextEncodingException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    public sealed class DocumentChangedOnDiskException : IOException
    {
        public DocumentChangedOnDiskException(string path)
            : base("The file changed on disk after it was opened: " + path)
        {
        }
    }

    public sealed class DocumentFileService
    {
        private static readonly byte[] Utf8Preamble = new byte[] { 0xEF, 0xBB, 0xBF };
        private static readonly byte[] Utf16LittleEndianPreamble = new byte[] { 0xFF, 0xFE };
        private static readonly byte[] Utf16BigEndianPreamble = new byte[] { 0xFE, 0xFF };

        public TextFileDocument CreateNew()
        {
            return new TextFileDocument();
        }

        public TextFileDocument Open(string path)
        {
            string fullPath = RequireFullPath(path);
            byte[] bytes = File.ReadAllBytes(fullPath);

            int preambleLength;
            TextFileEncodingKind encodingKind = DetectEncoding(bytes, out preambleLength);
            Encoding encoding = CreateEncoding(encodingKind, false);
            string text;
            try
            {
                text = encoding.GetString(
                    bytes,
                    preambleLength,
                    bytes.Length - preambleLength);
            }
            catch (DecoderFallbackException exception)
            {
                throw new UnsupportedTextEncodingException(
                    "The file is not valid " + GetEncodingLabel(encodingKind) + " text.",
                    exception);
            }

            TextFileDocument document = new TextFileDocument();
            document.AcceptOpen(
                fullPath,
                text,
                encodingKind,
                DetectLineEnding(text),
                CreateStamp(bytes));
            return document;
        }

        public void Save(TextFileDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }

            if (!document.HasFilePath)
            {
                throw new InvalidOperationException(
                    "The document does not have a file path. Use SaveAs for an untitled document.");
            }

            if (HasChangedOnDisk(document))
            {
                throw new DocumentChangedOnDiskException(document.FilePath);
            }

            byte[] bytes = Encode(document);
            AtomicFileWriter.WriteAllBytes(document.FilePath, bytes, true, false);
            document.AcceptSave(document.FilePath, CreateStamp(bytes));
        }

        public void SaveAs(TextFileDocument document, string path)
        {
            SaveAs(document, path, false);
        }

        public void SaveAs(
            TextFileDocument document,
            string path,
            bool overwriteExisting)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }

            string fullPath = RequireFullPath(path);
            if (document.HasFilePath &&
                string.Equals(document.FilePath, fullPath, StringComparison.OrdinalIgnoreCase))
            {
                Save(document);
                return;
            }

            byte[] bytes = Encode(document);
            AtomicFileWriter.WriteAllBytes(
                fullPath,
                bytes,
                overwriteExisting,
                false);
            document.AcceptSave(fullPath, CreateStamp(bytes));
        }

        public bool HasChangedOnDisk(TextFileDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }

            if (!document.HasFilePath)
            {
                return false;
            }

            if (!File.Exists(document.FilePath))
            {
                return true;
            }

            DocumentFileStamp expected = document.FileStamp;
            if (expected == null)
            {
                return true;
            }

            byte[] currentBytes = File.ReadAllBytes(document.FilePath);
            return !expected.Matches(CreateStamp(currentBytes));
        }

        private static byte[] Encode(TextFileDocument document)
        {
            Encoding encoding = CreateEncoding(document.EncodingKind, true);
            byte[] content;
            try
            {
                content = encoding.GetBytes(document.GetTextForSave());
            }
            catch (EncoderFallbackException exception)
            {
                throw new UnsupportedTextEncodingException(
                    "The document contains text that cannot be represented as " +
                    GetEncodingLabel(document.EncodingKind) + ".",
                    exception);
            }

            byte[] preamble = GetPreamble(document.EncodingKind);
            if (preamble.Length == 0)
            {
                return content;
            }

            byte[] result = new byte[preamble.Length + content.Length];
            Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
            Buffer.BlockCopy(content, 0, result, preamble.Length, content.Length);
            return result;
        }

        private static TextFileEncodingKind DetectEncoding(byte[] bytes, out int preambleLength)
        {
            if (StartsWith(bytes, new byte[] { 0xFF, 0xFE, 0x00, 0x00 }) ||
                StartsWith(bytes, new byte[] { 0x00, 0x00, 0xFE, 0xFF }))
            {
                throw new UnsupportedTextEncodingException(
                    "UTF-32 text is not supported by this version.");
            }

            if (StartsWith(bytes, Utf8Preamble))
            {
                preambleLength = Utf8Preamble.Length;
                return TextFileEncodingKind.Utf8WithBom;
            }

            if (StartsWith(bytes, Utf16LittleEndianPreamble))
            {
                preambleLength = Utf16LittleEndianPreamble.Length;
                return TextFileEncodingKind.Utf16LittleEndian;
            }

            if (StartsWith(bytes, Utf16BigEndianPreamble))
            {
                preambleLength = Utf16BigEndianPreamble.Length;
                return TextFileEncodingKind.Utf16BigEndian;
            }

            preambleLength = 0;
            return TextFileEncodingKind.Utf8;
        }

        private static DocumentLineEnding DetectLineEnding(string text)
        {
            int crlfCount = 0;
            int lfCount = 0;
            int crCount = 0;
            DocumentLineEnding first = DocumentLineEnding.CrLf;
            bool foundFirst = false;

            for (int index = 0; index < text.Length; index++)
            {
                char character = text[index];
                if (character == '\r')
                {
                    if (index + 1 < text.Length && text[index + 1] == '\n')
                    {
                        crlfCount++;
                        if (!foundFirst)
                        {
                            first = DocumentLineEnding.CrLf;
                            foundFirst = true;
                        }

                        index++;
                    }
                    else
                    {
                        crCount++;
                        if (!foundFirst)
                        {
                            first = DocumentLineEnding.Cr;
                            foundFirst = true;
                        }
                    }
                }
                else if (character == '\n')
                {
                    lfCount++;
                    if (!foundFirst)
                    {
                        first = DocumentLineEnding.Lf;
                        foundFirst = true;
                    }
                }
            }

            if (!foundFirst)
            {
                return DocumentLineEnding.CrLf;
            }

            int largest = Math.Max(crlfCount, Math.Max(lfCount, crCount));
            int largestCount = 0;
            if (crlfCount == largest)
            {
                largestCount++;
            }

            if (lfCount == largest)
            {
                largestCount++;
            }

            if (crCount == largest)
            {
                largestCount++;
            }

            if (largestCount > 1)
            {
                return first;
            }

            if (largest == lfCount)
            {
                return DocumentLineEnding.Lf;
            }

            if (largest == crCount)
            {
                return DocumentLineEnding.Cr;
            }

            return DocumentLineEnding.CrLf;
        }

        private static Encoding CreateEncoding(
            TextFileEncodingKind encodingKind,
            bool forWriting)
        {
            if (encodingKind == TextFileEncodingKind.Utf16LittleEndian)
            {
                return new UnicodeEncoding(false, forWriting, true);
            }

            if (encodingKind == TextFileEncodingKind.Utf16BigEndian)
            {
                return new UnicodeEncoding(true, forWriting, true);
            }

            return new UTF8Encoding(
                encodingKind == TextFileEncodingKind.Utf8WithBom && forWriting,
                true);
        }

        private static byte[] GetPreamble(TextFileEncodingKind encodingKind)
        {
            if (encodingKind == TextFileEncodingKind.Utf8WithBom)
            {
                return Utf8Preamble;
            }

            if (encodingKind == TextFileEncodingKind.Utf16LittleEndian)
            {
                return Utf16LittleEndianPreamble;
            }

            if (encodingKind == TextFileEncodingKind.Utf16BigEndian)
            {
                return Utf16BigEndianPreamble;
            }

            return new byte[0];
        }

        private static string GetEncodingLabel(TextFileEncodingKind encodingKind)
        {
            if (encodingKind == TextFileEncodingKind.Utf8WithBom)
            {
                return "UTF-8 with BOM";
            }

            if (encodingKind == TextFileEncodingKind.Utf16LittleEndian)
            {
                return "UTF-16 little-endian";
            }

            if (encodingKind == TextFileEncodingKind.Utf16BigEndian)
            {
                return "UTF-16 big-endian";
            }

            return "UTF-8";
        }

        private static bool StartsWith(byte[] bytes, byte[] prefix)
        {
            if (bytes.Length < prefix.Length)
            {
                return false;
            }

            for (int index = 0; index < prefix.Length; index++)
            {
                if (bytes[index] != prefix[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static DocumentFileStamp CreateStamp(byte[] bytes)
        {
            using (SHA256 algorithm = SHA256.Create())
            {
                return new DocumentFileStamp(bytes.LongLength, algorithm.ComputeHash(bytes));
            }
        }

        private static string RequireFullPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A file path is required.", "path");
            }

            return System.IO.Path.GetFullPath(path);
        }
    }
}
