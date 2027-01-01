using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;
using PrayerTimeEngine.Api.Endpoints;
using PrayerTimeEngine.Core.Domain.Models;

namespace PrayerTimeEngine.Api.Hosting;

/// <summary>Error answers: <c>{ "error": "..." }</c>.</summary>
public static class ErrorResponses
{
    public static IResult Create(int statusCode, string message) =>
        Results.Json(new ErrorBody(message), statusCode: statusCode);

    public sealed record ErrorBody(string Error);
}

/// <summary>Thrown by endpoints for invalid input; answered with 400.</summary>
public class BadRequestException(string message) : Exception(message);

/// <summary>
/// Failures of the external services keep the meaning the app can act on: 404 (no such place or data),
/// 429 (quota, with Retry-After) and 504 (timeout). Everything else behind the API is 502 for the client.
/// For the prayer times a used up quota is 503 instead of 429: the app pauses all its requests to this
/// API after a 429, but here only one of several providers is affected.
/// </summary>
public class ExternalServiceExceptionHandler(ILogger<ExternalServiceExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>Which service behind the API failed, and how (<see cref="EExternalServiceFailure"/>), so the app can name it.</summary>
    public const string FailedServiceHeaderName = "X-Failed-Service";
    public const string FailureHeaderName = "X-Failure";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int status, string message) = exception switch
        {
            BadRequestException badRequest => (StatusCodes.Status400BadRequest, badRequest.Message),
            PrayerTimesNotAvailableForDateException notAvailable => (StatusCodes.Status404NotFound, notAvailable.Message),
            _ when ExternalServiceException.FindIn(exception) is ExternalServiceException external => Map(external, httpContext),
            _ => (StatusCodes.Status500InternalServerError, "Internal error"),
        };

        if (status >= 500)
        {
            logger.LogWarning(exception, "Request {Path} failed with {Status}", httpContext.Request.Path, status);
        }

        httpContext.Response.StatusCode = status;
        httpContext.Response.Headers.CacheControl = "no-store";
        await httpContext.Response.WriteAsJsonAsync(new ErrorResponses.ErrorBody(message), cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static (int Status, string Message) Map(ExternalServiceException exception, HttpContext httpContext)
    {
        httpContext.Response.Headers[FailedServiceHeaderName] = exception.ServiceName;
        httpContext.Response.Headers[FailureHeaderName] = exception.Failure.ToString();

        switch (exception.Failure)
        {
            case EExternalServiceFailure.NotFound:
                return (StatusCodes.Status404NotFound, $"{exception.ServiceName}: not found");
            case EExternalServiceFailure.RateLimited:
            case EExternalServiceFailure.TemporarilyPaused:
                if (!PlaceEndpoints.IsPlaceLookup(httpContext.Request.Path))
                {
                    return (StatusCodes.Status503ServiceUnavailable, $"{exception.ServiceName}: too many requests");
                }

                if (exception.AvailableAgainAt is DateTimeOffset availableAgainAt)
                {
                    int seconds = Math.Max(1, (int)Math.Ceiling((availableAgainAt - DateTimeOffset.UtcNow).TotalSeconds));
                    httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }
                return (StatusCodes.Status429TooManyRequests, $"{exception.ServiceName}: too many requests");
            case EExternalServiceFailure.Timeout:
                return (StatusCodes.Status504GatewayTimeout, $"{exception.ServiceName}: timeout");
            default:
                return (StatusCodes.Status502BadGateway, $"{exception.ServiceName}: {exception.Failure}");
        }
    }
}
