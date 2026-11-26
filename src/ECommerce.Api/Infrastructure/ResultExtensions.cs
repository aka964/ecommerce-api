using ECommerce.Domain.Common;

namespace ECommerce.Api.Infrastructure;

/// <summary>Maps application results to HTTP: success to 2xx, each error type to its status code as RFC 9457 problem details.</summary>
internal static class ResultExtensions
{
    public static IResult ToHttp(this Result result) =>
        result.IsSuccess ? Results.NoContent() : Problem(result.Error);

    public static IResult ToHttp<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Error);

    /// <summary>201 with <c>{ "id": ... }</c> for commands that only return the new id.</summary>
    public static IResult ToCreated(this Result<Guid> result, Func<Guid, string> location) =>
        result.IsSuccess ? Results.Created(location(result.Value), new { id = result.Value }) : Problem(result.Error);

    /// <summary>201 with the full result as the body.</summary>
    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> location) =>
        result.IsSuccess ? Results.Created(location(result.Value), result.Value) : Problem(result.Error);

    public static IResult Problem(Error error) => Results.Problem(
        statusCode: error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        },
        title: error.Code,
        detail: error.Description,
        extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
