using OrderProcessing.Application.Abstractions.Dispatchers;
using OrderProcessing.Domain.Events;
using OrderProcessing.Infrastructure.Sse;

namespace OrderProcessing.Infrastructure.EventDispatcher;

/// <summary>
/// Dispatches domain events to the SSE hub.
/// </summary>
public sealed class SseDomainEventDispatcher(
    OrderEventHub eventHub, 
    ILogger<SseDomainEventDispatcher> logger) : IDomainEventDispatcher
{
    public Task DispatchAsync(IEnumerable<DomainEvent> events, CancellationToken ct = default)
    {
        foreach (var domainEvent in events)
        {
            logger.LogDebug("Dispatching {EventType} for order {OrderId}",
                domainEvent.EventType, domainEvent.OrderId);
            
            eventHub.Publish(domainEvent);
        }

        return Task.CompletedTask;
    }
}
