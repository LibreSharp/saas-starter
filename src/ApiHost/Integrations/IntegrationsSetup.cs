using ApiHost.Identity;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Integrations.Mcp;
using ApiHost.Integrations.OAuth;
using ApiHost.Integrations.Secrets;
using ApiHost.Integrations.Webhooks;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.AspNetCore.Authentication;
using Wolverine;
using Wolverine.ErrorHandling;

namespace ApiHost.Integrations;

// Ways for other programs to work with an organisation's data: API keys, an MCP endpoint for AI
// assistants, outgoing webhooks, and encrypted secrets. See docs/integrations.md.
public static class IntegrationsSetup
{
    public const string McpPath = "/mcp";

    // The default authentication scheme: an "Authorization: Bearer sk_..." request is checked as an
    // API key, anything else as a JWT.
    private const string BearerOrApiKey = "BearerOrApiKey";
    private const string McpCredentials = "McpCredentials";

    public static void AddIntegrations(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ApiKeyOptions>(configuration.GetSection(ApiKeyOptions.SectionName));
        services.Configure<WebhookOptions>(configuration.GetSection(WebhookOptions.SectionName));
        services.Configure<IncomingWebhookOptions>(configuration.GetSection(IncomingWebhookOptions.SectionName));
        services.Configure<McpOptions>(configuration.GetSection(McpOptions.SectionName));
        AddOAuth(services, configuration);
        services.AddScoped<IApiKeyStore, ApiKeyStore>();
        services.AddScoped<IWebhookStore, WebhookStore>();
        services.AddScoped<ISecretStore, SecretStore>();
        services.AddScoped<IMcpToolCallLog, McpToolCallLog>();
        services.AddScoped<OrganisationSecrets>();
        services.AddSingleton<SecretProtection>();
        services.AddScoped<WebhookSender>();
        services.AddScoped<ApiHost.DataExport.IOrganisationDataSource, IntegrationsExportData>();
        WebhookSender.AddClient(services);
        services.ConfigureWolverine(opts =>
        {
            opts.CodeGeneration.AlwaysUseServiceLocationFor<IApiKeyStore>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<IWebhookStore>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<ISecretStore>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<IMcpToolCallLog>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<OrganisationSecrets>();
            opts.CodeGeneration.AlwaysUseServiceLocationFor<WebhookSender>();

            // A receiver that fails gets the delivery again later: after a minute, then 5 and 30
            // minutes, 2 hours and 8 hours. Then it's parked with the failed messages (the back
            // office), and an owner can still resend it.
            opts.OnException<WebhookDeliveryFailedException>().ScheduleRetry(
                TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2), TimeSpan.FromHours(8));
        });

        AddCredentials(services);

