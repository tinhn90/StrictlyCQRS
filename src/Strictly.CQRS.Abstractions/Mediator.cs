namespace Strictly.CQRS;

/// <summary>Sends commands and queries to their single handler.</summary>
/// <remarks>
/// Call <see cref="SenderExtensions.Send{TResponse}(ISender, IRequest{TResponse}, CancellationToken)"/> (<c>sender.Send(request)</c>).
/// In projects that declare handlers, the Strictly.CQRS source generator adds a <c>Send</c> overload per request whose
/// documentation links to the handler, so "Go to Definition" on <c>Send</c> leads to the handler instead of this library.
/// </remarks>
public interface ISender
{
    /// <summary>Dispatches the request through the pipeline to its handler. Prefer <c>Send</c>.</summary>
    Task<TResponse> Dispatch<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

/// <summary>Publishes notifications to all their handlers.</summary>
public interface IPublisher
{
    /// <summary>Publishes the notification to every registered handler, one after another, in registration order.</summary>
    Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification;
}

/// <summary>Sends requests and publishes notifications.</summary>
public interface IMediator : ISender, IPublisher
{
}

/// <summary>The <c>Send</c> entry point.</summary>
public static class SenderExtensions
{
    /// <summary>Sends the request through the pipeline to its handler.</summary>
    /// <remarks>
    /// When the request's handler is declared in a project that references Strictly.CQRS, a generated, more specific
    /// <c>Send</c> overload is chosen instead; its documentation links to the handler.
    /// </remarks>
    public static Task<TResponse> Send<TResponse>(this ISender sender, IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        if (sender is null) throw new ArgumentNullException(nameof(sender));
        return sender.Dispatch(request, cancellationToken);
    }
}
