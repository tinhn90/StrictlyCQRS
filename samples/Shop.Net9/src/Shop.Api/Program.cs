using Shop.Api.Endpoints;
using Shop.Api.Infrastructure;
using Shop.Application;
using Shop.Application.Behaviors;
using Shop.Application.Common;
using Strictly.CQRS;
using Strictly.CQRS.FluentValidation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExceptionToProblemDetailsHandler>();
builder.Services.AddHybridCache();

builder.Services.AddApplication();
builder.Services.AddStrictlyCqrs(o =>
{
    o.RegisterServicesFromAssemblyContaining<OrderStore>();
    o.AddLoggingBehavior(TimeSpan.FromMilliseconds(200)); // outermost: times everything below
    o.AddValidationBehavior();                            // rejects invalid requests before the handler
    o.AddOpenBehavior(typeof(AuditBehavior<,>));          // commands only
    o.AddOpenBehavior(typeof(CachingBehavior<,>));        // ICacheableQuery queries only
});

var app = builder.Build();

app.UseExceptionHandler();
app.MapOpenApi(); // GET /openapi/v1.json
app.MapOrderEndpoints();

await app.RunAsync();

/// <summary>Entry point, public for WebApplicationFactory in tests.</summary>
public partial class Program;
