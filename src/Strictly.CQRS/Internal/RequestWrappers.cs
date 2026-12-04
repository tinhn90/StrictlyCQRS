using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.Internal;

internal abstract class RequestWrapper<TResponse>
{
    public abstract Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken);
}

internal abstract class RequestWrapper<TRequest, TResponse> : RequestWrapper<TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly Type[] _behaviorTypes;

    protected RequestWrapper(StrictlyCqrsRegistry registry)
    {
        _behaviorTypes = registry.CloseBehaviors(typeof(TRequest), typeof(TResponse));
    }

    protected abstract Task<TResponse> HandleCore(TRequest request, IServiceProvider services, CancellationToken cancellationToken);

    public sealed override Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken)
    {
        var typed = (TRequest)request;
        var behaviors = ResolveBehaviors(services);
        if (behaviors.Count == 0)
        {
            return HandleCore(typed, services, cancellationToken);
        }

        RequestHandlerDelegate<TResponse> next = () => HandleCore(typed, services, cancellationToken);
        for (var i = behaviors.Count - 1; i >= 0; i--)
        {
            var behavior = behaviors[i];
            var inner = next;
            next = () => behavior.Handle(typed, inner, cancellationToken);
        }

        return next();
    }

    private List<IPipelineBehavior<TRequest, TResponse>> ResolveBehaviors(IServiceProvider services)
    {
        // Behaviors added with AddOpenBehavior first, in the order they were added; then closed behaviors
        // registered directly in DI as IPipelineBehavior<TRequest, TResponse>.
        var registered = services.GetServices<IPipelineBehavior<TRequest, TResponse>>();
        var behaviors = new List<IPipelineBehavior<TRequest, TResponse>>(_behaviorTypes.Length);
        foreach (var type in _behaviorTypes)
        {
            behaviors.Add((IPipelineBehavior<TRequest, TResponse>)services.GetRequiredService(type));
        }

        behaviors.AddRange(registered);
        return behaviors;
    }

    protected static THandler GetHandler<THandler>(IServiceProvider services)
        where THandler : class =>
        services.GetService<THandler>() ?? throw new InvalidOperationException(
            $"No handler is registered for {typeof(TRequest)}. Expected a class implementing {TypeName(typeof(THandler))} " +
            "in an assembly passed to AddStrictlyCqrs(o => o.RegisterServicesFromAssembly(...)).");

    private static string TypeName(Type type) =>
        type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>"
            : type.Name;
}

internal sealed class VoidCommandWrapper<TCommand> : RequestWrapper<TCommand, Unit>
    where TCommand : ICommand
{
    public VoidCommandWrapper(StrictlyCqrsRegistry registry) : base(registry)
    {
    }

    protected override async Task<Unit> HandleCore(TCommand request, IServiceProvider services, CancellationToken cancellationToken)
    {
        await GetHandler<ICommandHandler<TCommand>>(services).Handle(request, cancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}

internal sealed class CommandWrapper<TCommand, TResponse> : RequestWrapper<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public CommandWrapper(StrictlyCqrsRegistry registry) : base(registry)
    {
    }

    protected override Task<TResponse> HandleCore(TCommand request, IServiceProvider services, CancellationToken cancellationToken) =>
        GetHandler<ICommandHandler<TCommand, TResponse>>(services).Handle(request, cancellationToken);
}

internal sealed class QueryWrapper<TQuery, TResponse> : RequestWrapper<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public QueryWrapper(StrictlyCqrsRegistry registry) : base(registry)
    {
    }

    protected override Task<TResponse> HandleCore(TQuery request, IServiceProvider services, CancellationToken cancellationToken) =>
        GetHandler<IQueryHandler<TQuery, TResponse>>(services).Handle(request, cancellationToken);
}
