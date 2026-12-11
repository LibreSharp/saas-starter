using ApiHost.Organisations;
#if (IsEfCore)
using Microsoft.EntityFrameworkCore;
#endif
using Npgsql;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Billing.Payments;

// A webhook event, stored and sent on a durable local queue by the webhook endpoint (through the
// outbox), so a crash or a provider outage only delays it: Wolverine retries it, and parks it in
// the dead-letter queue if it keeps failing.
public record PaymentEventReceived(PaymentEvent Event);

// Keeps the organisation's BillingAccount (the app's copy of its billing state) in step with the
// provider. It reads the subscription again rather than trusting the event's copy, so events that
// arrive late or out of order can't leave an old state behind.
public static class PaymentEventHandler
{
    // A database that's briefly unavailable, or two events saving the same account at once: try
    // again (as for the provider's own errors; BillingSetup).
    public static void Configure(HandlerChain chain)
        => chain.OnException<NpgsqlException>()
#if (IsEfCore)
            .Or<DbUpdateException>()
#else
            .Or<Marten.Exceptions.MartenCommandException>()
#endif
            .Or<JasperFx.ConcurrencyException>()
            .RetryWithCooldown(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(1));

    public static async Task Handle(
        PaymentEventReceived message,
        IPaymentProvider provider,
        IBillingStore store,
        IOrganisationStore organisations,
        TimeProvider clock,
        ILogger<PaymentEventReceived> logger,
        CancellationToken cancellationToken)
    {
        var paymentEvent = message.Event;
        var subscription = paymentEvent.SubscriptionId is { } subscriptionId
            ? await provider.GetSubscriptionAsync(subscriptionId, cancellationToken)
            : null;

        var account = await FindAccountAsync(paymentEvent, subscription, store, organisations, cancellationToken);
        if (subscription is not null && await CancelledAsUnwantedAsync(account, subscription, provider, store, logger, cancellationToken))
        {
            return;
        }

        if (account is null)
        {
            // Not one of this app's organisations (or one that has since been deleted).
            return;
        }

        if (subscription is not null && Applies(account, subscription))
        {
            account.Provider = provider.Name;
            account.CustomerId = subscription.CustomerId;
            account.SubscriptionId = subscription.Id;
            account.PlanId = subscription.PlanId;
            account.PlanVersion = subscription.PlanVersion;
            account.Status = subscription.Status;
            account.Currency = subscription.Currency;
            account.CurrentPeriodStart = subscription.PeriodStart;
            account.CurrentPeriodEnd = subscription.PeriodEnd;
            account.CancelAtPeriodEnd = subscription.CancelAtPeriodEnd;
        }
        else if (paymentEvent.CustomerId is not null && account.CustomerId is null)
        {
            account.Provider = provider.Name;
            account.CustomerId = paymentEvent.CustomerId;
        }

        account.UpdatedAt = clock.GetUtcNow();
        var invoice = paymentEvent.Invoice is not { } received ? null : new BillingInvoice
        {
            Id = received.Id,
            OrganisationId = account.Id,
            Provider = provider.Name,
            Number = received.Number,
            Status = received.Status,
            Total = received.Total,
            AmountPaid = received.AmountPaid,
            Currency = received.Currency,
            CreatedAt = received.CreatedAt,
            PeriodStart = received.PeriodStart,
            PeriodEnd = received.PeriodEnd,
            HostedUrl = received.HostedUrl,
            PdfUrl = received.PdfUrl,
        };
        await store.SaveAccountAsync(account, cancellationToken, invoice);
    }

    // The organisation from the event or the subscription's metadata (set at checkout), else the
    // account that has the customer.
    private static async Task<BillingAccount?> FindAccountAsync(
        PaymentEvent paymentEvent, ProviderSubscription? subscription, IBillingStore store, IOrganisationStore organisations, CancellationToken cancellationToken)
    {
        if ((paymentEvent.OrganisationId ?? subscription?.OrganisationId) is { } organisationId)
        {
            if (await organisations.FindAsync(organisationId, cancellationToken) is null)
            {
                return null;
            }

            return await store.FindAccountAsync(organisationId, cancellationToken) ?? new BillingAccount { Id = organisationId };
        }

        var customerId = paymentEvent.CustomerId ?? subscription?.CustomerId;
        return customerId is null ? null : await store.FindAccountByCustomerAsync(customerId, cancellationToken);
    }

    private static bool IsLive(ProviderSubscription subscription)
        => subscription.Status is SubscriptionStatuses.Active or SubscriptionStatuses.PastDue;

    // A live subscription that mustn't go on charging is cancelled: one paid for after the
    // organisation was deleted, or a second one, when two checkouts both finished. (The
    // organisation keeps the one it had, as long as the provider still has that one running.)
    private static async Task<bool> CancelledAsUnwantedAsync(
        BillingAccount? account, ProviderSubscription subscription, IPaymentProvider provider, IBillingStore store,
        ILogger logger, CancellationToken cancellationToken)
    {
        if (!IsLive(subscription))
        {
            return false;
        }

        if (account is null)
        {
            if (subscription.OrganisationId is not { } deleted || !await store.WasDeletedAsync(deleted, cancellationToken))
            {
                return false;
            }

            logger.LogWarning("Cancelling subscription {SubscriptionId}: its organisation {OrganisationId} was deleted", subscription.Id, deleted);
        }
        else
        {
            if (account.SubscriptionId is not { } current || current == subscription.Id
                || await provider.GetSubscriptionAsync(current, cancellationToken) is not { } existing || !IsLive(existing))
            {
                return false;
            }

            logger.LogWarning(
                "Cancelling subscription {SubscriptionId}: organisation {OrganisationId} already pays for {CurrentSubscriptionId}. Refund any payment for it with the provider",
                subscription.Id, account.Id, current);
        }

        await provider.CancelSubscriptionAsync(subscription.Id, cancellationToken);
        return true;
    }

    // A subscription other than the account's current one only replaces it if it's live: a late
    // "cancelled" for an old subscription mustn't end the one that replaced it.
    private static bool Applies(BillingAccount account, ProviderSubscription subscription)
        => account.SubscriptionId is null
           || account.SubscriptionId == subscription.Id
           || IsLive(subscription);
}
