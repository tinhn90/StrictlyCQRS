namespace Strictly.CQRS;

/// <summary>Marker for every request (command or query). Do not implement directly.</summary>
public interface IBaseRequest
{
}

/// <summary>A request that produces <typeparamref name="TResponse"/>. Do not implement directly: use <see cref="ICommand"/>, <see cref="ICommand{TResponse}"/> or <see cref="IQuery{TResponse}"/>.</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequest<TResponse> : IBaseRequest
{
}

/// <summary>Marker shared by <see cref="ICommand"/> and <see cref="ICommand{TResponse}"/>. Useful as a constraint for behaviors that only apply to commands.</summary>
public interface IBaseCommand : IBaseRequest
{
}

/// <summary>Marker shared by every <see cref="IQuery{TResponse}"/>. Useful as a constraint for behaviors that only apply to queries.</summary>
public interface IBaseQuery : IBaseRequest
{
}

/// <summary>A command that changes state and returns nothing. Handled by exactly one <see cref="ICommandHandler{TCommand}"/>.</summary>
public interface ICommand : IRequest<Unit>, IBaseCommand
{
}

/// <summary>A command that changes state and returns <typeparamref name="TResponse"/>. Handled by exactly one <see cref="ICommandHandler{TCommand, TResponse}"/>.</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface ICommand<TResponse> : IRequest<TResponse>, IBaseCommand
{
}

/// <summary>A query that reads state without changing it. Handled by exactly one <see cref="IQueryHandler{TQuery, TResponse}"/>.</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IQuery<TResponse> : IRequest<TResponse>, IBaseQuery
{
}