        // After IdentityJwtSetup's (and Identity's own) defaults.
        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = BearerOrApiKey;
            options.DefaultAuthenticateScheme = BearerOrApiKey;
            options.DefaultChallengeScheme = BearerOrApiKey;
        });

        AddMcp(services);
    }

    // The MCP endpoint (the official C# SDK, Apache-2.0). Stateless: each request stands alone,
    // so it works behind a load balancer with no session affinity.
    private static void AddMcp(IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<McpSessions>();
        services.AddMcpServer()
            .WithHttpTransport(options => options.Stateless = true)
            // Every class marked [McpServerToolType], [McpServerResourceType] or
            // [McpServerPromptType] is found, as endpoints are.
            .WithToolsFromAssembly(typeof(IntegrationsSetup).Assembly)
            .WithResourcesFromAssembly(typeof(IntegrationsSetup).Assembly)
            .WithPromptsFromAssembly(typeof(IntegrationsSetup).Assembly)
            // [Authorize] on a tool, resource or prompt works as it does on an endpoint.
            .AddAuthorizationFilters()
            // Every tool call, resource read and prompt is recorded for the organisation's owners
            // (McpToolCall), the refused ones too, and tools that change things are refused to keys
            // that can only read.
            .WithRequestFilters(filters => filters
                .AddCallToolFilter(McpToolCallLogging.ToolCalls)
                .AddCallToolFilter(McpRules.RequireWriteScope)
                .AddReadResourceFilter(McpToolCallLogging.ResourceReads)
                .AddGetPromptFilter(McpToolCallLogging.Prompts));
    }

    // API keys and OAuth access tokens, beside the user's own JWT; and the challenge /mcp answers with.
    private static void AddCredentials(IServiceCollection services)
    {
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, _ => { })
            // No display name, so it isn't offered as a sign-in provider (Identity lists schemes that have one).
            .AddPolicyScheme(BearerOrApiKey, displayName: null, options => options.ForwardDefaultSelector = context =>
                ApiKeyAuthenticationHandler.KeyFrom(context.Request) is null
                    ? JwtBearerDefaults.AuthenticationScheme
                    : ApiKeyAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, OAuthAuthenticationHandler>(OAuthAuthenticationHandler.SchemeName, _ => { })
            // What /mcp accepts: an API key or an access token from the authorization server, not a user's login.
            .AddPolicyScheme(McpCredentials, displayName: null, options => options.ForwardDefaultSelector = context =>
                OAuthAuthenticationHandler.TokenFrom(context.Request) is null
                    ? ApiKeyAuthenticationHandler.SchemeName
                    : OAuthAuthenticationHandler.SchemeName)
            .AddMcpResourceChallenge();
    }

    // The authorization server's storage (Features/Integrations/OAuthEndpoints.cs).
    private static void AddOAuth(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OAuthOptions>(configuration.GetSection(OAuthOptions.SectionName));
        services.AddScoped<IOAuthStore, OAuthStore>();
        ClientMetadataDocuments.Add(services);
        services.AddScoped<IEndsWithSessions, OAuthConnectionsEndWithSessions>();
        services.AddSingleton<OAuthPruning>();
        services.AddHostedService(provider => provider.GetRequiredService<OAuthPruning>());
        services.ConfigureWolverine(opts => opts.CodeGeneration.AlwaysUseServiceLocationFor<IOAuthStore>());
    }

    // Tells an MCP client where to sign in: a 401 from /mcp carries the address of the
    // protected-resource metadata (RFC 9728), which names the authorization server. This scheme
    // only challenges and serves that document; it authenticates nothing.
    private static AuthenticationBuilder AddMcpResourceChallenge(this AuthenticationBuilder builder)
        // No display name, so it isn't offered as a sign-in provider either.
        => builder.AddMcp(McpAuthenticationDefaults.AuthenticationScheme, displayName: null!, options =>
        {
            // Authenticating goes to an API key or an access token: a user's login isn't accepted at /mcp.
            options.ForwardAuthenticate = McpCredentials;
            options.Events.OnResourceMetadataRequest = context =>
            {
                context.ResourceMetadata = McpResource.Metadata(context.HttpContext);
                return Task.CompletedTask;
            };
        });

    // After UseAuthentication, before UseAuthorization.
    public static void UseApiKeyRestrictions(this IApplicationBuilder app) => app.UseMiddleware<ApiKeyRestrictions>();

    // Only API keys and access tokens can use the MCP endpoint, and only while the organisation
    // allows AI assistants (AiAssistantAccess): otherwise 403 Forbidden.
    public static void MapIntegrations(this IEndpointRouteBuilder app)
        => app.MapMcp(McpPath).RequireAuthorization(new AuthorizationPolicyBuilder(McpAuthenticationDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(AiAssistantAccess.AllowedAsync)
            .Build());
}

// An organisation's keys, webhooks, secrets and AI assistants' tool calls go with it.
public static class DeleteIntegrationsOfDeletedOrganisationHandler
{
    public static async Task Handle(OrganisationDeleted message, IApiKeyStore keys, IWebhookStore webhooks, ISecretStore secrets, IOAuthStore oauth, IMcpToolCallLog toolCalls, CancellationToken cancellationToken)
    {
        await toolCalls.DeleteOrganisationAsync(message.OrganisationId, cancellationToken);
        await keys.DeleteOrganisationAsync(message.OrganisationId, cancellationToken);
        await oauth.DeleteOfOrganisationAsync(message.OrganisationId, cancellationToken);
        await webhooks.DeleteOrganisationAsync(message.OrganisationId, cancellationToken);
        await secrets.DeleteOrganisationAsync(message.OrganisationId, cancellationToken);
    }
}

// What an account connected (AI assistants and other apps it approved) goes with it.
public static class DeleteOAuthOfDeletedAccountHandler
{
    public static Task Handle(AccountDeleted message, IOAuthStore store, CancellationToken cancellationToken)
        => store.DeleteOfUserAsync(message.UserId, cancellationToken);
}
