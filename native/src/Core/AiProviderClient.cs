// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TheNotepad.Core
{
    public sealed class AiProviderClient : IAiProviderClient, IDisposable
    {
        private static readonly Uri OpenAiEndpoint = new Uri("https://api.openai.com/v1/responses");
        private static readonly Uri AnthropicEndpoint = new Uri("https://api.anthropic.com/v1/messages");
        private static readonly Uri OpenRouterEndpoint = new Uri("https://openrouter.ai/api/v1/chat/completions");

        private const int MaximumResponseBytes = 4 * 1024 * 1024;
        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttpClient;
        private bool _disposed;

        public AiProviderClient()
            : this(CreateDefaultHandler())
        {
        }

        public AiProviderClient(HttpMessageHandler handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException("handler");
            }

            _httpClient = new HttpClient(handler, true);
            _httpClient.Timeout = TimeSpan.FromSeconds(60);
            _ownsHttpClient = true;
        }

        public AiProviderClient(HttpClient httpClient)
        {
            if (httpClient == null)
            {
                throw new ArgumentNullException("httpClient");
            }

            _httpClient = httpClient;
            _ownsHttpClient = false;
        }

        private static HttpClientHandler CreateDefaultHandler()
        {
            HttpClientHandler handler = new HttpClientHandler();
            handler.AllowAutoRedirect = false;
            return handler;
        }

        public async Task<AiProviderResponse> CompleteAsync(
            AiProviderRequest request,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateRequest(request);
            cancellationToken.ThrowIfCancellationRequested();

            using (HttpRequestMessage message = CreateRequestMessage(request))
            {
                HttpResponseMessage response;
                try
                {
                    response = await _httpClient
                        .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (TaskCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }

                    throw new AiProviderException(
                        AiProviderCatalog.GetDisplayName(request.Provider)
                        + " took too long to respond. Try again.");
                }
                catch (OperationCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }

                    throw new AiProviderException(
                        AiProviderCatalog.GetDisplayName(request.Provider)
                        + " took too long to respond. Try again.");
                }
                catch (HttpRequestException)
                {
                    throw new AiProviderException(
                        "The Notepad could not reach "
                        + AiProviderCatalog.GetDisplayName(request.Provider)
                        + ". Check your connection and try again.");
                }

                using (response)
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        throw CreateHttpError(request.Provider, response.StatusCode);
                    }
                    string responseBody = await ReadResponseBodyAsync(
                        response.Content,
                        request.Provider,
                        cancellationToken).ConfigureAwait(false);
                    return ParseResponse(request.Provider, responseBody);
                }
            }
        }

        private static async Task<string> ReadResponseBodyAsync(
            HttpContent content,
            AiProviderKind provider,
            CancellationToken cancellationToken)
        {
            if (content == null)
            {
                return string.Empty;
            }

            long? contentLength = content.Headers.ContentLength;
            if (contentLength.HasValue && contentLength.Value > MaximumResponseBytes)
            {
                throw ResponseTooLarge(provider);
            }

            using (Stream stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            using (MemoryStream buffer = new MemoryStream())
            {
                byte[] chunk = new byte[8192];
                int total = 0;
                while (true)
                {
                    int read = await stream.ReadAsync(
                        chunk,
                        0,
                        chunk.Length,
                        cancellationToken).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }
                    if (read > MaximumResponseBytes - total)
                    {
                        throw ResponseTooLarge(provider);
                    }

                    buffer.Write(chunk, 0, read);
                    total += read;
                }

                return Encoding.UTF8.GetString(buffer.ToArray());
            }
        }

        private static AiProviderException ResponseTooLarge(AiProviderKind provider)
        {
            return new AiProviderException(
                AiProviderCatalog.GetDisplayName(provider)
                + " returned a response that was too large to read safely.");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_ownsHttpClient)
            {
                _httpClient.Dispose();
            }
        }

        private static void ValidateRequest(AiProviderRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            if (!AiProviderCatalog.IsSupported(request.Provider))
            {
                throw new ArgumentException("Choose a supported AI provider.", "request");
            }

            if (string.IsNullOrWhiteSpace(request.ApiKey))
            {
                throw new ArgumentException("An API key is required.", "request");
            }

            if (request.ApiKey.Length > 32768)
            {
                throw new ArgumentException("The API key is too long.", "request");
            }

            if (request.ApiKey.IndexOf('\r') >= 0 || request.ApiKey.IndexOf('\n') >= 0)
            {
                throw new ArgumentException("The API key contains invalid characters.", "request");
            }

            if (string.IsNullOrWhiteSpace(request.Model) || request.Model.Length > 256)
            {
                throw new ArgumentException("Choose a valid AI model.", "request");
            }

            if (request.MaxOutputTokens < 64 || request.MaxOutputTokens > 8192)
            {
                throw new ArgumentOutOfRangeException(
                    "request",
                    "The output token limit must be between 64 and 8192.");
            }

            if (request.SystemPrompt == null || request.UserPrompt == null)
            {
                throw new ArgumentException("AI prompt text is required.", "request");
            }
        }

        private static HttpRequestMessage CreateRequestMessage(AiProviderRequest request)
        {
            HttpRequestMessage message;
            switch (request.Provider)
            {
                case AiProviderKind.OpenAI:
                    message = CreateOpenAiRequest(request);
                    break;
                case AiProviderKind.Anthropic:
                    message = CreateAnthropicRequest(request);
                    break;
                case AiProviderKind.OpenRouter:
                    message = CreateOpenRouterRequest(request);
                    break;
                default:
                    throw new ArgumentOutOfRangeException("request");
            }

            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return message;
        }

        private static HttpRequestMessage CreateOpenAiRequest(AiProviderRequest request)
        {
            OpenAiRequest body = new OpenAiRequest();
            body.Model = request.Model;
            body.Instructions = request.SystemPrompt;
            body.Input = request.UserPrompt;
            body.MaxOutputTokens = request.MaxOutputTokens;
            body.Store = false;

            HttpRequestMessage message = CreateJsonPost(OpenAiEndpoint, body);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey);
            return message;
        }

        private static HttpRequestMessage CreateAnthropicRequest(AiProviderRequest request)
        {
            AnthropicRequest body = new AnthropicRequest();
            body.Model = request.Model;
            body.System = request.SystemPrompt;
            body.MaxTokens = request.MaxOutputTokens;
            body.Thinking = new AnthropicThinking();
            body.Thinking.Type = "disabled";
            body.Messages = new List<ChatMessage>();
            body.Messages.Add(new ChatMessage("user", request.UserPrompt));

            HttpRequestMessage message = CreateJsonPost(AnthropicEndpoint, body);
            message.Headers.TryAddWithoutValidation("x-api-key", request.ApiKey);
            message.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            return message;
        }

        private static HttpRequestMessage CreateOpenRouterRequest(AiProviderRequest request)
        {
            OpenRouterRequest body = new OpenRouterRequest();
            body.Model = request.Model;
            body.MaxCompletionTokens = request.MaxOutputTokens;
            body.Messages = new List<ChatMessage>();
            body.Messages.Add(new ChatMessage("system", request.SystemPrompt));
            body.Messages.Add(new ChatMessage("user", request.UserPrompt));

            HttpRequestMessage message = CreateJsonPost(OpenRouterEndpoint, body);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey);
            message.Headers.TryAddWithoutValidation("X-OpenRouter-Title", "The Notepad");
            return message;
        }

        private static HttpRequestMessage CreateJsonPost<T>(Uri endpoint, T body)
        {
            HttpRequestMessage message = new HttpRequestMessage(HttpMethod.Post, endpoint);
            message.Content = new StringContent(Serialize(body), Encoding.UTF8, "application/json");
            return message;
        }

        private static string Serialize<T>(T value)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private static T Deserialize<T>(string json)
            where T : class
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json ?? string.Empty);
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream stream = new MemoryStream(bytes))
            {
                return serializer.ReadObject(stream) as T;
            }
        }

        private static AiProviderResponse ParseResponse(AiProviderKind provider, string body)
        {
            try
            {
                switch (provider)
                {
                    case AiProviderKind.OpenAI:
                        return ParseOpenAiResponse(body);
                    case AiProviderKind.Anthropic:
                        return ParseAnthropicResponse(body);
                    case AiProviderKind.OpenRouter:
                        return ParseOpenRouterResponse(body);
                    default:
                        throw new ArgumentOutOfRangeException("provider");
                }
            }
            catch (AiProviderException)
            {
                throw;
            }
            catch
            {
                throw new AiProviderException(
                    AiProviderCatalog.GetDisplayName(provider)
                    + " returned a response The Notepad could not read.");
            }
        }

        private static AiProviderResponse ParseOpenAiResponse(string body)
        {
            OpenAiResponse response = Deserialize<OpenAiResponse>(body);
            if (response == null || response.Error != null)
            {
                throw ProviderResponseError(AiProviderKind.OpenAI);
            }

            bool incomplete = string.Equals(
                response.Status,
                "incomplete",
                StringComparison.OrdinalIgnoreCase);
            bool completed = string.Equals(
                response.Status,
                "completed",
                StringComparison.OrdinalIgnoreCase);
            if (!completed && !incomplete)
            {
                throw ProviderResponseError(AiProviderKind.OpenAI);
            }

            List<string> parts = new List<string>();
            if (response.Output != null)
            {
                for (int outputIndex = 0; outputIndex < response.Output.Count; outputIndex++)
                {
                    OpenAiOutputItem output = response.Output[outputIndex];
                    if (output == null || output.Content == null)
                    {
                        continue;
                    }

                    for (int contentIndex = 0; contentIndex < output.Content.Count; contentIndex++)
                    {
                        OpenAiContent content = output.Content[contentIndex];
                        if (content != null
                            && string.Equals(content.Type, "output_text", StringComparison.OrdinalIgnoreCase)
                            && !string.IsNullOrEmpty(content.Text))
                        {
                            parts.Add(content.Text);
                        }
                    }
                }
            }

            string text = string.Join(Environment.NewLine, parts.ToArray());
            if (string.IsNullOrWhiteSpace(text))
            {
                throw ProviderResponseError(AiProviderKind.OpenAI);
            }

            return new AiProviderResponse(text, incomplete);
        }

        private static AiProviderResponse ParseAnthropicResponse(string body)
        {
            AnthropicResponse response = Deserialize<AnthropicResponse>(body);
            if (response == null)
            {
                throw ProviderResponseError(AiProviderKind.Anthropic);
            }

            if (string.Equals(response.StopReason, "refusal", StringComparison.OrdinalIgnoreCase))
            {
                throw new AiProviderException(
                    "Anthropic declined this request. Try rephrasing it.");
            }

            List<string> parts = new List<string>();
            if (response.Content != null)
            {
                for (int index = 0; index < response.Content.Count; index++)
                {
                    AnthropicContent content = response.Content[index];
                    if (content != null
                        && string.Equals(content.Type, "text", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrEmpty(content.Text))
                    {
                        parts.Add(content.Text);
                    }
                }
            }

            string text = string.Join(Environment.NewLine, parts.ToArray());
            if (string.IsNullOrWhiteSpace(text))
            {
                if (string.Equals(
                    response.StopReason,
                    "max_tokens",
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new AiProviderException(
                        "Anthropic reached the output limit before returning text. Select a smaller passage and try again.");
                }
                throw ProviderResponseError(AiProviderKind.Anthropic);
            }

            bool truncated = string.Equals(
                response.StopReason,
                "max_tokens",
                StringComparison.OrdinalIgnoreCase);
            return new AiProviderResponse(text, truncated);
        }

        private static AiProviderResponse ParseOpenRouterResponse(string body)
        {
            OpenRouterResponse response = Deserialize<OpenRouterResponse>(body);
            if (response == null || response.Error != null
                || response.Choices == null || response.Choices.Count == 0)
            {
                throw ProviderResponseError(AiProviderKind.OpenRouter);
            }

            OpenRouterChoice choice = response.Choices[0];
            if (choice == null || choice.Error != null
                || string.Equals(choice.FinishReason, "error", StringComparison.OrdinalIgnoreCase))
            {
                throw ProviderResponseError(AiProviderKind.OpenRouter);
            }

            string text = choice.Message == null ? null : choice.Message.Content;
            if (string.IsNullOrWhiteSpace(text))
            {
                throw ProviderResponseError(AiProviderKind.OpenRouter);
            }

            bool truncated = string.Equals(
                choice.FinishReason,
                "length",
                StringComparison.OrdinalIgnoreCase);
            return new AiProviderResponse(text, truncated);
        }

        private static AiProviderException ProviderResponseError(AiProviderKind provider)
        {
            return new AiProviderException(
                AiProviderCatalog.GetDisplayName(provider)
                + " could not complete that request. Try again or choose another model.");
        }

        private static AiProviderException CreateHttpError(
            AiProviderKind provider,
            HttpStatusCode statusCode)
        {
            string name = AiProviderCatalog.GetDisplayName(provider);
            int code = (int)statusCode;
            if (statusCode == HttpStatusCode.Unauthorized)
            {
                return new AiProviderException(
                    name + " rejected the API key. Check the key in AI settings.");
            }

            if (code == 402)
            {
                return new AiProviderException(
                    name + " reports insufficient credits or incomplete billing. Check the provider account.");
            }

            if (statusCode == HttpStatusCode.Forbidden)
            {
                return new AiProviderException(
                    name + " blocked the request because of access permissions or provider policy. "
                    + "Review the key permissions and the requested content.");
            }

            if (code == 429)
            {
                return new AiProviderException(
                    name + " reached a rate limit or account quota. Try again later.");
            }

            if (statusCode == HttpStatusCode.RequestTimeout || statusCode == HttpStatusCode.GatewayTimeout)
            {
                return new AiProviderException(name + " timed out. Try again.");
            }

            if (code >= 500)
            {
                return new AiProviderException(name + " is temporarily unavailable. Try again later.");
            }

            return new AiProviderException(
                name + " could not accept the request. Check the model and try again.");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException("AiProviderClient");
            }
        }

        [DataContract]
        private sealed class OpenAiRequest
        {
            [DataMember(Name = "model", Order = 1)]
            public string Model { get; set; }

            [DataMember(Name = "instructions", Order = 2)]
            public string Instructions { get; set; }

            [DataMember(Name = "input", Order = 3)]
            public string Input { get; set; }

            [DataMember(Name = "max_output_tokens", Order = 4)]
            public int MaxOutputTokens { get; set; }

            [DataMember(Name = "store", Order = 5)]
            public bool Store { get; set; }
        }

        [DataContract]
        private sealed class AnthropicRequest
        {
            [DataMember(Name = "model", Order = 1)]
            public string Model { get; set; }

            [DataMember(Name = "system", Order = 2)]
            public string System { get; set; }

            [DataMember(Name = "messages", Order = 3)]
            public List<ChatMessage> Messages { get; set; }

            [DataMember(Name = "max_tokens", Order = 4)]
            public int MaxTokens { get; set; }

            [DataMember(Name = "thinking", Order = 5)]
            public AnthropicThinking Thinking { get; set; }
        }

        [DataContract]
        private sealed class AnthropicThinking
        {
            [DataMember(Name = "type", Order = 1)]
            public string Type { get; set; }
        }

        [DataContract]
        private sealed class OpenRouterRequest
        {
            [DataMember(Name = "model", Order = 1)]
            public string Model { get; set; }

            [DataMember(Name = "messages", Order = 2)]
            public List<ChatMessage> Messages { get; set; }

            [DataMember(Name = "max_completion_tokens", Order = 3)]
            public int MaxCompletionTokens { get; set; }
        }

        [DataContract]
        private sealed class ChatMessage
        {
            public ChatMessage(string role, string content)
            {
                Role = role;
                Content = content;
            }

            [DataMember(Name = "role", Order = 1)]
            public string Role { get; set; }

            [DataMember(Name = "content", Order = 2)]
            public string Content { get; set; }
        }

        [DataContract]
        private sealed class OpenAiResponse
        {
            [DataMember(Name = "status")]
            public string Status { get; set; }

            [DataMember(Name = "error")]
            public ApiError Error { get; set; }

            [DataMember(Name = "incomplete_details")]
            public ApiError IncompleteDetails { get; set; }

            [DataMember(Name = "output")]
            public List<OpenAiOutputItem> Output { get; set; }
        }

        [DataContract]
        private sealed class OpenAiOutputItem
        {
            [DataMember(Name = "type")]
            public string Type { get; set; }

            [DataMember(Name = "content")]
            public List<OpenAiContent> Content { get; set; }
        }

        [DataContract]
        private sealed class OpenAiContent
        {
            [DataMember(Name = "type")]
            public string Type { get; set; }

            [DataMember(Name = "text")]
            public string Text { get; set; }
        }

        [DataContract]
        private sealed class AnthropicResponse
        {
            [DataMember(Name = "content")]
            public List<AnthropicContent> Content { get; set; }

            [DataMember(Name = "stop_reason")]
            public string StopReason { get; set; }
        }

        [DataContract]
        private sealed class AnthropicContent
        {
            [DataMember(Name = "type")]
            public string Type { get; set; }

            [DataMember(Name = "text")]
            public string Text { get; set; }
        }

        [DataContract]
        private sealed class OpenRouterResponse
        {
            [DataMember(Name = "error")]
            public ApiError Error { get; set; }

            [DataMember(Name = "choices")]
            public List<OpenRouterChoice> Choices { get; set; }
        }

        [DataContract]
        private sealed class OpenRouterChoice
        {
            [DataMember(Name = "message")]
            public OpenRouterMessage Message { get; set; }

            [DataMember(Name = "finish_reason")]
            public string FinishReason { get; set; }

            [DataMember(Name = "error")]
            public ApiError Error { get; set; }
        }

        [DataContract]
        private sealed class OpenRouterMessage
        {
            [DataMember(Name = "content")]
            public string Content { get; set; }
        }

        [DataContract]
        private sealed class ApiError
        {

            [DataMember(Name = "message")]
            public string Message { get; set; }

            [DataMember(Name = "reason")]
            public string Reason { get; set; }
        }
    }
}
