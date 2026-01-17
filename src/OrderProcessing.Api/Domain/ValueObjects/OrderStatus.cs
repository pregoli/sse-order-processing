namespace OrderProcessing.Domain.ValueObjects;

public enum OrderStatus
{
    Submitted,
    Validated,
    Paid,
    Shipped,
    Invoiced,
    Completed
}
