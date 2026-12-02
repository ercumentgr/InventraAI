using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using InventraAI.Contracts;

namespace InventraAI.Desktop;

internal sealed class InventoryClient
{
    private readonly HttpClient http = new()
    {
        BaseAddress = GetBaseAddress(),
        Timeout = TimeSpan.FromSeconds(55)
    };
    private TokenPair? tokens;

    private static Uri GetBaseAddress()
    {
        var value = Environment.GetEnvironmentVariable("INVENTRA_API_URL") ?? "http://localhost:5080";
        var uri = new Uri(value.TrimEnd('/') + "/");
        if (uri.Scheme != Uri.UriSchemeHttps && !(uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp))
            throw new InvalidOperationException("INVENTRA_API_URL requires HTTPS outside localhost.");
        return uri;
    }

    public async Task LoginAsync(string login, string password)
    {
        using var response = await http.PostAsJsonAsync("api/auth/login", new SignInRequest(login, password));
        response.EnsureSuccessStatusCode();
        tokens = await response.Content.ReadFromJsonAsync<TokenPair>();
    }

    public async Task LogoutAsync()
    {
        try { await SendAsync(HttpMethod.Post, "api/auth/logout"); }
        finally { tokens = null; }
    }

    public async Task<T> GetAsync<T>(string path)
    {
        using var response = await RequestWithRefreshAsync(HttpMethod.Get, path, null);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public async Task<T> PostAsync<T>(string path, object body)
    {
        using var response = await RequestWithRefreshAsync(HttpMethod.Post, path, body);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public async Task SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var response = await RequestWithRefreshAsync(method, path, body);
    }

    private async Task<HttpResponseMessage> RequestWithRefreshAsync(HttpMethod method, string path, object? body)
    {
        var response = await RequestAsync(method, path, body);
        if (response.StatusCode == HttpStatusCode.Unauthorized && tokens is { } current)
        {
            response.Dispose();
            tokens = null;
            using var refresh = await http.PostAsJsonAsync("api/auth/refresh", new RefreshRequest(current.RefreshToken));
            refresh.EnsureSuccessStatusCode();
            tokens = await refresh.Content.ReadFromJsonAsync<TokenPair>();
            response = await RequestAsync(method, path, body);
        }
        if (response.IsSuccessStatusCode)
            return response;
        using (response)
            response.EnsureSuccessStatusCode();
        throw new InvalidOperationException();
    }

    public async Task<byte[]> DownloadAsync(string path)
    {
        using var response = await RequestWithRefreshAsync(HttpMethod.Get, path, null);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private async Task<HttpResponseMessage> RequestAsync(HttpMethod method, string path, object? body)
    {
        using var request = new HttpRequestMessage(method, path);
        if (tokens is { } session)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await http.SendAsync(request);
    }
}
