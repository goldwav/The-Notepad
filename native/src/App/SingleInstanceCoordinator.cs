// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace TheNotepad.App
{
    [DataContract]
    public sealed class ActivationRequest
    {
        private const int CurrentVersion = 1;

        public ActivationRequest(string workingDirectory, string[] arguments)
        {
            Version = CurrentVersion;
            WorkingDirectory = workingDirectory ?? string.Empty;
            Arguments = arguments ?? new string[0];
        }

        [DataMember(Order = 0)]
        public int Version { get; private set; }

        [DataMember(Order = 1)]
        public string WorkingDirectory { get; private set; }

        [DataMember(Order = 2)]
        public string[] Arguments { get; private set; }

        internal bool IsSupported
        {
            get
            {
                return Version == CurrentVersion &&
                    WorkingDirectory != null &&
                    Arguments != null;
            }
        }
    }

    /// <summary>
    /// Owns a per-user-session mutex and forwards later launches to the first
    /// process through a current-user-only named pipe.
    /// </summary>
    public sealed class SingleInstanceCoordinator : IDisposable
    {
        private const int MaximumMessageBytes = 64 * 1024;
        private const int MaximumArgumentCount = 128;

        private readonly object _sync;
        private readonly string _pipeName;
        private readonly Mutex _mutex;
        private readonly bool _ownsMutex;
        private Thread _listenerThread;
        private NamedPipeServerStream _activeServer;
        private Action<ActivationRequest> _activationHandler;
        private SynchronizationContext _activationContext;
        private volatile bool _disposed;

        public SingleInstanceCoordinator(string applicationId)
        {
            if (string.IsNullOrWhiteSpace(applicationId))
            {
                throw new ArgumentException(
                    "An application identifier is required.",
                    "applicationId");
            }

            _sync = new object();
            string tokenSource = applicationId + "|" +
                GetCurrentIdentity() + "|" +
                Process.GetCurrentProcess().SessionId;
            string stableToken = CreateStableToken(tokenSource);
            string mutexName = "Local\\TheNotepad." + stableToken + ".Mutex";
            _pipeName = "TheNotepad." + stableToken + ".Activation";

            bool createdNew;
            _mutex = new Mutex(true, mutexName, out createdNew);
            bool ownsMutex = createdNew;
            if (!createdNew)
            {
                try
                {
                    ownsMutex = _mutex.WaitOne(0, false);
                }
                catch (AbandonedMutexException)
                {
                    ownsMutex = true;
                }
            }

            _ownsMutex = ownsMutex;
        }

        public bool IsPrimaryInstance
        {
            get { return _ownsMutex; }
        }

        public void StartListening(
            Action<ActivationRequest> activationHandler,
            SynchronizationContext synchronizationContext)
        {
            if (!_ownsMutex)
            {
                throw new InvalidOperationException(
                    "Only the primary instance can listen for activation.");
            }

            if (activationHandler == null)
            {
                throw new ArgumentNullException("activationHandler");
            }

            ThrowIfDisposed();
            lock (_sync)
            {
                if (_listenerThread != null)
                {
                    throw new InvalidOperationException(
                        "The activation listener has already started.");
                }

                _activationHandler = activationHandler;
                _activationContext = synchronizationContext;
                _listenerThread = new Thread(ListenForActivation);
                _listenerThread.IsBackground = true;
                _listenerThread.Name = "The Notepad activation listener";
                _listenerThread.Start();
            }
        }

        public bool TryActivatePrimary(
            IEnumerable<string> arguments,
            string workingDirectory,
            int timeoutMilliseconds)
        {
            if (_ownsMutex || _disposed)
            {
                return false;
            }

            if (timeoutMilliseconds < 0)
            {
                throw new ArgumentOutOfRangeException("timeoutMilliseconds");
            }

            ActivationRequest request = new ActivationRequest(
                workingDirectory,
                CopyArguments(arguments));
            byte[] payload = SerializeRequest(request);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);

            do
            {
                int remaining = GetRemainingMilliseconds(deadline);
                if (remaining <= 0 && timeoutMilliseconds != 0)
                {
                    break;
                }

                int connectTimeout = timeoutMilliseconds == 0
                    ? 0
                    : Math.Min(remaining, 250);
                try
                {
                    using (NamedPipeClientStream client = new NamedPipeClientStream(
                        ".",
                        _pipeName,
                        PipeDirection.Out,
                        PipeOptions.None))
                    {
                        client.Connect(connectTimeout);
                        using (BinaryWriter writer = new BinaryWriter(
                            client,
                            Encoding.UTF8))
                        {
                            writer.Write(payload.Length);
                            writer.Write(payload);
                            writer.Flush();
                            try
                            {
                                client.WaitForPipeDrain();
                            }
                            catch (PlatformNotSupportedException)
                            {
                            }
                        }
                    }

                    return true;
                }
                catch (TimeoutException)
                {
                }
                catch (IOException)
                {
                }

                if (timeoutMilliseconds == 0)
                {
                    break;
                }

                Thread.Sleep(Math.Min(
                    50,
                    Math.Max(1, GetRemainingMilliseconds(deadline))));
            }
            while (DateTime.UtcNow < deadline);

            return false;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            NamedPipeServerStream server;
            Thread listener;
            lock (_sync)
            {
                server = _activeServer;
                listener = _listenerThread;
            }

            if (server != null)
            {
                try
                {
                    server.Dispose();
                }
                catch (ObjectDisposedException)
                {
                }
            }

            if (listener != null && listener != Thread.CurrentThread)
            {
                listener.Join(1000);
            }

            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }

            _mutex.Dispose();
        }

        private void ListenForActivation()
        {
            while (!_disposed)
            {
                NamedPipeServerStream server = null;
                try
                {
                    server = CreateServer();
                    lock (_sync)
                    {
                        if (_disposed)
                        {
                            server.Dispose();
                            return;
                        }

                        _activeServer = server;
                    }

                    server.WaitForConnection();
                    if (_disposed)
                    {
                        return;
                    }

                    DispatchActivation(ReadRequest(server));
                }
                catch (ObjectDisposedException)
                {
                    if (!_disposed)
                    {
                        Thread.Sleep(50);
                    }
                }
                catch (IOException)
                {
                    if (!_disposed)
                    {
                        Thread.Sleep(50);
                    }
                }
                catch (SerializationException)
                {
                }
                catch (InvalidDataException)
                {
                }
                finally
                {
                    lock (_sync)
                    {
                        if (ReferenceEquals(_activeServer, server))
                        {
                            _activeServer = null;
                        }
                    }

                    if (server != null)
                    {
                        server.Dispose();
                    }
                }
            }
        }

        private NamedPipeServerStream CreateServer()
        {
#if NET10_0_OR_GREATER
            return new NamedPipeServerStream(
                _pipeName,
                PipeDirection.In,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.CurrentUserOnly);
#else
            SecurityIdentifier currentUser = WindowsIdentity.GetCurrent().User;
            if (currentUser == null)
            {
                return new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.None);
            }

            PipeSecurity security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(
                currentUser,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));

            return new NamedPipeServerStream(
                _pipeName,
                PipeDirection.In,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.None,
                4096,
                4096,
                security);
