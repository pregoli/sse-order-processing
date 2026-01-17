using OrderProcessing.Application.Abstractions;
using OrderProcessing.Application.Abstractions.Handlers;

namespace OrderProcessing.Application.Commands;

/// <summary>
/// Command to submit a new order into the system.
/// </summary>
public sealed record SubmitOrderCommand(
    string CustomerName,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string PostCode,
    string Country,
    decimal TotalAmount,
    string Currency = "GBP") : ICommand<SubmitOrderResult>;

/// <summary>
/// Result of order submission.
/// </summary>
public sealed record SubmitOrderResult(
    Guid OrderId,
    string CustomerName,
    string Status,
    decimal TotalAmount,
    string Currency);
