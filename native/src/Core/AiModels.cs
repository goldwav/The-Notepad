// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace TheNotepad.Core
{
    public enum AiProviderKind
    {
        OpenAI = 0,
        Anthropic = 1,
        OpenRouter = 2
    }

    public enum AiQuickAction
    {
        Custom = 0,
        PrioritizeTasks = 1,
        RewriteClearly = 2,
        ImproveCode = 3,
        CheckQuality = 4
    }

    public static class AiProviderCatalog
    {
        public const string DefaultOpenAiModel = "gpt-5.6-terra";
        public const string DefaultAnthropicModel = "claude-sonnet-5";
        public const string DefaultOpenRouterModel = "~anthropic/claude-haiku-latest";

        public static string GetDisplayName(AiProviderKind provider)
        {
            switch (provider)
            {
                case AiProviderKind.OpenAI:
                    return "OpenAI";
                case AiProviderKind.Anthropic:
                    return "Anthropic";
                case AiProviderKind.OpenRouter:
                    return "OpenRouter";
                default:
                    return "AI provider";
            }
        }

        public static string GetDefaultModel(AiProviderKind provider)
        {
            switch (provider)
            {
                case AiProviderKind.OpenAI:
                    return DefaultOpenAiModel;
                case AiProviderKind.Anthropic:
                    return DefaultAnthropicModel;
                case AiProviderKind.OpenRouter:
                    return DefaultOpenRouterModel;
                default:
                    throw new ArgumentOutOfRangeException("provider");
            }
        }

        internal static bool IsSupported(AiProviderKind provider)
        {
            return provider == AiProviderKind.OpenAI
                || provider == AiProviderKind.Anthropic
                || provider == AiProviderKind.OpenRouter;
        }
    }

    [DataContract]
    public sealed class AiProviderSettings
    {
        public AiProviderSettings()
        {
            Model = string.Empty;
            ApiKey = string.Empty;
        }

        public AiProviderSettings(AiProviderKind provider, string model)
            : this()
        {
            Provider = provider;
            Model = model;
        }

        [DataMember(Order = 1)]
        public AiProviderKind Provider { get; set; }

        [DataMember(Order = 2)]
        public string Model { get; set; }

        // API keys are intentionally excluded from every public settings
        // serialization path. AiSettingsStore persists only protected values.
        [IgnoreDataMember]
        public string ApiKey { get; set; }
    }

    [DataContract]
    public sealed class AiSettings
    {
        public const int CurrentSchemaVersion = 1;

        public AiSettings()
        {
            SchemaVersion = CurrentSchemaVersion;
            ActiveProvider = AiProviderKind.OpenAI;
            Providers = new List<AiProviderSettings>();
        }

        [DataMember(Order = 1)]
        public int SchemaVersion { get; set; }

        [DataMember(Order = 2)]
        public AiProviderKind ActiveProvider { get; set; }

        [DataMember(Order = 3)]
        public List<AiProviderSettings> Providers { get; set; }

        public static AiSettings CreateDefault()
        {
            AiSettings settings = new AiSettings();
            settings.Providers.Add(new AiProviderSettings(
                AiProviderKind.OpenAI,
                AiProviderCatalog.DefaultOpenAiModel));
            settings.Providers.Add(new AiProviderSettings(
                AiProviderKind.Anthropic,
                AiProviderCatalog.DefaultAnthropicModel));
            settings.Providers.Add(new AiProviderSettings(
                AiProviderKind.OpenRouter,
                AiProviderCatalog.DefaultOpenRouterModel));
            return settings;
        }

        public AiProviderSettings FindProvider(AiProviderKind provider)
        {
            if (Providers == null)
            {
                return null;
            }

            for (int index = 0; index < Providers.Count; index++)
            {
                AiProviderSettings candidate = Providers[index];
                if (candidate != null && candidate.Provider == provider)
                {
                    return candidate;
                }
            }

            return null;
        }

        public void Normalize()
        {
            SchemaVersion = CurrentSchemaVersion;
            if (!AiProviderCatalog.IsSupported(ActiveProvider))
            {
                ActiveProvider = AiProviderKind.OpenAI;
            }

            List<AiProviderSettings> normalized = new List<AiProviderSettings>();
            AddNormalizedProvider(normalized, AiProviderKind.OpenAI);
            AddNormalizedProvider(normalized, AiProviderKind.Anthropic);
            AddNormalizedProvider(normalized, AiProviderKind.OpenRouter);
            Providers = normalized;
        }

        private void AddNormalizedProvider(
            List<AiProviderSettings> destination,
            AiProviderKind provider)
        {
            AiProviderSettings source = FindProvider(provider);
            AiProviderSettings normalized = new AiProviderSettings();
            normalized.Provider = provider;
            normalized.Model = source == null ? string.Empty : source.Model;
            normalized.ApiKey = source == null ? string.Empty : source.ApiKey;

            if (string.IsNullOrWhiteSpace(normalized.Model))
            {
                normalized.Model = AiProviderCatalog.GetDefaultModel(provider);
            }
            else
            {
                normalized.Model = normalized.Model.Trim();
            }

            if (normalized.Model.Length > 256)
            {
                normalized.Model = normalized.Model.Substring(0, 256);
            }

            if (normalized.ApiKey == null)
            {
                normalized.ApiKey = string.Empty;
            }

            destination.Add(normalized);
        }
    }

    public sealed class AiEditorContext
    {
        public AiEditorContext()
        {
            Title = string.Empty;
            Text = string.Empty;
        }

        public string Title { get; set; }

        public string Text { get; set; }

        public bool IsSelection { get; set; }
    }

    public sealed class AiAssistantRequest
    {
        public AiAssistantRequest()
        {
            Model = string.Empty;
            ApiKey = string.Empty;
            Instruction = string.Empty;
            Context = new AiEditorContext();
            MaxOutputTokens = 1200;
        }

        public AiProviderKind Provider { get; set; }

        public string Model { get; set; }

        public string ApiKey { get; set; }

        public AiQuickAction Action { get; set; }

        public string Instruction { get; set; }

        public AiEditorContext Context { get; set; }

        public int MaxOutputTokens { get; set; }
    }

    public sealed class AiPrompt
    {
        internal AiPrompt(string systemPrompt, string userPrompt)
        {
            SystemPrompt = systemPrompt;
            UserPrompt = userPrompt;
        }

        public string SystemPrompt { get; private set; }

        public string UserPrompt { get; private set; }
    }

    public sealed class AiProviderRequest
    {
        public AiProviderRequest()
        {
            Model = string.Empty;
            ApiKey = string.Empty;
            SystemPrompt = string.Empty;
            UserPrompt = string.Empty;
            MaxOutputTokens = 1200;
        }

        public AiProviderKind Provider { get; set; }

        public string Model { get; set; }

        public string ApiKey { get; set; }

        public string SystemPrompt { get; set; }

        public string UserPrompt { get; set; }

        public int MaxOutputTokens { get; set; }
    }

    public sealed class AiProviderResponse
    {
        public AiProviderResponse(string text, bool wasTruncated)
        {
            Text = text ?? string.Empty;
            WasTruncated = wasTruncated;
        }

        public string Text { get; private set; }

        public bool WasTruncated { get; private set; }
    }

    public sealed class AiAssistantResult
    {
        internal AiAssistantResult(
            string answer,
            string replacementText,
            bool hasReplacement,
            bool wasTruncated)
        {
            Answer = answer ?? string.Empty;
            ReplacementText = replacementText ?? string.Empty;
            HasReplacement = hasReplacement;
            WasTruncated = wasTruncated;
        }

        public string Answer { get; private set; }

        public string ReplacementText { get; private set; }

        public bool HasReplacement { get; private set; }

        public bool WasTruncated { get; private set; }
    }

    public sealed class AiProviderException : Exception
    {
        public AiProviderException(string message)
            : base(message)
        {
        }
    }
}
