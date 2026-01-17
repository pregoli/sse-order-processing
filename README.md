# Real-Time Order Processing with SSE in .NET 10

A demo project showing **Server-Sent Events** with **Clean Architecture** and **Domain-Driven Design**.

---

## What This Project Demonstrates

| Concept | Implementation |
|---------|----------------|
| **Server-Sent Events** | .NET 10's `TypedResults.ServerSentEvents()` |
| **Clean Architecture** | Domain → Application → Infrastructure → Presentation |
| **Rich Domain Model** | Order aggregate with state machine transitions |
| **CQRS (lightweight)** | Command dispatcher without MediatR |
| **Real-time UI** | Browser updates live via EventSource API |

---

## Quick Start

```bash
dotnet run --project src/OrderProcessing.Api
```

Open **http://localhost:5000**

---

## How to Demo

```
┌─────────────────┐         ┌─────────────────┐         ┌─────────────────┐
│   Browser UI    │         │    HTTP File    │         │     Server      │
│  localhost:5000 │         │ (VS/Rider/Code) │         │                 │
└────────┬────────┘         └────────┬────────┘         └────────┬────────┘
         │                           │                           │
         │  1. Submit Order          │                           │
         │──────────────────────────────────────────────────────▶│
         │                           │                           │
         │  ◀──────────── SSE: OrderSubmitted ──────────────────│
         │                           │                           │
         │                           │  2. PATCH {status:Validated}
         │                           │──────────────────────────▶│
         │                           │                           │
         │  ◀──────────── SSE: OrderValidated ──────────────────│
         │                           │                           │
         │                           │  3. PATCH {status:Paid}   │
         │                           │──────────────────────────▶│
         │                           │                           │
         │  ◀──────────── SSE: OrderPaid ───────────────────────│
         │                           │                           │
        ...                         ...                         ...
```

**Steps:**

1. Open `OrderProcessing.Api.http` in Visual Studio, Rider, or VS Code
2. **Browser** → Submit order → Timeline shows "Submitted" ✓
3. **HTTP file** → Execute "Validate order" → UI updates ✓
4. **HTTP file** → Execute "Pay order" → UI updates ✓
5. **HTTP file** → Execute "Ship order" → UI updates ✓
6. **HTTP file** → Execute "Invoice order" → UI updates ✓
7. **HTTP file** → Execute "Complete order" → UI updates ✓

---

## Why SSE Instead of WebSockets?

| | SSE | WebSockets |
|-|-----|------------|
| **Direction** | Server → Client only | Bidirectional |
| **Reconnection** | Built-in (`Last-Event-ID`) | Manual |
| **Protocol** | HTTP | Upgrade handshake |
| **Proxy support** | Works out of the box | Often needs config |

**For order tracking, we only need server → client.** SSE is simpler and sufficient.

---

## Project Structure

```
src/OrderProcessing.Api/
│
├── Domain/                     # Core business logic (no dependencies)
│   ├── Aggregates/
│   │   └── Order.cs            # Order aggregate root
│   ├── Events/
│   │   └── DomainEvents.cs     # OrderSubmitted, OrderPaid, etc.
│   ├── ValueObjects/
│   │   ├── OrderId.cs          # Strongly-typed ID
│   │   ├── Money.cs            # Currency-aware money
│   │   ├── Address.cs          # Shipping address
│   │   └── OrderStatus.cs      # Status enum
│   └── Exceptions/
│       └── DomainExceptions.cs # Business rule violations
│
├── Application/                # Use cases & orchestration
│   ├── Abstractions/
│   │   ├── Dispatchers/        # ICommandDispatcher, IDomainEventDispatcher
│   │   ├── Handlers/           # ICommandHandler, ICommand
│   │   └── Repositories/       # IOrderRepository
│   ├── Commands/
│   │   └── Commands.cs         # SubmitOrderCommand, SubmitOrderResult
│   ├── Handlers/
│   │   └── SubmitOrderHandler.cs
│   └── CommandDispatcher.cs    # Routes commands to handlers
│
├── Infrastructure/             # External concerns
│   ├── Persistence/
│   │   └── InMemoryOrderRepository.cs
│   ├── EventDispatcher/
│   │   └── SseDomainEventDispatcher.cs
│   └── Sse/
│       └── OrderEventHub.cs    # SSE subscription manager
│
├── Presentation/               # HTTP layer
│   └── Endpoints/
│       ├── OrderEndpoints.cs       # POST/GET /api/orders
│       ├── OrderUpdateEndpoints.cs # PATCH /api/orders/{id}
│       └── OrderStreamEndpoints.cs # GET /api/orders/{id}/stream (SSE)
│
├── wwwroot/
│   └── index.html              # Demo UI
│
└── Program.cs                  # Composition root
```

