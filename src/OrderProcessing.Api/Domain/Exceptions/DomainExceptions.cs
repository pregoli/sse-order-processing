using OrderProcessing.Domain.ValueObjects;

namespace OrderProcessing.Domain.Exceptions;

public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }
}

public sealed class InvalidOrderStateTransitionException : DomainException
{
    public OrderStatus CurrentState { get; }
    public OrderStatus AttemptedState { get; }

    public InvalidOrderStateTransitionException(OrderStatus current, OrderStatus attempted)
        : base($"Cannot transition order from '{current}' to '{attempted}'")
    {
        CurrentState = current;
        AttemptedState = attempted;
    }
}

public sealed class OrderDomainException : DomainException
{
    public OrderDomainException(string message) : base(message) { }
}
