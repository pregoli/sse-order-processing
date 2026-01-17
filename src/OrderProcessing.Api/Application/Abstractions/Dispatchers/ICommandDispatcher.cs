using OrderProcessing.Application.Abstractions.Handlers;

namespace OrderProcessing.Application.Abstractions.Dispatchers;

/// <summary>
/// Dispatches commands to their handlers.
/// </summary>
public interface ICommandDispatcher
{
    Task<TResult> Send<TResult>(ICommand<TResult> command, CancellationToken ct);
}
