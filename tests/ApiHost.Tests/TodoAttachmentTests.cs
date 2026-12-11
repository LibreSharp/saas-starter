using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Alba;
using Microsoft.Extensions.DependencyInjection;
using ApiHost.Features.Todos;
using Wolverine;
using Wolverine.Tracking;
#if (Saas)
using ApiHost.Organisations;
using Microsoft.IdentityModel.JsonWebTokens;
#endif

namespace ApiHost.Tests;

// Files attached to Todos, uploaded straight to storage with signed URLs (local disk here, whose
// signed URLs the app serves at /api/files).
[Collection("api")]
public class TodoAttachmentTests(AppFixture fixture)
{
    private static readonly byte[] Pdf = "%PDF-1.7 a small test file"u8.ToArray();

    // Sends requests to signed URLs, as a browser would: no access token.
    private readonly HttpClient _browser = fixture.Host.Server.CreateClient();

    [Fact]
    public async Task a_file_is_uploaded_attached_downloaded_and_removed()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);

        var attachment = await AttachAsync(token, todoId, "Quote – March.pdf", Pdf);
        Assert.Equal("Quote – March.pdf", attachment.FileName);
        Assert.Equal("application/pdf", attachment.ContentType);
        Assert.Equal(Pdf.Length, attachment.Size);
        Assert.EndsWith(".pdf", attachment.Key, StringComparison.Ordinal);

        var listed = Assert.Single((await ListAsync(token)).Single(t => t.Id == todoId).Attachments);
        Assert.Equal(attachment.Id, listed.Id);

        // The download link saves the file under its name.
        var download = (await Send(token, s => s.Get.Url($"/api/todos/{todoId}/attachments/{attachment.Id}"))).ReadAsJson<AttachmentDownload>()!;
        using (var response = await _browser.GetAsync(download.Url, TestContext.Current.CancellationToken))
        {
            Assert.Equal(Pdf, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal("Quote – March.pdf", response.Content.Headers.ContentDisposition?.FileNameStar);
        }

        // Removing it deletes the file once that's saved.
        await fixture.Host.ExecuteAndWaitAsync(() => Send(token, s =>
        {
            s.Delete.Url($"/api/todos/{todoId}/attachments/{attachment.Id}");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        }));

        Assert.Empty((await ListAsync(token)).Single(t => t.Id == todoId).Attachments);
        Assert.Null(await fixture.Storage.GetInfoAsync(attachment.Key, CancellationToken.None));
        await Send(token, s =>
        {
            s.Get.Url($"/api/todos/{todoId}/attachments/{attachment.Id}");
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });
    }

    [Fact]
    public async Task the_upload_link_cannot_change_the_file_once_it_is_attached()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);
        var started = await StartAsync(token, todoId, "small.pdf", size: 10);
        await UploadAsync(started, new byte[10]);
        var attachment = (await FinishExpectingAsync(token, todoId, started.UploadToken, HttpStatusCode.OK))!;

        await UploadAsync(started, new byte[AppFixture.MaxAttachmentBytes + 1]);

        Assert.Equal(10, (await fixture.Storage.GetInfoAsync(attachment.Key, CancellationToken.None))!.Size);
    }

    [Fact]
    public async Task a_file_over_the_limit_is_refused_before_and_after_uploading()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);

        await Send(token, s =>
        {
            s.Post.Json(new StartAttachmentUpload("big.pdf", "application/pdf", AppFixture.MaxAttachmentBytes + 1)).ToUrl($"/api/todos/{todoId}/attachments/uploads");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });

        // Said it was small, then uploaded more: S3 and Azure can't stop that, so finishing checks.
        var started = await StartAsync(token, todoId, "big.pdf", size: 10);
        var key = KeyOf(started);
        await UploadAsync(started, new byte[AppFixture.MaxAttachmentBytes + 1]);
        await Send(token, s =>
        {
            s.Post.Json(new FinishAttachmentUpload(started.UploadToken)).ToUrl($"/api/todos/{todoId}/attachments");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });

        Assert.Null(await fixture.Storage.GetInfoAsync(key, CancellationToken.None));
        Assert.Empty((await ListAsync(token)).Single(t => t.Id == todoId).Attachments);
    }

    [Fact]
    public async Task a_todo_has_at_most_the_allowed_number_of_attachments()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);
        for (var i = 0; i < AppFixture.MaxAttachmentsPerTodo; i++)
        {
            await AttachAsync(token, todoId, $"file-{i}.pdf", Pdf);
        }

        await Send(token, s =>
        {
            s.Post.Json(new StartAttachmentUpload("one-more.pdf", "application/pdf", Pdf.Length)).ToUrl($"/api/todos/{todoId}/attachments/uploads");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
    }

    [Fact]
    public async Task finishing_needs_the_upload_token_of_this_todo_and_the_uploaded_file()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);
        var otherTodoId = await CreateTodoAsync(token);
        var started = await StartAsync(token, todoId, "notes.pdf", Pdf.Length);

        // Not uploaded yet.
        await FinishExpectingAsync(token, todoId, started.UploadToken, HttpStatusCode.BadRequest);

        await UploadAsync(started, Pdf);
        await FinishExpectingAsync(token, todoId, started.UploadToken[..^4] + "AAAA", HttpStatusCode.BadRequest);
        await FinishExpectingAsync(token, otherTodoId, started.UploadToken, HttpStatusCode.BadRequest);

        // Finishing twice (a retry after a lost response) gives the same attachment, once.
        var first = await FinishExpectingAsync(token, todoId, started.UploadToken, HttpStatusCode.OK);
        var again = await FinishExpectingAsync(token, todoId, started.UploadToken, HttpStatusCode.OK);
        Assert.Equal(first!.Id, again!.Id);
        Assert.Single((await ListAsync(token)).Single(t => t.Id == todoId).Attachments);
    }

    [Fact]
    public async Task only_a_safe_extension_is_kept_in_the_key_and_bad_details_are_refused()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);

        var started = await StartAsync(token, todoId, "../../evil name.p h p", Pdf.Length);
        Assert.Matches("/[0-9a-f]{32}$", KeyOf(started));

        foreach (var bad in new[]
        {
            new StartAttachmentUpload("", "application/pdf", 10),
            new StartAttachmentUpload("a.pdf", "not a type", 10),
            new StartAttachmentUpload("a\n.pdf", "application/pdf", 10),
            new StartAttachmentUpload("a.pdf", "application/pdf", 0),
        })
        {
            await Send(token, s =>
            {
                s.Post.Json(bad).ToUrl($"/api/todos/{todoId}/attachments/uploads");
                s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
            });
        }
    }

    [Fact]
    public async Task an_upload_that_is_never_finished_is_deleted_later_and_a_finished_one_is_kept()
    {
        var token = await GetTokenAsync();
        var todoId = await CreateTodoAsync(token);

        AttachmentUploadStarted? abandoned = null;
        var tracked = await fixture.Host.ExecuteAndWaitAsync(async () => abandoned = await StartAsync(token, todoId, "abandoned.pdf", Pdf.Length));
        await UploadAsync(abandoned!, Pdf);
        var kept = await AttachAsync(token, todoId, "kept.pdf", Pdf);

        // The check is scheduled for once the upload can no longer be finished.
        var scheduled = Assert.Single(tracked.AllRecordsInOrder(), r => r.MessageEventType == MessageEventType.Sent && r.Message is DeleteAttachmentIfUnused && r.Envelope?.ScheduledTime is not null);
        Assert.True(scheduled.Envelope!.ScheduledTime > DateTimeOffset.UtcNow + TodoAttachmentFiles.RecheckAfter - TimeSpan.FromMinutes(1));
#if (Saas)
        // It keeps the organisation, so the check finds the organisation's Todo.
        var organisationId = new JsonWebToken(token).GetClaim(OrganisationClaims.OrganisationId).Value;
        Assert.Equal(organisationId, scheduled.Envelope.TenantId);
#endif

        await RunCheckAsync(token, new DeleteAttachmentIfUnused(todoId, ((DeleteAttachmentIfUnused)scheduled.Message!).AttachmentId, KeyOf(abandoned!)));
        await RunCheckAsync(token, new DeleteAttachmentIfUnused(todoId, kept.Id, kept.Key));

        Assert.Null(await fixture.Storage.GetInfoAsync(KeyOf(abandoned!), CancellationToken.None));
        Assert.NotNull(await fixture.Storage.GetInfoAsync(kept.Key, CancellationToken.None));
    }
