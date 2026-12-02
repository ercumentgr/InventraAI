using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using InventraAI.Application;

namespace InventraAI.Infrastructure.AI;

public sealed record AssistantOptions(string Provider, string Model, string? ApiKey, Uri? OllamaUrl);

public sealed class InventoryAssistant(HttpClient client, AssistantOptions options) : IInventoryAssistant
{
    public string Provider => options.Provider;
    public string Model => options.Model;

    public async Task<string?> AnswerAsync(string instructions, string input, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Provider switch
        {
            "OpenAI" => "https://api.openai.com/v1/chat/completions",
            "Gemini" => $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(Model)}:generateContent",
            "Ollama" => new Uri(options.OllamaUrl!, "api/chat").AbsoluteUri,
            _ => throw new InvalidOperationException("Unknown provider.")
        });
        if (Provider == "OpenAI")
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        if (Provider == "Gemini")
            request.Headers.Add("x-goog-api-key", options.ApiKey);
        var messages = new[] { new { role = "system", content = instructions }, new { role = "user", content = input } };
        request.Content = Provider switch
        {
            "OpenAI" => JsonContent.Create(new { model = Model, messages, max_completion_tokens = 600 }),
            "Gemini" => JsonContent.Create(new
            {
                system_instruction = new { parts = new[] { new { text = instructions } } },
                contents = new[] { new { parts = new[] { new { text = input } } } },
                generationConfig = new { maxOutputTokens = 600 }
            }),
            _ => JsonContent.Create(new { model = Model, messages, stream = false, options = new { num_predict = 600 } })
        };
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            return null;
        using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct);
        var data = json!.RootElement;
        return Provider switch
        {
            "OpenAI" => data.GetProperty("choices").EnumerateArray().First().GetProperty("message").GetProperty("content").GetString(),
            "Gemini" => string.Join("\n", data.GetProperty("candidates").EnumerateArray().First().GetProperty("content")
                .GetProperty("parts").EnumerateArray().Where(p => p.TryGetProperty("text", out _)).Select(p => p.GetProperty("text").GetString())),
            _ => data.GetProperty("message").GetProperty("content").GetString()
        };
    }
}
