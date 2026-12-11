using System.Net;
using System.Net.Sockets;
using System.Text;
using ApiHost.Integrations.Secrets;
using Microsoft.Extensions.Options;

namespace ApiHost.Integrations.Webhooks;

// Posts one delivery to its subscription's URL, signed, and records how the receiver answered.
public class WebhookSender(IHttpClientFactory clients, SecretProtection protection, IOptions<WebhookOptions> options, TimeProvider clock)
{
    public const string ClientName = "webhooks";
    public const string SecretPurpose = "Webhooks";

    // How much of the receiver's answer is kept.
    private const int MaxResponseLength = 1000;

    // True if the receiver answered with a 2xx status.
    public async Task<bool> SendAsync(WebhookSubscription subscription, WebhookDelivery delivery, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var secret = protection.Unprotect(SecretPurpose, subscription.Id.ToString(), subscription.ProtectedSecret);
        var id = delivery.EventId.ToString();
        using var request = new HttpRequestMessage(HttpMethod.Post, subscription.Url)
        {
            Content = new StringContent(delivery.Payload, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(WebhookSignatures.IdHeader, id);
        request.Headers.Add(WebhookSignatures.TimestampHeader, now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.Add(WebhookSignatures.SignatureHeader, WebhookSignatures.Sign(secret, id, now, delivery.Payload));

        delivery.Attempts++;
        delivery.LastAttemptAt = now;
        // For the whole exchange: the client's own timeout stops at the headers when the body is
        // read as it arrives.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Value.Timeout);
        try
        {
            // Not buffered: the receiver is whoever the organisation chose, and could answer with
            // gigabytes.
            using var response = await clients.CreateClient(ClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            delivery.StatusCode = (int)response.StatusCode;
            delivery.Response = await ReadStartAsync(response.Content, timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                delivery.DeliveredAt = now;
                return true;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            delivery.StatusCode = null;
            delivery.Response = exception is OperationCanceledException ? "No answer in time." : exception.Message;
        }

        return false;
    }

    // The first MaxResponseLength characters of the answer; the rest is never downloaded.
    private static async Task<string> ReadStartAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var start = new char[MaxResponseLength];
        var length = await reader.ReadBlockAsync(start, cancellationToken);
        return new string(start, 0, length);
    }

    // The HTTP client for webhooks: no redirects (a redirect could lead anywhere), a short timeout,
    // and, outside Development, no connections to private networks, so a webhook URL can't be used
    // to reach the app's own network or the cloud provider's metadata service. Checked on the
    // address actually connected to, after DNS, so a public name pointing at a private address is
    // refused too.
    public static void AddClient(IServiceCollection services)
        => services.AddHttpClient(ClientName, (provider, client) => client.Timeout = provider.GetRequiredService<IOptions<WebhookOptions>>().Value.Timeout)
            .ConfigurePrimaryHttpMessageHandler(provider => PrivateNetworks.PublicOnlyHandler(provider.GetRequiredService<IOptions<WebhookOptions>>().Value.AllowPrivateNetworks));
}

public static class PrivateNetworks
{
    // For requests to an address someone else chose (webhooks, client metadata documents): no
    // redirects or cookies, and connections only to public addresses. No proxy either, which would
    // do the connecting itself, past the check.
    public static SocketsHttpHandler PublicOnlyHandler(bool allowPrivate = false) => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = allowPrivate,
        ConnectCallback = allowPrivate ? null : ConnectToPublicAddressAsync,
    };

    private static async ValueTask<Stream> ConnectToPublicAddressAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
        var address = addresses.FirstOrDefault(PrivateNetworks.IsPublic)
            ?? throw new HttpRequestException($"{context.DnsEndPoint.Host} is not a public address.");
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(address, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    // False for loopback, private, link-local (including cloud metadata at 169.254.169.254),
    // carrier-grade NAT, benchmarking, documentation, multicast and unspecified addresses. IPv6
    // addresses that carry an IPv4 address (IPv4-mapped, NAT64 and 6to4) are judged by that IPv4
    // address, so they can't be used to reach a private one; Teredo is refused outright.
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return IsPublicIPv6(address);
        }

        var b = address.GetAddressBytes();
        return !(b[0] == 10
            || b[0] == 0
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
            // 192.0.0.0/24 (protocol assignments) and 192.0.2.0/24 (documentation).
            || (b[0] == 192 && b[1] == 0 && (b[2] == 0 || b[2] == 2))
            // 198.18.0.0/15 (benchmarking) and 198.51.100.0/24 (documentation).
            || (b[0] == 198 && (b[1] == 18 || b[1] == 19 || (b[1] == 51 && b[2] == 100)))
            // 203.0.113.0/24 (documentation).
            || (b[0] == 203 && b[1] == 0 && b[2] == 113)
            || b[0] >= 224);
    }

    private static bool IsPublicIPv6(IPAddress address)
    {
        if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal || address.IsIPv6Multicast || address.IsIPv6Teredo)
        {
            return false;
        }

        var v6 = address.GetAddressBytes();

        // 2001:db8::/32, documentation only.
        if (v6[0] == 0x20 && v6[1] == 0x01 && v6[2] == 0x0d && v6[3] == 0xb8)
        {
            return false;
        }

        // NAT64: 64:ff9b::/96 is judged by its IPv4 address (the last 4 bytes); the local-use
        // 64:ff9b:1::/48 is refused, since what it reaches depends on the local network.
        if (v6[0] == 0x00 && v6[1] == 0x64 && v6[2] == 0xff && v6[3] == 0x9b)
        {
            return v6[4] == 0 && v6[5] == 0 && IsPublic(new IPAddress(v6[12..]));
        }

        // 6to4 (2002::/16): the IPv4 address is bytes 2 to 5.
        if (v6[0] == 0x20 && v6[1] == 0x02)
        {
            return IsPublic(new IPAddress(v6[2..6]));
        }

        // The deprecated IPv4-compatible form (::a.b.c.d): judged by its IPv4 address.
        if (v6[..12].All(b => b == 0))
        {
            return IsPublic(new IPAddress(v6[12..]));
        }

        return true;
    }
}
