using System.Net;
using System.Text;
using System.Text.Json;
using Alba;

namespace ApiHost.Tests;

[Collection("api")]
public class ErrorResponseTests
{
    private readonly AppFixture _fixture;

    public ErrorResponseTests(AppFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task an_unknown_api_route_answers_404_problem_details_with_a_trace_id()
    {
        var result = await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/does-not-exist");
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });

        Assert.StartsWith("application/problem+json", result.Context.Response.ContentType, StringComparison.Ordinal);
        using var body = JsonDocument.Parse(await result.ReadAsTextAsync());
        Assert.Equal(404, body.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("traceId").GetString()));
    }

    // Clients rely on 400: see InvalidRequestBodyStatusCode in Program.cs.
    [Theory]
    [InlineData("{not json")]
    [InlineData("")]
    [InlineData("[1]")]
    public async Task a_body_that_cannot_be_read_answers_400(string sent)
    {
#if (Identity)
        const string url = "/api/auth/login";
#else
        const string url = "/api/todos";
#endif
        using var client = _fixture.Host.Server.CreateClient();
        using var content = new StringContent(sent, Encoding.UTF8, "application/json");

        var response = await client.PostAsync(url, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
