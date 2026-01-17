using System.Globalization;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using OrderProcessing.Domain.ValueObjects;
using OrderProcessing.Infrastructure.Sse;

namespace OrderProcessing.Presentation.Endpoints;

public static class OrderStreamEndpoints
{
    public static void MapOrderStreamEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/orders/{orderId:guid}/stream", StreamOrderEvents)
            .WithName("StreamOrderEvents")
            .WithTags("Streaming")
            .WithSummary("Subscribe to real-time order updates via Server-Sent Events")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .Produces(StatusCodes.Status404NotFound);
    }

    private static IResult StreamOrderEvents(
        Guid orderId,
        OrderEventHub eventHub,
        HttpContext httpContext,
        CancellationToken ct)
    {
        if (orderId == Guid.Empty)
            return Results.NotFound();

        var orderIdValue = OrderId.From(orderId);

        // Read Last-Event-ID header for reconnection support
        // Browsers send this automatically when reconnecting
        var lastEventId = httpContext.Request.Headers["Last-Event-ID"].FirstOrDefault();

        // .NET 10's TypedResults.ServerSentEvents
        return TypedResults.ServerSentEvents(
            GenerateSseItems(eventHub, orderIdValue, lastEventId, ct));
    }

    private static async IAsyncEnumerable<SseItem<OrderEventPayload>> GenerateSseItems(
        OrderEventHub eventHub,
        OrderId orderId,
        string? lastEventId,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var (sequence, payload) in eventHub.SubscribeAsync(orderId, lastEventId, ct))
        {
            yield return new SseItem<OrderEventPayload>(
                payload,
                eventType: payload.EventType)
            {
                EventId = sequence.ToString(CultureInfo.InvariantCulture),
                ReconnectionInterval = TimeSpan.FromSeconds(3)
            };
        }
    }
}