#if (Identity)

    [Fact]
    public async Task attachments_need_a_login()
        => await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new StartAttachmentUpload("a.pdf", "application/pdf", 10)).ToUrl($"/api/todos/{Guid.NewGuid()}/attachments/uploads");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });

    [Fact]
#if (Saas)
    public async Task another_organisations_todo_attachments_are_not_found()
#else
    public async Task another_users_todo_attachments_are_not_found()
#endif
    {
        var owner = await GetTokenAsync();
        var todoId = await CreateTodoAsync(owner);
        var attachment = await AttachAsync(owner, todoId, "private.pdf", Pdf);
        var started = await StartAsync(owner, todoId, "another.pdf", Pdf.Length);
        await UploadAsync(started, Pdf);

        var stranger = await GetTokenAsync();
        await Send(stranger, s =>
        {
            s.Post.Json(new StartAttachmentUpload("a.pdf", "application/pdf", 10)).ToUrl($"/api/todos/{todoId}/attachments/uploads");
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });
        await FinishExpectingAsync(stranger, todoId, started.UploadToken, HttpStatusCode.NotFound);
        await Send(stranger, s =>
        {
            s.Get.Url($"/api/todos/{todoId}/attachments/{attachment.Id}");
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });
        await Send(stranger, s =>
        {
            s.Delete.Url($"/api/todos/{todoId}/attachments/{attachment.Id}");
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });

        Assert.Single((await ListAsync(owner)).Single(t => t.Id == todoId).Attachments);
    }
