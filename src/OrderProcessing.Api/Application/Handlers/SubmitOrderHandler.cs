using OrderProcessing.Application.Abstractions.Dispatchers;
using OrderProcessing.Application.Abstractions.Handlers;
using OrderProcessing.Application.Abstractions.Repositories;
using OrderProcessing.Application.Commands;
using OrderProcessing.Domain.Aggregates;
using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Application.Handlers;

/// <summary>
/// Handles order submission command.
/// </summary>
public sealed class SubmitOrderHandler(
    IOrderRepository orderRepository,
    IDomainEventDispatcher eventDispatcher,
    ILogger<SubmitOrderHandler> logger) : ICommandHandler<SubmitOrderCommand, SubmitOrderResult>
{
    public async Task<SubmitOrderResult> HandleAsync(SubmitOrderCommand command, CancellationToken ct)
    {
        // Create domain objects
        var address = Address.Create(
            command.AddressLine1,
            command.AddressLine2,
            command.City,
            command.PostCode,
            command.Country);

        var money = Money.Create(command.TotalAmount, command.Currency);

        // Create the order (domain logic)
        var order = Order.Submit(command.CustomerName, address, money);

        logger.LogInformation("Order {OrderId} submitted for customer {CustomerName}", 
            order.Id, order.CustomerName);

        // Persist
        await orderRepository.SaveAsync(order, ct);

        // Dispatch domain events (triggers SSE)
        await eventDispatcher.DispatchAsync(order.DomainEvents, ct);
        order.ClearDomainEvents();

        return new SubmitOrderResult(
            order.Id.Value,
            order.CustomerName,
            order.Status.ToString(),
            order.TotalAmount.Amount,
            order.TotalAmount.Currency);
    }
}
