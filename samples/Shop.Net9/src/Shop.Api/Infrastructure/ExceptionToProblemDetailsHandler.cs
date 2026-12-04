using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Shop.Application.Common;

namespace Shop.Api.Infrastructure;

/// <summary>Maps exceptions thrown through the CQRS pipeline to RFC 9457 problem details.</summary>
internal sealed class ExceptionToProblemDetailsHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        IResult? result = exception switch
        {
            ValidationException validation => TypedResults.ValidationProblem(
                validation.Errors
                    .GroupBy(e => e.PropertyName, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal)),
            NotFoundException notFound => TypedResults.Problem(notFound.Message, statusCode: StatusCodes.Status404NotFound),
            _ => null,
        };

        if (result is null)
        {
            return false;
        }

        await result.ExecuteAsync(httpContext);
        return true;
    }
}
