using OrderProcessing.Application.Abstractions.Dispatchers;
using OrderProcessing.Application.Abstractions.Repositories;
using OrderProcessing.Application.Commands;
using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Presentation.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders")
            .WithTags("Orders");

        group.MapPost("/", SubmitOrder)
            .WithName("SubmitOrder")
            .WithSummary("Submit a new order")
            .Produces<SubmitOrderResult>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapGet("/", GetAllOrders)
            .WithName("GetAllOrders")
            .WithSummary("Get all orders");

        group.MapGet("/{orderId:guid}", GetOrder)
            .WithName("GetOrder")
            .WithSummary("Get a specific order")
            .Produces<OrderDto>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> SubmitOrder(
        SubmitOrderCommand command,
        ICommandDispatcher dispatcher,
        CancellationToken ct)
    {
        try
        {
            var result = await dispatcher.Send<SubmitOrderResult>(command, ct);
            return Results.Created($"/api/orders/{result.OrderId}", result);
        }
        catch (ArgumentException ex)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["error"] = [ex.Message]
            });
        }
    }

    private static async Task<IResult> GetAllOrders(
        IOrderRepository repository,
        CancellationToken ct)
    {
        var orders = await repository.GetAllAsync(ct);
        var dtos = orders.Select(OrderDto.FromDomain).ToList();
        return Results.Ok(dtos);
    }

    private static async Task<IResult> GetOrder(
        Guid orderId,
        IOrderRepository repository,
        CancellationToken ct)
    {
        if (orderId == Guid.Empty)
            return Results.NotFound();

        var order = await repository.GetByIdAsync(OrderId.From(orderId), ct);
        if (order is null)
            return Results.NotFound();

        return Results.Ok(OrderDto.FromDomain(order));
    }
}

public sealed record OrderDto(
    Guid Id,
    string CustomerName,
    string ShippingAddress,
    decimal TotalAmount,
    string Currency,
    string Status,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    string? PaymentReference,
    string? TrackingNumber,
    string? Carrier,
    string? InvoiceNumber)
{
    public static OrderDto FromDomain(Domain.Aggregates.Order order) => new(
        order.Id.Value,
        order.CustomerName,
        order.ShippingAddress.ToString(),
        order.TotalAmount.Amount,
        order.TotalAmount.Currency,
        order.Status.ToString(),
        order.CreatedAt,
        order.CompletedAt,
        order.PaymentReference,
        order.TrackingNumber,
        order.Carrier,
        order.InvoiceNumber);
}
