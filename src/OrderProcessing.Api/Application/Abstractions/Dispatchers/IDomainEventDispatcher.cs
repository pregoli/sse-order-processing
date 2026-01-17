using OrderProcessing.Domain.Events;

namespace OrderProcessing.Application.Abstractions.Dispatchers;

/// <summary>
/// Abstraction for dispatching domain events to external consumers.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<DomainEvent> events, CancellationToken ct = default);
}
