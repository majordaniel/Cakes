using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using CakeShop.Application.Finance;
using CakeShop.Application.Common;

namespace CakeShop.Api.Middleware;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is FinancePeriodLockedException lockedPeriod)
        {
            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Finance period is locked.",
                    Detail = lockedPeriod.Message,
                    Extensions = { ["code"] = "FINANCE_PERIOD_LOCKED", ["traceId"] = httpContext.TraceIdentifier }
                },
                Exception = exception
            });
        }
        if (exception is FeatureDisabledException featureDisabled)
        {
            httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Feature unavailable.",
                    Detail = featureDisabled.Message,
                    Extensions = { ["code"] = featureDisabled.Code, ["traceId"] = httpContext.TraceIdentifier }
                },
                Exception = exception
            });
        }
        logger.LogError(exception, "Unhandled request exception. TraceId: {TraceId}", httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "https://httpstatuses.com/500",
            Extensions = { ["traceId"] = httpContext.TraceIdentifier }
        };

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        });
    }
}
