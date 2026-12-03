using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Griffy.Application.Common;
using Griffy.Application.Inbox;

namespace Griffy.Infrastructure.Inbox;

/// <summary>
/// HTTPS client of the inbox Worker admin channel (ADR-007). Only an https address (or http on loopback, for local
/// tests) is accepted; the pull token goes in the Authorization header and is never logged.
/// </summary>
public sealed class HttpInboxClient : IInboxClient, IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient? _http;

    public HttpInboxClient(InboxOptions options)
    {
        if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            && options.PullToken is { Length: >= 32 } token)
        {
            _http = new HttpClient { BaseAddress = new Uri(uri.GetLeftPart(UriPartial.Authority)), Timeout = TimeSpan.FromSeconds(20) };
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    public bool IsConfigured => _http is not null;

    public async Task RegisterInvitesAsync(IReadOnlyList<RemoteInvite> invites, CancellationToken ct)
    {
        using var response = await SendAsync(() => Http.PutAsJsonAsync("/v1/admin/invites", new { invites }, Json, ct));
        EnsureOk(response);
    }

    public async Task<IReadOnlyList<RemoteSubmission>> QueueAsync(CancellationToken ct)
    {
        using var response = await SendAsync(() => Http.GetAsync(new Uri("/v1/admin/queue", UriKind.Relative), ct));
        EnsureOk(response);
        var body = await response.Content.ReadFromJsonAsync<QueueBody>(Json, ct);
        return body?.Items ?? [];
    }

    public async Task<byte[]> ImageAsync(Guid submissionId, CancellationToken ct)
    {
        using var response = await SendAsync(() => Http.GetAsync(new Uri($"/v1/admin/images/{submissionId:D}", UriKind.Relative), ct));
        EnsureOk(response);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task ReportAsync(IReadOnlyList<RemoteReceipt> receipts, CancellationToken ct)
    {
        foreach (var page in receipts.Chunk(200))
        {
            using var response = await SendAsync(() => Http.PutAsJsonAsync("/v1/admin/receipts", new { items = page }, Json, ct));
            EnsureOk(response);
        }
    }

    public async Task AckAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        foreach (var page in ids.Chunk(100))
        {
            using var response = await SendAsync(() => Http.PostAsJsonAsync("/v1/admin/ack", new { ids = page }, Json, ct));
            EnsureOk(response);
        }
    }

    public void Dispose() => _http?.Dispose();

    private HttpClient Http => _http ?? throw new InvalidOperationException("Inbox is not configured.");

    /// <summary>A Worker that is off or unreachable becomes a friendly 503 instead of an unexpected error.</summary>
    private static async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            return await send();
        }
        catch (HttpRequestException)
        {
            throw new UnavailableException(Offline);
        }
        catch (TaskCanceledException exception) when (exception.InnerException is TimeoutException)
        {
            throw new UnavailableException(Offline);
        }
    }

    private const string Offline =
        "O Worker da fila não respondeu. Na sua máquina, rode `pnpm inbox:local`; em produção, confira o Worker na Cloudflare.";

    private static void EnsureOk(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new UnavailableException(
                $"O Worker da fila recusou o pedido ({(int)response.StatusCode}). Confira Inbox:BaseUrl e Inbox:PullToken nos user-secrets (os mesmos do Worker).");
        }
    }

    private sealed record QueueBody(IReadOnlyList<RemoteSubmission> Items);
}
