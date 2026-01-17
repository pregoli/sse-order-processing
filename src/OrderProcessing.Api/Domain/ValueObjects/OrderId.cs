namespace OrderProcessing.Domain.ValueObjects;

public readonly record struct OrderId
{
    public Guid Value { get; }

    private OrderId(Guid value) => Value = value;

    public static OrderId New() => new(Guid.NewGuid());
    
    public static OrderId From(Guid value) => 
        value == Guid.Empty 
            ? throw new ArgumentException("OrderId cannot be empty", nameof(value)) 
            : new(value);

    public override string ToString() => Value.ToString();
    
    public static implicit operator Guid(OrderId id) => id.Value;
}
