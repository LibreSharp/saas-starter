using JasperFx.Core;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Storage;

// Deletes every stored file under a prefix, such as "users/{id}/" for a deleted account.
//
// Send it from the handler that deletes the owner's data rather than calling IFileStorage there:
// as its own message it's sent only once that handler's transaction commits (the outbox), and
// retried on its own, for hours if need be, until the store answers, without repeating the data's
// clean-up.
//
// Publish it with IMessageContext.PublishAsync from such a handler. (Under Wolverine 6's
// combined handler chains, a message returned by one handler of OrganisationDeleted was dropped;
// each handler now has its own chain, MultipleHandlerBehavior.Separated in Program.cs, but
// publishing works either way. Covered by PictureTests.)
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
