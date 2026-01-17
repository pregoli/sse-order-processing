using OrderProcessing.Domain.Events;
using OrderProcessing.Domain.Exceptions;
using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Domain.Aggregates;

/// <summary>
/// Order Aggregate Root.
/// </summary>
public sealed class Order
{
    private readonly List<DomainEvent> _domainEvents = [];
    
    public OrderId Id { get; }
    public string CustomerName { get; }
    public Address ShippingAddress { get; }
    public Money TotalAmount { get; }
    public OrderStatus Status { get; private set; }
    public DateTime CreatedAt { get; }
    public DateTime? CompletedAt { get; private set; }
    public string? ValidationMessage { get; private set; }
    public string? PaymentReference { get; private set; }
    public string? TrackingNumber { get; private set; }
    public string? Carrier { get; private set; }
    public string? InvoiceNumber { get; private set; }

    public IReadOnlyList<DomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    private Order(
        OrderId id,
        string customerName,
        Address shippingAddress,
        Money totalAmount)
    {
        Id = id;
        CustomerName = customerName;
        ShippingAddress = shippingAddress;
        TotalAmount = totalAmount;
        Status = OrderStatus.Submitted;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Enforces invariants and raises the OrderSubmitted event.
    /// </summary>
    public static Order Submit(
        string customerName,
        Address shippingAddress,
        Money totalAmount)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            throw new OrderDomainException("Customer name is required");
        
        if (totalAmount.Amount <= 0)
            throw new OrderDomainException("Order total must be greater than zero");

        var order = new Order(
            OrderId.New(),
            customerName.Trim(),
            shippingAddress,
            totalAmount);

        order.RaiseDomainEvent(new OrderSubmittedEvent(
            order.Id,
            order.CustomerName,
            order.TotalAmount));

        return order;
    }

    /// <summary>
    /// Marks the order as validated after passing business rule checks.
    /// </summary>
    public void MarkValidated(string validationMessage)
    {
        EnsureCanTransitionTo(OrderStatus.Validated);
        
        ValidationMessage = validationMessage;
        Status = OrderStatus.Validated;
        
        RaiseDomainEvent(new OrderValidatedEvent(Id, validationMessage));
    }

    /// <summary>
    /// Records successful payment capture.
    /// </summary>
    public void MarkPaid(Money amountPaid, string paymentReference)
    {
        EnsureCanTransitionTo(OrderStatus.Paid);
        
        if (amountPaid.Amount != TotalAmount.Amount)
            throw new OrderDomainException(
                $"Payment amount {amountPaid} does not match order total {TotalAmount}");
        
        if (string.IsNullOrWhiteSpace(paymentReference))
            throw new OrderDomainException("Payment reference is required");

        PaymentReference = paymentReference;
        Status = OrderStatus.Paid;
        
        RaiseDomainEvent(new OrderPaidEvent(Id, amountPaid, paymentReference));
    }

    /// <summary>
    /// Records shipment dispatch with tracking information.
    /// </summary>
    public void MarkShipped(string trackingNumber, string carrier)
    {
        EnsureCanTransitionTo(OrderStatus.Shipped);
        
        if (string.IsNullOrWhiteSpace(trackingNumber))
            throw new OrderDomainException("Tracking number is required");
        if (string.IsNullOrWhiteSpace(carrier))
            throw new OrderDomainException("Carrier is required");

        TrackingNumber = trackingNumber;
        Carrier = carrier;
        Status = OrderStatus.Shipped;
        
        RaiseDomainEvent(new OrderShippedEvent(Id, trackingNumber, carrier));
    }

    /// <summary>
    /// Records invoice generation.
    /// </summary>
    public void MarkInvoiced(string invoiceNumber)
    {
        EnsureCanTransitionTo(OrderStatus.Invoiced);
        
        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new OrderDomainException("Invoice number is required");

        InvoiceNumber = invoiceNumber;
        Status = OrderStatus.Invoiced;
        
        RaiseDomainEvent(new OrderInvoicedEvent(Id, invoiceNumber));
    }

    /// <summary>
    /// Marks the order lifecycle as complete.
    /// </summary>
    public void MarkCompleted()
    {
        EnsureCanTransitionTo(OrderStatus.Completed);
        
        CompletedAt = DateTime.UtcNow;
        Status = OrderStatus.Completed;
        
        var processingTime = CompletedAt.Value - CreatedAt;
        RaiseDomainEvent(new OrderCompletedEvent(Id, processingTime));
    }

    /// <summary>
    /// Clears domain events after they have been dispatched.
    /// </summary>
    public void ClearDomainEvents() => _domainEvents.Clear();

    private void RaiseDomainEvent(DomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    /// <summary>
    /// Validates that the requested state transition is allowed.
    /// Implements the order lifecycle state machine.
    /// </summary>
    private void EnsureCanTransitionTo(OrderStatus targetStatus)
    {
        var isValidTransition = (Status, targetStatus) switch
        {
            (OrderStatus.Submitted, OrderStatus.Validated) => true,
            (OrderStatus.Validated, OrderStatus.Paid) => true,
            (OrderStatus.Paid, OrderStatus.Shipped) => true,
            (OrderStatus.Shipped, OrderStatus.Invoiced) => true,
            (OrderStatus.Invoiced, OrderStatus.Completed) => true,
            _ => false
        };

        if (!isValidTransition)
            throw new InvalidOrderStateTransitionException(Status, targetStatus);
    }
}
