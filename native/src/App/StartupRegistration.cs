// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace TheNotepad.App
{
    public sealed class StartupRegistrationState
    {
        public StartupRegistrationState(
            bool isRegistered,
            bool matchesExpectedCommand,
            string registeredCommand,
            string errorMessage)
        {
            IsRegistered = isRegistered;
            MatchesExpectedCommand = matchesExpectedCommand;
            RegisteredCommand = registeredCommand ?? string.Empty;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        public bool IsRegistered { get; private set; }
        public bool MatchesExpectedCommand { get; private set; }
        public string RegisteredCommand { get; private set; }
        public string ErrorMessage { get; private set; }
        public bool Succeeded
        {
            get { return ErrorMessage.Length == 0; }
        }
    }

    public sealed class StartupRegistrationResult
    {
        public StartupRegistrationResult(bool succeeded, string errorMessage)
        {
            Succeeded = succeeded;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        public bool Succeeded { get; private set; }
        public string ErrorMessage { get; private set; }
    }

    public interface IStartupRegistration
    {
        StartupRegistrationState GetState();
        StartupRegistrationResult SetEnabled(bool enabled);
    }

    /// <summary>
    /// Registers a per-user startup command in the standard Windows Run key.
    /// It never requires elevation and uses a literal REG_SZ value.
    /// </summary>
    public sealed class WindowsStartupRegistration : IStartupRegistration
    {
        public const string BackgroundArgument = "--background";

        private const string RunKeyPath =
            @"Software\Microsoft\Windows\CurrentVersion\Run";

        private readonly string _valueName;
        private readonly string _executablePath;
        private readonly string[] _startupArguments;
        private readonly string _expectedCommand;

        public WindowsStartupRegistration(
            string valueName,
            string executablePath,
            IEnumerable<string> startupArguments)
        {
            if (string.IsNullOrWhiteSpace(valueName))
            {
                throw new ArgumentException(
                    "A startup value name is required.",
                    "valueName");
            }

            if (string.IsNullOrWhiteSpace(executablePath))
            {
                throw new ArgumentException(
                    "An executable path is required.",
                    "executablePath");
            }

            _valueName = valueName;
            _executablePath = Path.GetFullPath(executablePath);
            _startupArguments = CopyArguments(startupArguments);
            _expectedCommand = BuildCommandLine(
                _executablePath,
                _startupArguments);
        }

        public StartupRegistrationState GetState()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    RunKeyPath,
                    false))
                {
                    if (key == null)
                    {
                        return new StartupRegistrationState(
                            false,
                            false,
                            string.Empty,
                            string.Empty);
                    }

                    object rawValue = key.GetValue(
                        _valueName,
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);
                    string command = rawValue as string;
                    if (command == null)
                    {
                        return new StartupRegistrationState(
                            rawValue != null,
                            false,
                            string.Empty,
                            rawValue == null
                                ? string.Empty
                                : "The startup value is not a string.");
                    }

                    return new StartupRegistrationState(
                        true,
                        string.Equals(
                            command,
                            _expectedCommand,
                            StringComparison.Ordinal),
                        command,
                        string.Empty);
                }
            }
            catch (Exception exception)
            {
                if (!IsExpectedRegistryException(exception))
                {
                    throw;
                }

                return new StartupRegistrationState(
                    false,
                    false,
                    string.Empty,
                    exception.Message);
            }
        }

        public StartupRegistrationResult SetEnabled(bool enabled)
        {
            try
            {
                if (enabled)
                {
                    if (!File.Exists(_executablePath))
                    {
                        return new StartupRegistrationResult(
                            false,
                            "The application executable could not be found.");
                    }

                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(
                        RunKeyPath,
                        RegistryKeyPermissionCheck.ReadWriteSubTree))
                    {
                        if (key == null)
                        {
                            return new StartupRegistrationResult(
                                false,
                                "Windows did not open the startup registry key.");
                        }

                        key.SetValue(
                            _valueName,
                            _expectedCommand,
                            RegistryValueKind.String);
                    }
                }
                else
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                        RunKeyPath,
                        true))
                    {
                        if (key != null)
                        {
                            key.DeleteValue(_valueName, false);
                        }
                    }
                }

                return new StartupRegistrationResult(true, string.Empty);
            }
            catch (Exception exception)
            {
                if (!IsExpectedRegistryException(exception))
                {
                    throw;
                }

                return new StartupRegistrationResult(false, exception.Message);
            }
        }

        public static bool IsBackgroundLaunch(IEnumerable<string> arguments)
        {
            if (arguments == null)
            {
                return false;
            }

            foreach (string argument in arguments)
            {
                if (string.Equals(
                    argument,
                    BackgroundArgument,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static string BuildCommandLine(
            string executablePath,
            IEnumerable<string> arguments)
        {
            StringBuilder result = new StringBuilder();
            result.Append(QuoteWindowsArgument(executablePath));
            if (arguments != null)
            {
                foreach (string argument in arguments)
                {
                    result.Append(' ');
                    result.Append(QuoteWindowsArgument(argument ?? string.Empty));
                }
            }

            return result.ToString();
        }

        private static string QuoteWindowsArgument(string argument)
        {
            if (argument.Length > 0 &&
                argument.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0)
            {
                return argument;
            }

            StringBuilder result = new StringBuilder();
            result.Append('"');
            int backslashes = 0;
            for (int index = 0; index < argument.Length; index++)
            {
                char character = argument[index];
                if (character == '\\')
                {
                    backslashes++;
                    continue;
                }

                if (character == '"')
                {
                    result.Append('\\', (backslashes * 2) + 1);
                    result.Append('"');
                    backslashes = 0;
                    continue;
                }

                result.Append('\\', backslashes);
                backslashes = 0;
                result.Append(character);
            }

            result.Append('\\', backslashes * 2);
            result.Append('"');
            return result.ToString();
        }

        private static string[] CopyArguments(IEnumerable<string> arguments)
        {
            if (arguments == null)
            {
                return new string[0];
            }

            List<string> result = new List<string>();
            foreach (string argument in arguments)
            {
                result.Add(argument ?? string.Empty);
            }

            return result.ToArray();
        }

        private static bool IsExpectedRegistryException(Exception exception)
        {
            return exception is UnauthorizedAccessException ||
                exception is SecurityException ||
                exception is IOException;
        }
    }
}
