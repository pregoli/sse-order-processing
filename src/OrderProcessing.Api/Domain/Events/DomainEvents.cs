using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Domain.Events;

/// <summary>
/// Base class for all domain events.
/// </summary>
public abstract record DomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
    public abstract OrderId OrderId { get; init; }
    public abstract string EventType { get; }
    public abstract OrderStatus Status { get; }
}

/// <summary>
/// Raised when an order is first submitted into the system.
/// </summary>
public sealed record OrderSubmittedEvent(
    OrderId OrderId,
    string CustomerName,
    Money TotalAmount) : DomainEvent
{
    public override string EventType => "OrderSubmitted";
    public override OrderStatus Status => OrderStatus.Submitted;
}

/// <summary>
/// Raised when an order passes validation (inventory, fraud checks, etc).
/// </summary>
public sealed record OrderValidatedEvent(
    OrderId OrderId,
    string ValidationMessage) : DomainEvent
{
    public override string EventType => "OrderValidated";
    public override OrderStatus Status => OrderStatus.Validated;
}

/// <summary>
/// Raised when payment is successfully captured.
/// </summary>
public sealed record OrderPaidEvent(
    OrderId OrderId,
    Money AmountPaid,
    string PaymentReference) : DomainEvent
{
    public override string EventType => "OrderPaid";
    public override OrderStatus Status => OrderStatus.Paid;
}

/// <summary>
/// Raised when the order is handed to the carrier.
/// </summary>
public sealed record OrderShippedEvent(
    OrderId OrderId,
    string TrackingNumber,
    string Carrier) : DomainEvent
{
    public override string EventType => "OrderShipped";
    public override OrderStatus Status => OrderStatus.Shipped;
}

/// <summary>
/// Raised when the invoice is generated and sent.
/// </summary>
public sealed record OrderInvoicedEvent(
    OrderId OrderId,
    string InvoiceNumber) : DomainEvent
{
    public override string EventType => "OrderInvoiced";
    public override OrderStatus Status => OrderStatus.Invoiced;
}

/// <summary>
/// Raised when the order lifecycle is complete.
/// </summary>
public sealed record OrderCompletedEvent(
    OrderId OrderId,
    TimeSpan ProcessingTime) : DomainEvent
{
    public override string EventType => "OrderCompleted";
    public override OrderStatus Status => OrderStatus.Completed;
}
