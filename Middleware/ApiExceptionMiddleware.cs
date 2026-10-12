using ACAG_PSER_Integration.Services.Interfaces;
using System.Text.Json;

namespace ACAG_PSER_Integration.Middleware;

public sealed class ApiExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionMiddleware> _logger;

    public ApiExceptionMiddleware(
        RequestDelegate next,
        ILogger<ApiExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IApiExceptionLogger exceptionLogger)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            // The client cancelled the request or disconnected.
            throw;
        }
        catch (Exception ex)
        {
            var traceId = context.TraceIdentifier;

            _logger.LogError(
                ex,
                "Unhandled API exception. TraceId: {TraceId}, " +
                "Method: {Method}, Path: {Path}",
                traceId,
                context.Request.Method,
                context.Request.Path);

            // Use an independent, bounded timeout for database logging.
            using var timeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await exceptionLogger.LogAsync(
                exception: ex,
                traceId: traceId,
                httpMethod: context.Request.Method,
                requestPath: context.Request.Path.Value,
                applicantCnic: null,
                cancellationToken: timeout.Token);

            if (context.Response.HasStarted)
            {
                // A response has already started; it cannot safely
                // be replaced with a JSON error response.
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode =
                StatusCodes.Status500InternalServerError;

            context.Response.ContentType = "application/json";

            var response = new
            {
                success = false,
                status_code = StatusCodes.Status500InternalServerError,
                message = "An unexpected error occurred.",
                data = (object?)null,
                error = new
                {
                    code = "INTERNAL_SERVER_ERROR",
                    details = $"Please try again later. Reference: {traceId}"
                }
            };

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(response),
                CancellationToken.None);
        }
    }
}