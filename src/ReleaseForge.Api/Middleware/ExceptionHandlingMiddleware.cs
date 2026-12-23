using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Domain.Common;

namespace ReleaseForge.Api.Middleware;

internal sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var statusCode = HttpStatusCode.InternalServerError;
        object response;

        if (exception is ValidationException validationEx)
        {
            statusCode = HttpStatusCode.BadRequest;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = "Validation failed",
                validationEx.Errors
            };
        }
        else if (exception is NotFoundException)
        {
            statusCode = HttpStatusCode.NotFound;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = exception.Message
            };
        }
        else if (exception is ForbiddenException)
        {
            statusCode = HttpStatusCode.Forbidden;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = exception.Message
            };
        }
        else if (exception is DbUpdateConcurrencyException or ConcurrencyConflictException)
        {
            statusCode = HttpStatusCode.Conflict;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = "The record was changed by someone else. Reload and try again."
            };
        }
        else if (exception is DbUpdateException
                 {
                     InnerException: PostgresException
                     {
                         SqlState: PostgresErrorCodes.UniqueViolation
                     }
                 })
        {
            statusCode = HttpStatusCode.Conflict;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = "This change conflicts with an existing record."
            };
        }
        else if (exception is InvalidOperationException)
        {
            statusCode = HttpStatusCode.Conflict;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = exception.Message
            };
        }
        else if (exception is ArgumentException)
        {
            statusCode = HttpStatusCode.BadRequest;
            response = new
            {
                StatusCode = (int)statusCode,
                Message = exception.Message
            };
        }
        else
        {
            response = new
            {
                StatusCode = (int)statusCode,
                Message = "An unexpected error occurred."
            };
        }

        if (statusCode == HttpStatusCode.InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }

        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}
