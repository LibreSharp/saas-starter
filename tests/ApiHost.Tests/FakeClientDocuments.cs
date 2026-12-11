using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace ApiHost.Tests;

// Stands in for the internet when the app fetches the description an AI assistant publishes about
// itself (registered by AppFixture as the "client-metadata" HTTP client's handler). An address
// nothing was published at answers 404.
public class FakeClientDocuments
{
    private readonly ConcurrentDictionary<string, string> _documents = new(StringComparer.Ordinal);

    public void Publish(string url, string body) => _documents[url] = body;

    public void Publish(string url, object document) => Publish(url, JsonSerializer.Serialize(document));

    public HttpMessageHandler CreateHandler() => new Handler(this);

    private sealed class Handler(FakeClientDocuments documents) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = documents._documents.TryGetValue(request.RequestUri!.ToString(), out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }
    }
}
