namespace OrderProcessing.Application.Abstractions.Handlers;

/// <summary>
/// Handler for a specific command type.
/// </summary>
public interface ICommandHandler<in TCommand, TResult> where TCommand : ICommand<TResult>
{
    Task<TResult> HandleAsync(TCommand command, CancellationToken ct);
}

/// <summary>
/// Marker interface for commands that return a result.
/// </summary>
public interface ICommand<TResult> { }
