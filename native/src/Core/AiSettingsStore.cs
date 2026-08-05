// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace TheNotepad.Core
{
    public interface ISecretProtector
    {
        string Protect(string plaintext);

        string Unprotect(string protectedValue);
    }

    public sealed class AiSettingsStore
    {
        private readonly string _path;
        private readonly ISecretProtector _secretProtector;
        private readonly DataContractJsonSerializer _serializer;

        public AiSettingsStore(string path, ISecretProtector secretProtector)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("An AI settings path is required.", "path");
            }

            if (secretProtector == null)
            {
                throw new ArgumentNullException("secretProtector");
            }

            _path = System.IO.Path.GetFullPath(path);
            _secretProtector = secretProtector;
            _serializer = new DataContractJsonSerializer(typeof(PersistedAiSettings));
        }

        public string Path
        {
            get { return _path; }
        }

        public static string GetDefaultPath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(root, "TheNotepad", "settings", "ai.json");
        }

        public AiSettings Load()
        {
            if (!File.Exists(_path))
            {
                return AiSettings.CreateDefault();
            }

            try
            {
                PersistedAiSettings persisted;
                using (FileStream stream = File.Open(
                    _path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read))
                {
                    persisted = _serializer.ReadObject(stream) as PersistedAiSettings;
                }

                if (persisted == null)
                {
                    return AiSettings.CreateDefault();
                }

                return Restore(persisted);
            }
            catch
            {
                // Invalid or inaccessible settings must not block the editor.
                // A clean default also avoids surfacing provider response or key data.
                return AiSettings.CreateDefault();
            }
        }

        public void Save(AiSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }

            PersistedAiSettings persisted = CreatePersistedCopy(settings);
            byte[] bytes;
            using (MemoryStream stream = new MemoryStream())
            {
                _serializer.WriteObject(stream, persisted);
                bytes = stream.ToArray();
            }

            AtomicFileWriter.WriteAllBytes(_path, bytes, true, true);
        }

        private PersistedAiSettings CreatePersistedCopy(AiSettings source)
        {
            AiSettings normalized = Clone(source);
            normalized.Normalize();

            PersistedAiSettings persisted = new PersistedAiSettings();
            persisted.SchemaVersion = AiSettings.CurrentSchemaVersion;
            persisted.ActiveProvider = normalized.ActiveProvider;
            persisted.Providers = new List<PersistedAiProviderSettings>();

            for (int index = 0; index < normalized.Providers.Count; index++)
            {
                AiProviderSettings provider = normalized.Providers[index];
                PersistedAiProviderSettings savedProvider = new PersistedAiProviderSettings();
                savedProvider.Provider = provider.Provider;
                savedProvider.Model = provider.Model;
                savedProvider.ProtectedApiKey = ProtectApiKey(provider.ApiKey);
                persisted.Providers.Add(savedProvider);
            }

            return persisted;
        }

        private string ProtectApiKey(string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                return string.Empty;
            }

            if (apiKey.Length > 32768)
            {
                throw new ArgumentException("The API key is too long.", "settings");
            }

            string protectedValue = _secretProtector.Protect(apiKey);
            if (string.IsNullOrWhiteSpace(protectedValue)
                || string.Equals(protectedValue, apiKey, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The API key could not be protected, so the settings were not saved.");
            }

            return protectedValue;
        }

        private AiSettings Restore(PersistedAiSettings persisted)
        {
            AiSettings settings = AiSettings.CreateDefault();
            settings.SchemaVersion = persisted.SchemaVersion;
            settings.ActiveProvider = persisted.ActiveProvider;

            if (persisted.Providers != null)
            {
                for (int index = 0; index < persisted.Providers.Count; index++)
                {
                    PersistedAiProviderSettings persistedProvider = persisted.Providers[index];
                    if (persistedProvider == null
                        || !AiProviderCatalog.IsSupported(persistedProvider.Provider))
                    {
                        continue;
                    }

                    AiProviderSettings provider = settings.FindProvider(persistedProvider.Provider);
                    if (provider == null)
                    {
                        continue;
                    }

                    provider.Model = persistedProvider.Model;
                    provider.ApiKey = UnprotectApiKey(persistedProvider.ProtectedApiKey);
                }
            }

            settings.Normalize();
            return settings;
        }

        private string UnprotectApiKey(string protectedValue)
        {
            if (string.IsNullOrEmpty(protectedValue))
            {
                return string.Empty;
            }

            try
            {
                return _secretProtector.Unprotect(protectedValue) ?? string.Empty;
            }
            catch
            {
                // A key protected under another Windows account or corrupted on
                // disk is treated as missing. The encrypted value is never echoed.
                return string.Empty;
            }
        }

        private static AiSettings Clone(AiSettings source)
        {
            AiSettings clone = new AiSettings();
            clone.SchemaVersion = source.SchemaVersion;
            clone.ActiveProvider = source.ActiveProvider;
            clone.Providers = new List<AiProviderSettings>();

            if (source.Providers != null)
            {
                for (int index = 0; index < source.Providers.Count; index++)
                {
                    AiProviderSettings sourceProvider = source.Providers[index];
                    if (sourceProvider == null)
                    {
                        continue;
                    }

                    AiProviderSettings provider = new AiProviderSettings();
                    provider.Provider = sourceProvider.Provider;
                    provider.Model = sourceProvider.Model;
                    provider.ApiKey = sourceProvider.ApiKey;
                    clone.Providers.Add(provider);
                }
            }

            return clone;
        }

        [DataContract]
        private sealed class PersistedAiSettings
        {
            [DataMember(Name = "schemaVersion", Order = 1)]
            public int SchemaVersion { get; set; }

            [DataMember(Name = "activeProvider", Order = 2)]
            public AiProviderKind ActiveProvider { get; set; }

            [DataMember(Name = "providers", Order = 3)]
            public List<PersistedAiProviderSettings> Providers { get; set; }
        }

        [DataContract]
        private sealed class PersistedAiProviderSettings
        {
            [DataMember(Name = "provider", Order = 1)]
            public AiProviderKind Provider { get; set; }

            [DataMember(Name = "model", Order = 2)]
            public string Model { get; set; }

            [DataMember(Name = "protectedApiKey", Order = 3)]
            public string ProtectedApiKey { get; set; }
        }
    }
}
