using AdoNetDataService.Api.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AdoNetDataService.Api.Middleware;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = 499;
            return true;
        }

        var (statusCode, title, detail) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource Not Found", exception.Message),
            DuplicateResourceException => (StatusCodes.Status409Conflict, "Duplicate Resource", exception.Message),
            InsufficientStockException => (StatusCodes.Status409Conflict, "Insufficient Stock", exception.Message),
            ResourceConflictException => (StatusCodes.Status409Conflict, "Resource Conflict", exception.Message),
            SqlException sqlEx => (
                StatusCodes.Status503ServiceUnavailable,
                "Database Error",
                environment.IsDevelopment()
                    ? $"SQL Error {sqlEx.Number}: {sqlEx.Message}"
                    : "A database error occurred while processing your request."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Unexpected Server Error",
                environment.IsDevelopment()
                    ? exception.Message
                    : "An unexpected error occurred while processing your request.")
        };

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Handled domain error ({StatusCode}) for {Method} {Path}: {Message}",
                statusCode, httpContext.Request.Method, httpContext.Request.Path, exception.Message);
        }

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);

        return true;
    }
}
