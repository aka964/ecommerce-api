using System.Diagnostics;
using ECommerce.Domain.Common;
using Mediator;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Behaviors;

/// <summary>
/// Logs the message type, outcome and duration. Never the message itself: commands carry
/// passwords, addresses and phone numbers.
/// </summary>
public sealed partial class LoggingBehavior<TMessage, TResponse>(ILogger<LoggingBehavior<TMessage, TResponse>> logger)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
{
    public async ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var response = await next(message, cancellationToken);
        var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        if (response is Result { IsFailure: true } failed)
            LogFailed(logger, typeof(TMessage).Name, failed.Error.Code, elapsedMs);
        else
            LogHandled(logger, typeof(TMessage).Name, elapsedMs);

        return response;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Message} handled in {ElapsedMs:0} ms")]
    private static partial void LogHandled(ILogger logger, string message, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Message} failed with {ErrorCode} in {ElapsedMs:0} ms")]
    private static partial void LogFailed(ILogger logger, string message, string errorCode, double elapsedMs);
}
