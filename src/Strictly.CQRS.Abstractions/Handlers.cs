namespace Strictly.CQRS;

/// <summary>Handles a <see cref="ICommand"/> that returns nothing.</summary>
/// <typeparam name="TCommand">The command type.</typeparam>
public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    /// <summary>Handles the command.</summary>
    Task Handle(TCommand command, CancellationToken cancellationToken);
}

/// <summary>Handles a <see cref="ICommand{TResponse}"/>.</summary>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    /// <summary>Handles the command.</summary>
    Task<TResponse> Handle(TCommand command, CancellationToken cancellationToken);
}

/// <summary>Handles a <see cref="IQuery{TResponse}"/>.</summary>
/// <typeparam name="TQuery">The query type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    /// <summary>Handles the query.</summary>
    Task<TResponse> Handle(TQuery query, CancellationToken cancellationToken);
}
