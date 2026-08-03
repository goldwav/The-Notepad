// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;

namespace TheNotepad.Core
{
    internal static class AtomicFileWriter
    {
        public static void WriteAllBytes(
            string path,
            byte[] bytes,
            bool overwriteExisting,
            bool createDirectory)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A file path is required.", "path");
            }

            if (bytes == null)
            {
                throw new ArgumentNullException("bytes");
            }

            string fullPath = System.IO.Path.GetFullPath(path);
            string directory = System.IO.Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("The file path must include a directory.", "path");
            }

            if (!Directory.Exists(directory))
            {
                if (!createDirectory)
                {
                    throw new DirectoryNotFoundException(
                        "The destination directory does not exist: " + directory);
                }

                Directory.CreateDirectory(directory);
            }

            bool destinationExists = File.Exists(fullPath);
            if (destinationExists && !overwriteExisting)
            {
                throw new IOException("The destination file already exists: " + fullPath);
            }

            string temporaryPath = System.IO.Path.Combine(
                directory,
                "." + System.IO.Path.GetFileName(fullPath) + ".tmp-" + Guid.NewGuid().ToString("N"));
            string backupPath = System.IO.Path.Combine(
                directory,
                "." + System.IO.Path.GetFileName(fullPath) + ".bak-" + Guid.NewGuid().ToString("N"));

            try
            {
                using (FileStream stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    4096,
                    FileOptions.WriteThrough))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (destinationExists)
                {
                    File.Replace(temporaryPath, fullPath, backupPath, true);
                    TryDelete(backupPath);
                }
                else
                {
                    File.Move(temporaryPath, fullPath);
                }
            }
            finally
            {
                TryDelete(temporaryPath);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // A completed replacement must not be reported as a failed save
                // merely because cleanup of an expendable file was denied.
            }
        }
    }
}