---

## Key Components Explained

### 1. Order Aggregate (Domain)

The `Order` class enforces business rules and emits domain events:

```csharp
public void MarkPaid(Money amountPaid, string paymentReference)
{
    EnsureCanTransitionTo(OrderStatus.Paid);  // State machine
    
    if (amountPaid.Amount != TotalAmount.Amount)
        throw new OrderDomainException("Payment amount mismatch");
    
    Status = OrderStatus.Paid;
    RaiseDomainEvent(new OrderPaidEvent(Id, amountPaid, paymentReference));
}
```

**State transitions enforced:**
```
Submitted → Validated → Paid → Shipped → Invoiced → Completed
```

### 2. Command Dispatcher (Application)

Lightweight CQRS without MediatR:

```csharp
// Define a command
public record SubmitOrderCommand(...) : ICommand<SubmitOrderResult>;

app.MapPost("/api/orders", async (
    SubmitOrderCommand command,
    ICommandDispatcher dispatcher,
    CancellationToken ct) =>
{
    var result = await dispatcher.Send<SubmitOrderResult>(command, ct);
    return Results.Created($"/api/orders/{result.OrderId}", result);
});
```

### 3. OrderEventHub (Infrastructure)

Manages SSE subscriptions with:

- **Bounded channels** — Backpressure when client is slow
- **Event replay** — Reconnecting clients get missed events via `Last-Event-ID`
- **Fan-out** — Multiple browsers can track same order

```csharp
public async IAsyncEnumerable<(int Sequence, OrderEventPayload Payload)> SubscribeAsync(
    OrderId orderId,
    string? lastEventId,
    CancellationToken ct)
{
    var subscription = CreateSubscription(orderId, ct);

    // Replay historical events for reconnection
    foreach (var evt in GetEventsToReplay(orderId, lastEventId))
        yield return evt;

    // Stream live events
    await foreach (var evt in subscription.Channel.Reader.ReadAllAsync())
        yield return evt;
}
```

### 4. SSE Endpoint (Presentation)

Uses .NET 10's first-class SSE support:

```csharp
app.MapGet("/api/orders/{orderId:guid}/stream", (Guid orderId, ...) =>
{
    return TypedResults.ServerSentEvents(
        GenerateSseItems(eventHub, orderId, lastEventId, ct));
});
```

---

## API Reference

| Method | Endpoint | Description |
|--------|----------|-------------|
| `POST` | `/api/orders` | Submit new order |
| `GET` | `/api/orders` | List all orders |
| `GET` | `/api/orders/{id}` | Get order by ID |
| `PATCH` | `/api/orders/{id}` | Update status |
| `GET` | `/api/orders/{id}/stream` | SSE stream |

### PATCH Body

```json
{ "status": "Validated" }
```

Valid values: `Validated`, `Paid`, `Shipped`, `Invoiced`, `Completed`

Invalid transitions return `400 Bad Request`.

---

## Data Flow

```
Browser                    Server                         SSE Hub
   │                          │                              │
   │  POST /api/orders        │                              │
   │─────────────────────────▶│                              │
   │                          │  Order.Submit()              │
   │                          │  ─────────────▶ OrderSubmittedEvent
   │                          │                              │
   │                          │  dispatcher.Dispatch(events) │
   │                          │─────────────────────────────▶│
   │                          │                              │
   │  GET /api/orders/{id}/stream                            │
   │─────────────────────────▶│  Subscribe(orderId)          │
   │                          │─────────────────────────────▶│
   │                          │                              │
   │◀─────────────────────────────── SSE: OrderSubmitted ────│
   │                          │                              │
   │         PATCH /api/orders/{id} {status: Paid}           │
   │─────────────────────────▶│                              │
   │                          │  order.MarkPaid()            │
   │                          │  ─────────────▶ OrderPaidEvent
   │                          │                              │
   │◀─────────────────────────────── SSE: OrderPaid ─────────│
```

---

## Requirements

- .NET 10
- No external packages (except Swashbuckle for Swagger)
