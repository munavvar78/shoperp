using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrailFlow.Domain.Exceptions;

namespace TrailFlow.Api.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            InsufficientStockException stockEx => (
                StatusCodes.Status409Conflict,
                "Insufficient Stock",
                stockEx.Message),
            EntityNotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                "Resource Not Found",
                notFoundEx.Message),
            UnauthorizedShopAccessException authEx => (
                StatusCodes.Status403Forbidden,
                "Forbidden",
                authEx.Message),
            DomainException domainEx => (
                StatusCodes.Status400BadRequest,
                "Business Rule Violation",
                domainEx.Message),
            ArgumentException argEx => (
                StatusCodes.Status400BadRequest,
                "Invalid Request",
                argEx.Message),
            BadHttpRequestException badReqEx => (
                StatusCodes.Status400BadRequest,
                "Malformed Request",
                badReqEx.Message),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Concurrency Conflict",
                "The record was modified concurrently by another operation. Please retry."),
            DbUpdateException => (
                StatusCodes.Status409Conflict,
                "Database Integrity Conflict",
                "The operation could not be completed due to a data integrity or uniqueness constraint."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                _environment.IsDevelopment()
                    ? exception.Message
                    : "An unexpected error occurred. Please contact support with the traceId.")
        };

        if (statusCode >= 500)
        {
            _logger.LogError(exception, "Unhandled exception for {Method} {Path} (TraceId: {TraceId})",
                context.Request.Method, context.Request.Path, context.TraceIdentifier);
        }
        else
        {
            _logger.LogWarning("Handled {StatusCode} ({Title}) on {Method} {Path}: {Detail}",
                statusCode, title, context.Request.Method, context.Request.Path, detail);
        }

        if (context.Response.HasStarted)
            return;

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var payload = new
        {
            type = $"https://httpstatuses.com/{statusCode}",
            title,
            status = statusCode,
            detail,
            error = detail, // Preserves backward compatibility with Flutter clients reading response.data['error']
            traceId = context.TraceIdentifier
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}

