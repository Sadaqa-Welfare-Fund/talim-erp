namespace Talim.Erp.SharedKernel.Messaging;

/// <summary>
/// Publishes a batch of integration events through the same transactional outbox enrollment, in order.
/// Generic on purpose: the SharedKernel cannot reference any module's contracts library (and a contracts
/// library referencing the SharedKernel would drag its packages into every consumer), so the extension takes
/// the same unconstrained shape as <see cref="IIntegrationEventPublisher.PublishAsync{T}"/> itself.
/// </summary>
public static class IntegrationEventPublisherExtensions
{
    public static async ValueTask PublishAllAsync<T>(
        this IIntegrationEventPublisher publisher,
        IEnumerable<T> messages,
        CancellationToken cancellationToken = default)
        where T : class
    {
        foreach (var message in messages)
        {
            await publisher.PublishAsync(message, cancellationToken);
        }
    }
}
