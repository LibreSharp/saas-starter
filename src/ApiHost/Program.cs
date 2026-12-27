using ApiHost.Localization;
using JasperFx;
using JasperFx.CodeGeneration;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
#if (IsMarten)
using ApiHost.Data.Marten;
#elif (IsEfCore)
using ApiHost.Data.EfCore;
#endif
using Wolverine;
using Wolverine.FluentValidation;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using Wolverine.SignalR;
using ApiHost.Analytics;
using ApiHost.ClientApp;
using ApiHost.Errors;
using ApiHost.Features.Todos;
using ApiHost.Legal;
using ApiHost.Observability;
using ApiHost.Realtime;
#if (Saas)
using ApiHost.Integrations;
using ApiHost.Organisations;
#endif
using ApiHost.Security;
using ApiHost.Storage;
#if (Identity)
using ApiHost.Identity;
using ApiHost.Notifications;
using ApiHost.Pictures;
#endif

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddErrorResponses();
builder.AddAppOpenTelemetry();

// Files people upload: local disk, S3-compatible storage or Azure Blob (Storage:Provider; see
// docs/file-storage.md).
builder.Services.AddFileStorage(builder.Configuration);

// Files attached to Todos, uploaded with signed URLs (Features/Todos/TodoAttachments.cs).
builder.Services.Configure<AttachmentOptions>(builder.Configuration.GetSection(AttachmentOptions.SectionName));
// The languages of the server's own texts (Localization/).
builder.Services.AddAppLocalization(builder.Configuration);
builder.Services.AddSingleton<AttachmentUploadTokens>();

// Google Tag Manager and cookie consent, off unless Analytics:GoogleTagManagerId is set
// (docs/analytics.md).
builder.Services.AddAnalytics(builder.Configuration);

// The terms and privacy policy, linked in the footer and accepted with an account
// (Legal/LegalOptions.cs).
builder.Services.AddLegal(builder.Configuration);

#if (IsMarten)
builder.Services.AddMartenPersistence(builder.Configuration);
#endif

builder.Host.UseWolverine(opts =>
{
    // Where Wolverine finds endpoints and handlers (and puts its generated code). Without it, it's
    // the entry assembly, which in the tests (xUnit v3 test projects are programs) is the tests'.
    opts.ApplicationAssembly = typeof(Program).Assembly;

    // Each handler of a message gets its own chain, queue, transaction and retries (always, since
    // Wolverine 7): when an account or organisation is deleted, each feature's clean-up
    // (AccountDeleted, OrganisationDeleted) commits, fails and is retried on its own, so one
    // failing doesn't undo or block the others.

#if (IsEfCore)
    opts.UseEfCorePersistence(builder.Configuration);

#endif
    // Commit the unit of work (Marten session / EF Core DbContext) after any handler or
    // endpoint that uses it, together with any messages it sent (transactional outbox).
    opts.Policies.AutoApplyTransactions();

    // Store messages on local queues in the database (the durable inbox/outbox), so a
    // cascaded message like TodoCompleted survives a crash or restart.
    opts.Policies.UseDurableLocalQueues();

    // Register the app's FluentValidation validators (e.g. CreateTodoValidator).
    opts.UseFluentValidation();

    // Realtime updates: AppHub is a SignalR hub that is also a Wolverine transport, and
    // TodoChanged, TodoReminder (and, with accounts, NotificationAdded) messages are pushed to connected browsers through it.
    opts.UseSignalR<AppHub>();
    opts.PublishMessage<TodoChanged>().ToSignalR();
    opts.PublishMessage<TodoReminder>().ToSignalR();
#if (Identity)
    opts.PublishMessage<NotificationAdded>().ToSignalR();
#endif
});

#if (IsEfCore)
// Apply EF Core migrations at startup (before anything else that uses the database).
builder.Services.AddHostedService<MigrateDatabaseOnStartup>();

#endif
// Code generation: Development (and the tests) generate Wolverine's handler code at
// runtime, so changes need no extra step. Production loads code that `dotnet publish`
// generated ahead of time (see the GenerateWolverineCode target in the .csproj), for a
// faster start; it fails at startup, not on the first request, if any of it is missing.
builder.Services.CritterStackDefaults(x =>
{
    x.Production.GeneratedCodeMode = TypeLoadMode.Static;
    x.Production.AssertAllPreGeneratedTypesExist = true;
});

builder.Services.AddWolverineHttp();

