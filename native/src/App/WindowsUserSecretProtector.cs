// SPDX-License-Identifier: MPL-2.0
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using TheNotepad.Core;

namespace TheNotepad.App
{
    internal sealed class WindowsUserSecretProtector : ISecretProtector
    {
        private const int CryptProtectUiForbidden = 0x1;
        private static readonly byte[] OptionalEntropy =
            Encoding.UTF8.GetBytes("The Notepad AI credentials v1");

        public string Protect(string plaintext)
        {
            if (string.IsNullOrEmpty(plaintext))
            {
                return string.Empty;
            }

            byte[] clearBytes = Encoding.UTF8.GetBytes(plaintext);
            DataBlob input = Allocate(clearBytes);
            DataBlob entropy = Allocate(OptionalEntropy);
            DataBlob output = new DataBlob();
            try
            {
                if (!CryptProtectData(
                    ref input,
                    "The Notepad AI provider key",
                    ref entropy,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    out output))
                {
                    throw CreateProtectionException("protect");
                }

                byte[] protectedBytes = Copy(output);
                try
                {
                    return Convert.ToBase64String(protectedBytes);
                }
                finally
                {
                    Array.Clear(protectedBytes, 0, protectedBytes.Length);
                }
            }
            finally
            {
                Array.Clear(clearBytes, 0, clearBytes.Length);
                FreeAllocated(ref input, true);
                FreeAllocated(ref entropy, false);
                FreeLocal(ref output, true);
            }
        }

        public string Unprotect(string protectedValue)
        {
            if (string.IsNullOrEmpty(protectedValue))
            {
                return string.Empty;
            }

            byte[] protectedBytes;
            try
            {
                protectedBytes = Convert.FromBase64String(protectedValue);
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException(
                    "The saved AI credential is unreadable. Remove it and enter the key again.",
                    exception);
            }

            DataBlob input = Allocate(protectedBytes);
            DataBlob entropy = Allocate(OptionalEntropy);
            DataBlob output = new DataBlob();
            try
            {
                if (!CryptUnprotectData(
                    ref input,
                    IntPtr.Zero,
                    ref entropy,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    out output))
                {
                    throw CreateProtectionException("read");
                }

                byte[] clearBytes = Copy(output);
                try
                {
                    return new UTF8Encoding(false, true).GetString(clearBytes);
                }
                finally
                {
                    Array.Clear(clearBytes, 0, clearBytes.Length);
                }
            }
            finally
            {
                Array.Clear(protectedBytes, 0, protectedBytes.Length);
                FreeAllocated(ref input, false);
                FreeAllocated(ref entropy, false);
                FreeLocal(ref output, true);
            }
        }

        private static InvalidOperationException CreateProtectionException(
            string action)
        {
            Win32Exception systemError =
                new Win32Exception(Marshal.GetLastWin32Error());
            return new InvalidOperationException(
                "Windows could not " + action +
                " the saved AI credential for this user.",
                systemError);
        }

        private static DataBlob Allocate(byte[] bytes)
        {
            DataBlob blob = new DataBlob();
            blob.Length = bytes == null ? 0 : bytes.Length;
            if (blob.Length == 0)
            {
                blob.Data = IntPtr.Zero;
                return blob;
            }

            blob.Data = Marshal.AllocHGlobal(blob.Length);
            Marshal.Copy(bytes, 0, blob.Data, blob.Length);
            return blob;
        }

        private static byte[] Copy(DataBlob blob)
        {
            if (blob.Data == IntPtr.Zero || blob.Length <= 0)
            {
                return new byte[0];
            }

            byte[] bytes = new byte[blob.Length];
            Marshal.Copy(blob.Data, bytes, 0, bytes.Length);
            return bytes;
        }

        private static void FreeAllocated(ref DataBlob blob, bool clear)
        {
            if (blob.Data != IntPtr.Zero)
            {
                if (clear && blob.Length > 0)
                {
                    byte[] zeros = new byte[blob.Length];
                    Marshal.Copy(zeros, 0, blob.Data, zeros.Length);
                }

                Marshal.FreeHGlobal(blob.Data);
            }

            blob.Data = IntPtr.Zero;
            blob.Length = 0;
        }

        private static void FreeLocal(ref DataBlob blob, bool clear)
        {
            if (blob.Data != IntPtr.Zero)
            {
                if (clear && blob.Length > 0)
                {
                    byte[] zeros = new byte[blob.Length];
                    Marshal.Copy(zeros, 0, blob.Data, zeros.Length);
                }

                LocalFree(blob.Data);
            }

            blob.Data = IntPtr.Zero;
            blob.Length = 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int Length;
            public IntPtr Data;
        }

        [DllImport("Crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptProtectData(
            ref DataBlob dataIn,
            string description,
            ref DataBlob optionalEntropy,
            IntPtr reserved,
            IntPtr promptStruct,
            int flags,
            out DataBlob dataOut);

        [DllImport("Crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptUnprotectData(
            ref DataBlob dataIn,
            IntPtr description,
            ref DataBlob optionalEntropy,
            IntPtr reserved,
            IntPtr promptStruct,
            int flags,
            out DataBlob dataOut);

        [DllImport("Kernel32.dll", SetLastError = false)]
        private static extern IntPtr LocalFree(IntPtr memory);
    }
}
