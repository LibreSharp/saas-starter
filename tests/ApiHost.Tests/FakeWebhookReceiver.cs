using System.Collections.Concurrent;
using System.Net;

namespace ApiHost.Tests;

// Stands in for the internet when the app sends webhooks (registered by AppFixture as the
// "webhooks" HTTP client's handler): records every request, and answers 200 unless told to fail.
public class FakeWebhookReceiver
{
    public sealed record Received(Uri Url, IReadOnlyDictionary<string, string> Headers, string Body);

    private readonly ConcurrentQueue<Received> _received = new();
    private readonly ConcurrentDictionary<string, HttpStatusCode> _answers = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _endless = new(StringComparer.Ordinal);

    public IReadOnlyList<Received> To(string url) => [.. _received.Where(r => r.Url.ToString() == url)];

    // How that URL answers from now on.
    public void Answer(string url, HttpStatusCode status) => _answers[url] = status;

    // From now on that URL answers 200 with a body that never ends.
    public void AnswerForEver(string url) => _endless[url] = true;

    public HttpMessageHandler CreateHandler() => new Handler(this);

    private sealed class EndlessStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Array.Fill(buffer, (byte)'a', offset, count);
            return count;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class Handler(FakeWebhookReceiver receiver) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
            receiver._received.Enqueue(new Received(request.RequestUri!, headers, await request.Content!.ReadAsStringAsync(cancellationToken)));
            if (receiver._endless.ContainsKey(request.RequestUri!.ToString()))
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new EndlessStream()) };
            }

            var status = receiver._answers.GetValueOrDefault(request.RequestUri!.ToString(), HttpStatusCode.OK);
            return new HttpResponseMessage(status) { Content = new StringContent(status == HttpStatusCode.OK ? "thanks" : "receiver is down") };
        }
    }
}