// HTTPS only, outside Development: browsers are told to use HTTPS for this host and its subdomains
// for a year (HSTS; sent over HTTPS only). Serve every subdomain over HTTPS before going live.
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});

// Health checks for load balancers and container platforms: /health/live says the process is
// running; /health/ready also checks that PostgreSQL is reachable. The connection string is read
// when a check runs, so configuration supplied later (tests, environment variables) is used.
builder.Services.AddHealthChecks()
#if (IsMarten)
    .AddNpgSql(sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Marten")!, name: "postgres", tags: ["ready"]);
#else
    .AddNpgSql(sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Postgres")!, name: "postgres", tags: ["ready"]);
#endif

#if (Identity)
builder.Services.AddIdentityJwt(builder.Configuration, builder.Environment);
#endif

var app = builder.Build();

// Errors are ProblemDetails JSON with a trace ID (see Errors/ErrorResponses.cs).
app.UseErrorResponses();

// Each request in the language the client asks for (Localization/LocalizationSetup.cs).
app.UseAppLocalization();

if (app.Environment.IsDevelopment())
{
    // The OpenAPI document (/openapi/v1.json; also used by the client's `npm run gen:api`), and
    // an interactive API reference to browse and try the endpoints at /scalar.
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Development (including the tests) runs over plain HTTP with no HTTPS port to redirect
// to; the middleware would only log a warning on every run.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    app.UseHsts();
}

app.UseSecurityHeaders();

// Failed sign-ins, refused requests and rate limits in the logs (Security/SecurityEvents.cs).
app.UseSecurityEventLogging();

// Another site's page can't connect to the hub (Realtime/HubOriginCheck.cs).
app.UseHubOriginCheck();

#if (Identity)
app.UseAuthentication();
#if (Saas)
// API keys only reach the paths they're for, and read-only keys only read.
app.UseApiKeyRestrictions();
#endif
app.UseAuthorization();
app.UseRateLimiter();
// Accounts:RequireTwoFactor: until it's set up, an account can do nothing else.
app.UseRequiredTwoFactor();
#endif

app.MapWolverineEndpoints(opts =>
{
    // A body that can't be read (malformed, empty or the wrong type) is a bad request like the
    // others: 400, where Wolverine's own default is 422.
    opts.InvalidRequestBodyStatusCode = StatusCodes.Status400BadRequest;

    // The retry rules of UseWolverine are for messages. Applied to requests as well, one could run
    // twice, or hold the caller while it waits to retry.
    opts.ApplyGlobalErrorPolicies = false;

    // Wolverine 7's defaults that the API relies on: a request's validator runs before the
    // endpoint (UseFluentValidation, above) and failures answer 400 ProblemDetails; so do a query
    // value that doesn't parse (?page=abc for an int), a header that doesn't, and a missing body.
#if (Saas)

    // Multi-tenancy: each request works in one organisation, found by the app's ITenantResolvers
    // (Organisations/TenantResolution.cs): the one named in its access token, unless an app or
    // library adds others. Wolverine opens Marten sessions and EF Core DbContexts for that tenant,
    // so tenanted data (Todos) is filtered to it, and messages the request sends carry it on to
    // their handlers.
    opts.TenantId.DetectWith<TenantResolvers>();
#endif
});

#if (Identity)
// The hub (MapWolverineSignalRHub is MapHub with no options). Authentication only runs when a
// connection opens, so without CloseOnAuthenticationExpiration a connection would outlive its
// access token: a removed member, a deleted organisation or a locked account would keep receiving
// live updates for as long as the tab stays open. The browser reconnects with a fresh token.
app.MapHub<AppHub>(AppHub.Path, options => options.CloseOnAuthenticationExpiration = true);
#else
app.MapWolverineSignalRHub<AppHub>(AppHub.Path);
#endif

#if (Saas)
// The MCP endpoint (/mcp), for AI assistants with an API key.
app.MapIntegrations();

#endif
// The signed upload and download URLs of local disk storage (/api/files).
app.MapLocalFiles();
#if (Identity)
// Profile pictures and organisation logos (/media).
app.MapPictures();
#endif

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

// Production: serve the built React app, with real 404s, robots.txt and sitemap.xml (see
// ClientApp/ClientAppHosting.cs). In Development the Vite dev server serves it.
if (!app.Environment.IsDevelopment())
{
    app.MapClientApp();
}

return await app.RunJasperFxCommands(args);

public partial class Program;
