using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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
        using var response = await Http.PutAsJsonAsync("/v1/admin/invites", new { invites }, Json, ct);
        EnsureOk(response);
    }

    public async Task<IReadOnlyList<RemoteSubmission>> QueueAsync(CancellationToken ct)
    {
        using var response = await Http.GetAsync(new Uri("/v1/admin/queue", UriKind.Relative), ct);
        EnsureOk(response);
        var body = await response.Content.ReadFromJsonAsync<QueueBody>(Json, ct);
        return body?.Items ?? [];
    }

    public async Task<byte[]> ImageAsync(Guid submissionId, CancellationToken ct)
    {
        using var response = await Http.GetAsync(new Uri($"/v1/admin/images/{submissionId:D}", UriKind.Relative), ct);
        EnsureOk(response);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task ReportAsync(IReadOnlyList<RemoteReceipt> receipts, CancellationToken ct)
    {
        foreach (var page in receipts.Chunk(200))
        {
            using var response = await Http.PutAsJsonAsync("/v1/admin/receipts", new { items = page }, Json, ct);
            EnsureOk(response);
        }
    }

    public async Task AckAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        foreach (var page in ids.Chunk(100))
        {
            using var response = await Http.PostAsJsonAsync("/v1/admin/ack", new { ids = page }, Json, ct);
            EnsureOk(response);
        }
    }

    public void Dispose() => _http?.Dispose();

    private HttpClient Http => _http ?? throw new InvalidOperationException("Inbox is not configured.");

    private static void EnsureOk(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Inbox Worker answered {(int)response.StatusCode}.", null, response.StatusCode);
        }
    }

    private sealed record QueueBody(IReadOnlyList<RemoteSubmission> Items);
}
