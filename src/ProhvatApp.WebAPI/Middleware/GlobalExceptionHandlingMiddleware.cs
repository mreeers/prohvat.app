using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Security.Authentication;
using System.Text.Json;

namespace ProhvatApp.WebAPI.Middleware;

public class GlobalExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlingMiddleware> _logger;

    public GlobalExceptionHandlingMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An unhandled exception occurred");
            await HandleExceptionAsync(context, ex);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var response = new ProblemDetails
        {
            Instance = context.Request.Path
        };

        switch (exception)
        {
            case ValidationException validationException:
                context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                response.Title = "Validation Failed";
                response.Status = (int)HttpStatusCode.BadRequest;
                response.Detail = "One or more validation errors occurred.";
                response.Extensions["errors"] = validationException.Errors
                    .GroupBy(e => e.PropertyName, e => e.ErrorMessage)
                    .ToDictionary(g => g.Key, g => g.ToArray());
                break;

            case AuthenticationException authException:
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                response.Title = "Unauthorized";
                response.Status = (int)HttpStatusCode.Unauthorized;
                response.Detail = authException.Message;
                break;

            case UnauthorizedAccessException:
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                response.Title = "Forbidden";
                response.Status = (int)HttpStatusCode.Forbidden;
                response.Detail = exception.Message;
                break;

            case KeyNotFoundException notFoundException:
                context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                response.Title = "Not Found";
                response.Status = (int)HttpStatusCode.NotFound;
                response.Detail = notFoundException.Message;
                break;

            case InvalidOperationException conflictException:
                context.Response.StatusCode = (int)HttpStatusCode.Conflict;
                response.Title = "Conflict";
                response.Status = (int)HttpStatusCode.Conflict;
                response.Detail = conflictException.Message;
                break;

            case ArgumentException argumentException:
                context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                response.Title = "Bad Request";
                response.Status = (int)HttpStatusCode.BadRequest;
                response.Detail = argumentException.Message;
                break;

            default:
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                response.Title = "Internal Server Error";
                response.Status = (int)HttpStatusCode.InternalServerError;
                response.Detail = "An unexpected error occurred.";
                break;
        }

        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}
