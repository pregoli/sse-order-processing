using OrderProcessing.Application.Abstractions.Dispatchers;
using OrderProcessing.Application.Abstractions.Repositories;
using OrderProcessing.Domain.Exceptions;
using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Presentation.Endpoints;

public static class OrderUpdateEndpoints
{
    public static void MapOrderUpdateEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPatch("/api/orders/{orderId:guid}", UpdateOrderStatus)
            .WithName("UpdateOrderStatus")
            .WithTags("Orders")
            .WithSummary("Update order status (triggers state transition)")
            .Produces<UpdateOrderResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> UpdateOrderStatus(
        Guid orderId,
        UpdateOrderRequest request,
        IOrderRepository repository,
        IDomainEventDispatcher dispatcher,
        CancellationToken ct)
    {
        if (orderId == Guid.Empty)
            return Results.NotFound();

        var order = await repository.GetByIdAsync(OrderId.From(orderId), ct);
        if (order is null)
            return Results.NotFound();

        if (!Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var targetStatus))
        {
            return Results.BadRequest(new { Error = $"Invalid status: {request.Status}" });
        }

        try
        {
            var response = targetStatus switch
            {
                OrderStatus.Validated => ApplyValidated(order),
                OrderStatus.Paid => ApplyPaid(order),
                OrderStatus.Shipped => ApplyShipped(order),
                OrderStatus.Invoiced => ApplyInvoiced(order),
                OrderStatus.Completed => ApplyCompleted(order),
                _ => throw new OrderDomainException($"Cannot transition to {targetStatus}")
            };

            await repository.SaveAsync(order, ct);
            await dispatcher.DispatchAsync(order.DomainEvents, ct);
            order.ClearDomainEvents();

            return Results.Ok(response);
        }
        catch (InvalidOrderStateTransitionException ex)
        {
            return Results.BadRequest(new { Error = ex.Message });
        }
        catch (OrderDomainException ex)
        {
            return Results.BadRequest(new { Error = ex.Message });
        }
    }

    private static UpdateOrderResponse ApplyValidated(Domain.Aggregates.Order order)
    {
        order.MarkValidated("Inventory confirmed. Fraud check passed.");
        return new(order.Status.ToString());
    }

    private static UpdateOrderResponse ApplyPaid(Domain.Aggregates.Order order)
    {
        var paymentRef = $"PAY-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        order.MarkPaid(order.TotalAmount, paymentRef);
        return new(order.Status.ToString(), PaymentReference: paymentRef);
    }

    private static UpdateOrderResponse ApplyShipped(Domain.Aggregates.Order order)
    {
        var trackingNumber = $"TRK{Random.Shared.Next(100000000, 999999999)}GB";
        order.MarkShipped(trackingNumber, "Royal Mail");
        return new(order.Status.ToString(), TrackingNumber: trackingNumber, Carrier: "Royal Mail");
    }

    private static UpdateOrderResponse ApplyInvoiced(Domain.Aggregates.Order order)
    {
        var invoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        order.MarkInvoiced(invoiceNumber);
        return new(order.Status.ToString(), InvoiceNumber: invoiceNumber);
    }

    private static UpdateOrderResponse ApplyCompleted(Domain.Aggregates.Order order)
    {
        order.MarkCompleted();
        return new(order.Status.ToString(), CompletedAt: order.CompletedAt);
    }
}

public sealed record UpdateOrderRequest(string Status);

public sealed record UpdateOrderResponse(
    string Status,
    string? PaymentReference = null,
    string? TrackingNumber = null,
    string? Carrier = null,
    string? InvoiceNumber = null,
    DateTime? CompletedAt = null);
