using System.Net;
using System.Net.Sockets;
using Griffy.Application.Common;
using Griffy.Application.Inbox;
using Griffy.Infrastructure.Inbox;
using Shouldly;

namespace Griffy.Api.Tests;

/// <summary>Regression: "Buscar envios" with the Worker off used to end in an unexpected error (HttpRequestException).</summary>
public sealed class InboxClientTests
{
    [Fact]
    public async Task Worker_that_is_off_becomes_a_friendly_unavailable_error()
    {
        using var client = new HttpInboxClient(new InboxOptions { BaseUrl = $"http://127.0.0.1:{FreePort()}", PullToken = new string('a', 64) });
        var error = await Should.ThrowAsync<UnavailableException>(() => client.QueueAsync(TestContext.Current.CancellationToken));
        error.Message.ShouldContain("pnpm inbox:local");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port; // closed again before the call: nothing listens there
    }
}
