using JasperFx.Core;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Storage;

// Deletes every stored file under a prefix, such as "users/{id}/" for a deleted account.
//
// Send it from the handler that deletes the owner's data rather than calling IFileStorage there.
// Wolverine runs all the handlers of one message (AccountDeleted, OrganisationDeleted) as one
// chain with one transaction, so a storage outage inside that chain would fail, and roll back,
// every feature's clean-up. As its own message it's sent only once that transaction commits
// (the outbox), and retried on its own until the store answers.
//
// Publish it with IMessageContext.PublishAsync from such a handler; don't return it. With
// Wolverine 6's combined handler chains, a message returned by one handler of OrganisationDeleted
// was dropped and the whole OrganisationDeleted marked "discarded", so no feature's clean-up was
// saved (found in November 2026; covered by PictureTests).
public record DeleteStoredFiles(string Prefix);

public static class DeleteStoredFilesHandler
{
    // When to try again after a failure; read once, at startup. The tests shorten it, so a retry
    // they cause runs within the test.
    public static TimeSpan[] RetryDelays { get; set; } = [1.Minutes(), 10.Minutes(), 1.Hours(), 6.Hours()];

    public static void Configure(HandlerChain chain)
        => chain.OnAnyException().ScheduleRetry(RetryDelays);

    public static Task Handle(DeleteStoredFiles message, IFileStorage storage, CancellationToken cancellationToken)
        => storage.DeleteAllAsync(message.Prefix, cancellationToken);
}
