using ECommerce.Application.Abstractions;
using Microsoft.AspNetCore.Diagnostics;

namespace ECommerce.Api.Infrastructure;

/// <summary>Turns unexpected exceptions into a 500 problem without leaking details; concurrency conflicts into a 409.</summary>
internal sealed partial class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            ConcurrencyConflictException => (StatusCodes.Status409Conflict, "Concurrency.Conflict"),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Request.Invalid"),
            _ => (StatusCodes.Status500InternalServerError, "Server.Error"),
        };

        if (status == StatusCodes.Status500InternalServerError)
            LogUnhandled(logger, exception, httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = status,
                Title = title,
                Detail = status == StatusCodes.Status409Conflict ? "The data changed while you were working. Please retry." : null,
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for request {TraceId}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string traceId);
}
