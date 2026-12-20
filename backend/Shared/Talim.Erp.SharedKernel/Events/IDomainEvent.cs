using Mediator;

namespace Talim.Erp.SharedKernel.Events;

/// <summary>
/// Marker interface for domain events dispatched through Mediator.
/// </summary>
public interface IDomainEvent : INotification
{
}


