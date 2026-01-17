using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using OrderProcessing.Domain.Events;
using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Infrastructure.Sse;

/// <summary>
/// SSE event payload sent to clients.
/// </summary>
public sealed record OrderEventPayload(
    Guid OrderId,
    string EventType,
    string Status,
    DateTime OccurredAt,
    Dictionary<string, object> Data);

/// <summary>
/// Manages SSE subscriptions and event fan-out.
/// Implements backpressure via bounded channels.
/// </summary>
public sealed class OrderEventHub : IDisposable
{
    // Active SSE connections, grouped by OrderId
    private readonly ConcurrentDictionary<OrderId, ConcurrentBag<Subscription>> _subscriptions = new();

    // Event history for replay on reconnection
    private readonly ConcurrentDictionary<OrderId, List<(int Sequence, OrderEventPayload Payload)>> _eventHistory = new();
    
    private readonly ILogger<OrderEventHub> _logger;
    private readonly int _bufferSize;
    // Global counter for event IDs (used by Last-Event-ID)
    private int _globalSequence;

    public OrderEventHub(ILogger<OrderEventHub> logger, int bufferSize = 100)
    {
        _logger = logger;
        _bufferSize = bufferSize;
    }

    /// <summary>
    /// Publishes a domain event to all subscribers of an order.
    /// Translates the domain event into an SSE payload.
    /// </summary>
    public void Publish(DomainEvent domainEvent)
    {
        var payload = TranslateToPayload(domainEvent);
        var sequence = Interlocked.Increment(ref _globalSequence);
        
        // Store for replay on reconnection
        StoreEvent(domainEvent.OrderId, sequence, payload);

        // Fan-out to subscribers
        if (_subscriptions.TryGetValue(domainEvent.OrderId, out var subscribers))
        {
            var successCount = 0;
            foreach (var sub in subscribers)
            {
                if (sub.Channel.Writer.TryWrite((sequence, payload)))
                    successCount++;
            }
            
            _logger.LogDebug("Published {EventType} to {Count} subscribers for order {OrderId}",
                domainEvent.EventType, successCount, domainEvent.OrderId);
        }
    }

    /// <summary>
    /// Subscribes to events for a specific order.
    /// Supports reconnection via lastEventId.
    /// </summary>
    public async IAsyncEnumerable<(int Sequence, OrderEventPayload Payload)> SubscribeAsync(
    OrderId orderId,
    string? lastEventId,
    [EnumeratorCancellation] CancellationToken ct)
    {
        var subscription = CreateSubscription(orderId, ct);

        try
        {
            foreach (var evt in GetEventsToReplay(orderId, lastEventId))
            {
                yield return evt;
            }

            await foreach (var evt in subscription.Channel.Reader.ReadAllAsync(CancellationToken.None))
            {
                yield return evt;
            }
        }
        finally
        {
            RemoveSubscription(orderId, subscription);
        }
    }

    private Subscription CreateSubscription(OrderId orderId, CancellationToken ct)
    {
        var channel = Channel.CreateBounded<(int, OrderEventPayload)>(
            new BoundedChannelOptions(_bufferSize)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true
            });

        var subscription = new Subscription(Guid.NewGuid(), channel);

        _subscriptions.AddOrUpdate(
            orderId,
            _ => new ConcurrentBag<Subscription> { subscription },
            (_, bag) => { bag.Add(subscription); return bag; });

        ct.Register(() => channel.Writer.TryComplete());

        _logger.LogDebug("Subscriber {SubId} connected for order {OrderId}",
            subscription.Id, orderId);

        return subscription;
    }

    private List<(int, OrderEventPayload)> GetEventsToReplay(OrderId orderId, string? lastEventId)
    {
        return TryParseLastEventId(lastEventId, out var afterSequence)
            ? GetEventsAfter(orderId, afterSequence)
            : GetAllEvents(orderId);
    }

    /// <summary>
    /// Checks if an order has any active subscribers.
    /// </summary>
    public bool HasSubscribers(OrderId orderId) =>
        _subscriptions.TryGetValue(orderId, out var subs) && !subs.IsEmpty;

    public IEnumerable<OrderId> GetActiveOrders() =>
        _subscriptions.Keys.Where(HasSubscribers);

    private void StoreEvent(OrderId orderId, int sequence, OrderEventPayload payload)
    {
        _eventHistory.AddOrUpdate(
            orderId,
            _ => [(sequence, payload)],
            (_, list) => { list.Add((sequence, payload)); return list; });
    }

    private List<(int, OrderEventPayload)> GetEventsAfter(OrderId orderId, int afterSequence)
    {
        if (_eventHistory.TryGetValue(orderId, out var history))
        {
            return history.Where(e => e.Sequence > afterSequence).ToList();
        }
        return [];
    }

    private List<(int, OrderEventPayload)> GetAllEvents(OrderId orderId)
    {
        if (_eventHistory.TryGetValue(orderId, out var history))
        {
            return [.. history];
        }
        return [];
    }

    private static bool TryParseLastEventId(string? lastEventId, out int sequence)
    {
        sequence = 0;
        return !string.IsNullOrEmpty(lastEventId) && int.TryParse(lastEventId, out sequence);
    }

    private void RemoveSubscription(OrderId orderId, Subscription subscription)
    {
        if (_subscriptions.TryGetValue(orderId, out var bag))
        {
            var remaining = bag.Where(s => s.Id != subscription.Id).ToList();
            _subscriptions[orderId] = new ConcurrentBag<Subscription>(remaining);
        }

        _logger.LogDebug("Subscriber {SubId} disconnected from order {OrderId}",
            subscription.Id, orderId);
    }

    /// <summary>
    /// Translates domain events into SSE payloads.
    /// </summary>
    private static OrderEventPayload TranslateToPayload(DomainEvent domainEvent)
    {
        var data = domainEvent switch
        {
            OrderSubmittedEvent e => new Dictionary<string, object>
            {
                ["customerName"] = e.CustomerName,
                ["totalAmount"] = e.TotalAmount.Amount,
                ["currency"] = e.TotalAmount.Currency
            },
            OrderValidatedEvent e => new Dictionary<string, object>
            {
                ["message"] = e.ValidationMessage
            },
            OrderPaidEvent e => new Dictionary<string, object>
            {
                ["amountPaid"] = e.AmountPaid.Amount,
                ["paymentReference"] = e.PaymentReference
            },
            OrderShippedEvent e => new Dictionary<string, object>
            {
                ["trackingNumber"] = e.TrackingNumber,
                ["carrier"] = e.Carrier
            },
            OrderInvoicedEvent e => new Dictionary<string, object>
            {
                ["invoiceNumber"] = e.InvoiceNumber
            },
            OrderCompletedEvent e => new Dictionary<string, object>
            {
                ["processingTimeMs"] = e.ProcessingTime.TotalMilliseconds
            },
            _ => []
        };

        return new OrderEventPayload(
            domainEvent.OrderId.Value,
            domainEvent.EventType,
            domainEvent.Status.ToString(),
            domainEvent.OccurredAt,
            data);
    }

    public void Dispose()
    {
        foreach (var bag in _subscriptions.Values)
        {
            foreach (var sub in bag)
            {
                sub.Channel.Writer.TryComplete();
            }
        }
    }

    private sealed record Subscription(Guid Id, Channel<(int, OrderEventPayload)> Channel);
}
