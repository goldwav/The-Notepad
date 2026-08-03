// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

[assembly: AssemblyTitle("The Notepad")]
[assembly: AssemblyDescription("A local-first Windows editor with desktop sticky notes")]
[assembly: AssemblyCompany("The Notepad open-source project")]
[assembly: AssemblyProduct("The Notepad")]
[assembly: AssemblyCopyright("Copyright 2026 The Notepad contributors")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: ComVisible(false)]

namespace TheNotepad.App
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            string[] arguments = GetApplicationArguments();
            using (SingleInstanceCoordinator instance =
                new SingleInstanceCoordinator("TheNotepad.Desktop"))
            {
                if (!instance.IsPrimaryInstance)
                {
                    bool activated = false;
                    try
                    {
                        activated = instance.TryActivatePrimary(
                            arguments,
                            Environment.CurrentDirectory,
                            2500);
                    }
                    catch
                    {
                    }

                    bool backgroundLaunch =
                        WindowsStartupRegistration.IsBackgroundLaunch(
                            arguments);
                    if (!activated && !backgroundLaunch)
                    {
                        MessageBox.Show(
                            "The Notepad is already running but could not be " +
                            "brought forward. Try its notification-area icon.",
                            "The Notepad",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }

                    return;
                }

                TheNotepadApplication application =
                    new TheNotepadApplication(arguments);
                DispatcherSynchronizationContext context =
                    new DispatcherSynchronizationContext(application.Dispatcher);
                instance.StartListening(
                    application.HandleExternalActivation,
                    context);
                application.Run();
            }
        }

        private static string[] GetApplicationArguments()
        {
            string[] commandLine = Environment.GetCommandLineArgs();
            if (commandLine.Length <= 1)
            {
                return new string[0];
            }

            List<string> result = new List<string>();
            for (int index = 1; index < commandLine.Length; index++)
            {
                result.Add(commandLine[index]);
            }

            return result.ToArray();
        }
    }
}
