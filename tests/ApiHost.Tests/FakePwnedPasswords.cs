using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace ApiHost.Tests;

// Stands in for Have I Been Pwned's Pwned Passwords range API (Identity/BreachedPasswords.cs):
// Breached is the only breached password, and Down makes the service unreachable.
public sealed class FakePwnedPasswords
{
    public const string Breached = "Tr0ub4dor&3-breached";

    public volatile bool Down;

    // The prefixes asked about: never the whole hash.
    public IList<string> Requests { get; } = new List<string>();

    public HttpMessageHandler CreateHandler() => new Handler(this);

    private sealed class Handler(FakePwnedPasswords service) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (service.Down)
            {
                throw new HttpRequestException("The service is down.");
            }

            var prefix = request.RequestUri!.Segments[^1];
            lock (service.Requests)
            {
                service.Requests.Add(prefix);
            }

#pragma warning disable CA5350 // As the service hashes.
            var breached = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Breached)));
#pragma warning restore CA5350
            var lines = new StringBuilder("0018A45C4D1DEF81644B54AB7F969B88D65:0\r\n"); // Padding.
            if (breached.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                lines.Append(breached[5..]).Append(":52579\r\n");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(lines.ToString()) });
        }
    }
}