#endif
        }

        private void DispatchActivation(ActivationRequest request)
        {
            Action<ActivationRequest> handler = _activationHandler;
            SynchronizationContext context = _activationContext;
            if (handler == null || _disposed)
            {
                return;
            }

            if (context == null)
            {
                InvokeHandler(handler, request);
                return;
            }

            context.Post(
                delegate
                {
                    if (!_disposed)
                    {
                        InvokeHandler(handler, request);
                    }
                },
                null);
        }

        private static void InvokeHandler(
            Action<ActivationRequest> handler,
            ActivationRequest request)
        {
            try
            {
                handler(request);
            }
            catch
            {
                // Activation errors must not terminate the listener.
            }
        }

        private static ActivationRequest ReadRequest(Stream stream)
        {
            byte[] payload;
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                int length = reader.ReadInt32();
                if (length <= 0 || length > MaximumMessageBytes)
                {
                    throw new InvalidDataException(
                        "Activation message size is invalid.");
                }

                payload = reader.ReadBytes(length);
                if (payload.Length != length)
                {
                    throw new EndOfStreamException();
                }
            }

            DataContractJsonSerializer serializer =
                new DataContractJsonSerializer(typeof(ActivationRequest));
            ActivationRequest request;
            using (MemoryStream payloadStream = new MemoryStream(payload, false))
            {
                request = serializer.ReadObject(payloadStream) as ActivationRequest;
                if (payloadStream.Position != payloadStream.Length)
                {
                    throw new InvalidDataException(
                        "Activation message has trailing data.");
                }
            }

            if (request == null ||
                !request.IsSupported ||
                request.Arguments.Length > MaximumArgumentCount)
            {
                throw new InvalidDataException(
                    "Activation message is invalid or unsupported.");
            }

            return new ActivationRequest(
                request.WorkingDirectory,
                request.Arguments);
        }

        private static byte[] SerializeRequest(ActivationRequest request)
        {
            DataContractJsonSerializer serializer =
                new DataContractJsonSerializer(typeof(ActivationRequest));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, request);
                if (stream.Length > MaximumMessageBytes)
                {
                    throw new ArgumentException(
                        "The activation request is too large.",
                        "request");
                }

                return stream.ToArray();
            }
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
                if (result.Count > MaximumArgumentCount)
                {
                    throw new ArgumentException(
                        "Too many activation arguments.",
                        "arguments");
                }
            }

            return result.ToArray();
        }

        private static int GetRemainingMilliseconds(DateTime deadline)
        {
            double remaining = (deadline - DateTime.UtcNow).TotalMilliseconds;
            if (remaining <= 0)
            {
                return 0;
            }

            return (int)Math.Min(int.MaxValue, Math.Ceiling(remaining));
        }

        private static string GetCurrentIdentity()
        {
            WindowsIdentity identity = WindowsIdentity.GetCurrent();
            if (identity != null && identity.User != null)
            {
                return identity.User.Value;
            }

            return Environment.UserDomainName + "\\" + Environment.UserName;
        }

        private static string CreateStableToken(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            ulong hash = 14695981039346656037UL;
            for (int index = 0; index < bytes.Length; index++)
            {
                hash ^= bytes[index];
                hash *= 1099511628211UL;
            }

            return hash.ToString("x16");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException("SingleInstanceCoordinator");
            }
        }
    }
}
