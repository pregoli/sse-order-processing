using System.Text.Json.Serialization;
using OrderProcessing.Application;
using OrderProcessing.Application.Abstractions.Dispatchers;
using OrderProcessing.Application.Abstractions.Handlers;
using OrderProcessing.Application.Abstractions.Repositories;
using OrderProcessing.Application.Commands;
using OrderProcessing.Application.Handlers;
using OrderProcessing.Infrastructure.EventDispatcher;
using OrderProcessing.Infrastructure.Persistence;
using OrderProcessing.Infrastructure.Sse;
using OrderProcessing.Presentation.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Order Processing API",
        Version = "v1",
        Description = "Real-time order processing with Server-Sent Events in .NET 10"
    });
});

// Application
builder.Services.AddScoped<ICommandDispatcher, CommandDispatcher>();
builder.Services.AddScoped<ICommandHandler<SubmitOrderCommand, SubmitOrderResult>, SubmitOrderHandler>();

// Infrastructure
builder.Services.AddSingleton<IOrderRepository, InMemoryOrderRepository>();
builder.Services.AddSingleton<OrderEventHub>();
builder.Services.AddSingleton<IDomainEventDispatcher, SseDomainEventDispatcher>();

// CORS for development
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Middleware
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();

// Routes
app.MapGet("/", () => Results.Redirect("/index.html"));
app.MapOrderEndpoints();
app.MapOrderUpdateEndpoints();
app.MapOrderStreamEndpoints();

app.Run();
