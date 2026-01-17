using System.Collections.Concurrent;
using System.Reflection;
using OrderProcessing.Application.Abstractions.Dispatchers;
using OrderProcessing.Application.Abstractions.Handlers;

namespace OrderProcessing.Application;

/// <summary>
/// Routes commands to their handlers via DI.
/// Caches handler method lookups for performance.
/// </summary>
public sealed class CommandDispatcher(IServiceProvider serviceProvider) : ICommandDispatcher
{
    private static readonly ConcurrentDictionary<Type, (Type HandlerType, MethodInfo Method)> HandlerCache = new();

    public async Task<TResult> Send<TResult>(ICommand<TResult> command, CancellationToken ct)
    {
        var commandType = command.GetType();
        
        var (handlerType, method) = HandlerCache.GetOrAdd(commandType, type =>
        {
            var handlerInterface = typeof(ICommandHandler<,>).MakeGenericType(type, typeof(TResult));
            var handleMethod = handlerInterface.GetMethod(nameof(ICommandHandler<ICommand<TResult>, TResult>.HandleAsync))!;
            return (handlerInterface, handleMethod);
        });

        var handler = serviceProvider.GetRequiredService(handlerType);
        var task = (Task<TResult>)method.Invoke(handler, [command, ct])!;
        
        return await task;
    }
}
