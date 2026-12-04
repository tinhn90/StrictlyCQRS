using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Strictly.CQRS.Behaviors;

/// <summary>Options for <see cref="LoggingBehavior{TRequest, TResponse}"/>.</summary>
public sealed class LoggingBehaviorOptions
{
    /// <summary>The default value of <see cref="SlowRequestThreshold"/>: 500 ms.</summary>
    public static readonly TimeSpan DefaultSlowRequestThreshold = TimeSpan.FromMilliseconds(500);

    /// <summary>Requests that take longer than this are logged as warnings.</summary>
    public TimeSpan SlowRequestThreshold { get; init; } = DefaultSlowRequestThreshold;
}

/// <summary>
/// Logs each request's name and duration at Debug level, slow requests at Warning level, and failures at Warning level.
/// Add it with <see cref="StrictlyCqrsOptions.AddLoggingBehavior"/>.
/// </summary>
public sealed partial class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;
    private readonly TimeSpan _slowRequestThreshold;

    /// <summary>Creates the behavior.</summary>
    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger, LoggingBehaviorOptions? options = null)
    {
        _logger = logger;
        _slowRequestThreshold = options?.SlowRequestThreshold ?? LoggingBehaviorOptions.DefaultSlowRequestThreshold;
    }

    /// <inheritdoc />
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);
        var requestName = typeof(TRequest).Name;
        var start = Stopwatch.GetTimestamp();
        try
        {
            var response = await next().ConfigureAwait(false);
            var elapsed = Stopwatch.GetElapsedTime(start);
            if (elapsed > _slowRequestThreshold)
            {
                LogSlow(_logger, requestName, elapsed.TotalMilliseconds);
            }
            else
            {
                LogHandled(_logger, requestName, elapsed.TotalMilliseconds);
            }

            return response;
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, requestName, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            throw;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handled {RequestName} in {ElapsedMilliseconds:0.0} ms")]
    private static partial void LogHandled(ILogger logger, string requestName, double elapsedMilliseconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slow request: {RequestName} took {ElapsedMilliseconds:0.0} ms")]
    private static partial void LogSlow(ILogger logger, string requestName, double elapsedMilliseconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} failed after {ElapsedMilliseconds:0.0} ms")]
    private static partial void LogFailed(ILogger logger, Exception exception, string requestName, double elapsedMilliseconds);
}