#endif

    // With accounts, the endpoints need a bearer token; without, token is null.
    private async Task<string?> GetTokenAsync()
    {
#if (Identity)
        return await fixture.CreateUserAndGetAccessTokenAsync();
#else
        return await Task.FromResult<string?>(null);
#endif
    }

    private Task<IScenarioResult> Send(string? token, Action<Scenario> configure)
        => fixture.Host.Scenario(s =>
        {
            if (token is not null)
            {
                s.WithBearerToken(token);
            }

            configure(s);
        });

    private async Task<Guid> CreateTodoAsync(string? token)
    {
        var created = await Send(token, s =>
        {
            s.Post.Json(new CreateTodo($"With attachments {Guid.NewGuid()}")).ToUrl("/api/todos");
            s.StatusCodeShouldBe(HttpStatusCode.Created);
        });
        return JsonDocument.Parse(await created.ReadAsTextAsync()).RootElement.GetProperty("id").GetGuid();
    }

    private async Task<List<Todo>> ListAsync(string? token)
        => (await Send(token, s => s.Get.Url("/api/todos"))).ReadAsJson<List<Todo>>()!;

    private async Task<AttachmentUploadStarted> StartAsync(string? token, Guid todoId, string fileName, long size)
        => (await Send(token, s =>
        {
            s.Post.Json(new StartAttachmentUpload(fileName, "application/pdf", size)).ToUrl($"/api/todos/{todoId}/attachments/uploads");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<AttachmentUploadStarted>()!;

    // PUTs the bytes to the signed URL with the headers it came with, as the browser does.
    private async Task UploadAsync(AttachmentUploadStarted started, byte[] bytes)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, started.UploadUrl) { Content = new ByteArrayContent(bytes) };
        foreach (var (name, value) in started.Headers)
        {
            if (string.Equals(name, "Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(value);
            }
            else
            {
                request.Headers.Add(name, value);
            }
        }

        using var response = await _browser.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, $"Upload failed: {(int)response.StatusCode}");
    }

    private async Task<TodoAttachment?> FinishExpectingAsync(string? token, Guid todoId, string uploadToken, HttpStatusCode status)
    {
        var result = await Send(token, s =>
        {
            s.Post.Json(new FinishAttachmentUpload(uploadToken)).ToUrl($"/api/todos/{todoId}/attachments");
            s.StatusCodeShouldBe(status);
        });
        return status == HttpStatusCode.OK ? result.ReadAsJson<TodoAttachment>() : null;
    }

    private async Task<TodoAttachment> AttachAsync(string? token, Guid todoId, string fileName, byte[] bytes)
    {
        var started = await StartAsync(token, todoId, fileName, bytes.Length);
        await UploadAsync(started, bytes);
        return (await FinishExpectingAsync(token, todoId, started.UploadToken, HttpStatusCode.OK))!;
    }

    // The key the upload URL writes to (inside the token, which the test can read with the app's keys).
    private string KeyOf(AttachmentUploadStarted started)
        => fixture.Host.Services.GetRequiredService<AttachmentUploadTokens>().Unprotect(started.UploadToken)!.Key;

    // Runs the clean-up check as the scheduled message would: with organisations, for the
    // organisation it was sent in.
#if (Saas)
    private async Task RunCheckAsync(string? token, DeleteAttachmentIfUnused check)
    {
        var organisationId = new JsonWebToken(token).GetClaim(OrganisationClaims.OrganisationId).Value;
        await fixture.Host.ExecuteAndWaitAsync(context => context.InvokeForTenantAsync(organisationId, check));
    }
#else
    private Task RunCheckAsync(string? token, DeleteAttachmentIfUnused check)
        => fixture.Host.InvokeMessageAndWaitAsync(check);
#endif
}
