using ApiHost.Features.Todos;
#if (Identity)
using ApiHost.Features.Admin;
using ApiHost.Identity;
using ApiHost.Notifications;
#endif
#if (Saas)
using ApiHost.Billing;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Integrations.Mcp;
using ApiHost.Integrations.OAuth;
using ApiHost.Integrations.Secrets;
using ApiHost.Integrations.Webhooks;
using ApiHost.Organisations;
using JasperFx.MultiTenancy;
using Weasel.Postgresql;
using Weasel.Postgresql.Tables;
#endif
using JasperFx.Events.Projections;
using JasperFx.OpenTelemetry;
using Marten;
using Wolverine.Marten;

namespace ApiHost.Data.Marten;

public static class MartenPersistence
{
    public static void AddMartenPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMartenDataProtection();
        services.AddMarten(opts =>
        {
            opts.Connection(configuration.GetConnectionString("Marten")
                ?? throw new InvalidOperationException("Missing 'Marten' connection string"));
            opts.UseSystemTextJsonForSerialization();

            // Trace Marten's database work (exported by OpenTelemetry; see Observability/).
            opts.OpenTelemetry.TrackConnections = TrackLevel.Normal;

            // Todos are event-sourced. The inline snapshot keeps a Todo document up to date
            // in the same transaction as each appended event, so queries read documents
            // instead of replaying streams.
            opts.Projections.Snapshot<Todo>(SnapshotLifecycle.Inline);

#if (Identity)
            opts.Schema.For<RefreshToken>()
                .Index(t => t.TokenHash, x => x.IsUnique = true)
                .Index(t => t.UserId);

            opts.Schema.For<Todo>()
                .Index(t => t.OwnerId);

            // The back office's audit log (Features/Admin/AuditLog.cs).
            opts.Schema.For<AuditEntry>()
                .Index(e => e.At)
                .Index(e => e.TargetId);

            // Notifications (Notifications/), and which ones each user wants emailed.
            opts.Schema.For<Notification>().Index(n => n.UserId);
            opts.Schema.For<NotificationPreferences>();

            // Each user's preferences (Identity/UserPreferences.cs).
            opts.Schema.For<StoredUserPreferences>();
#endif
#if (Saas)

            ConfigureOrganisations(opts);
#endif
#if (Saas)
        })
            // Creates the tables at startup, including billing_usage, which Marten doesn't create
            // on first use as it does for documents.
            .ApplyAllDatabaseChangesOnStartup()
            .IntegrateWithWolverine();
#else
        }).IntegrateWithWolverine();
#endif
    }
#if (Saas)

    // Organisations, billing and integrations.
    private static void ConfigureOrganisations(StoreOptions opts)
    {
        // Organisations: Todos, and their event streams, belong to one organisation each
        // (conjoined multi-tenancy: a tenant id column in the same tables). Wolverine opens
        // each session for the request's organisation, so queries only see its data.
        opts.Events.TenancyStyle = TenancyStyle.Conjoined;
        opts.Schema.For<Todo>().MultiTenanted();

        opts.Schema.For<Membership>()
            .Index(m => m.UserId)
            .UniqueIndex(m => m.OrganisationId, m => m.UserId);

        opts.Schema.For<OrganisationInvitation>()
            .Index(i => i.OrganisationId)
            .UniqueIndex(i => i.TokenHash!);

        // Billing: accounts are documents; PerPeriod usage is a plain table that BillingStore
        // adds to with one SQL statement, so requests at the same moment can't pass a limit.
        opts.Schema.For<BillingAccount>().Index(a => a.CustomerId!);
        opts.Schema.For<BillingInvoice>().Index(i => i.OrganisationId);
        opts.Schema.For<PaymentEventRecord>();
        opts.Schema.For<FeatureOverride>();
        var usage = new Table(new PostgresqlObjectName(opts.DatabaseSchemaName, BillingStore.UsageTable, SchemaUtils.IdentifierUsage.General));
        usage.AddColumn<Guid>("organisation_id").AsPrimaryKey();
        usage.AddColumn<string>("limit_name").AsPrimaryKey();
        usage.AddColumn<DateTimeOffset>("period_start").AsPrimaryKey();
        usage.AddColumn<int>("used").NotNull();
        opts.Storage.ExtendedSchemaObjects.Add(usage);

        // Integrations: API keys are found by the hash of the key.
        opts.Schema.For<ApiKey>()
            .UniqueIndex(k => k.SecretHash)
            .Index(k => k.OrganisationId);
        // The sign-in of AI assistants and other apps (Integrations/OAuth): tokens are found by hash,
        // and a code or refresh token is used once (optimistic concurrency settles two at the same moment).
        opts.Schema.For<OAuthGrant>().Index(g => g.UserId).Index(g => g.OrganisationId);
        opts.Schema.For<OAuthToken>()
            .UniqueIndex(t => t.Hash)
            .Index(t => t.GrantId)
            .UseOptimisticConcurrency(true);
        opts.Schema.For<OAuthClient>();
        // What AI assistants did at /mcp, read newest first per organisation.
        opts.Schema.For<McpToolCall>().Index(c => c.OrganisationId).Index(c => c.At);
        opts.Schema.For<WebhookSubscription>().Index(s => s.OrganisationId);
        opts.Schema.For<WebhookDelivery>()
            .Index(d => d.OrganisationId)
            .Index(d => d.SubscriptionId);
        opts.Schema.For<OrganisationSecret>().Index(s => s.OrganisationId);
        opts.Schema.For<IncomingWebhookRecord>();
    }
#endif
}
