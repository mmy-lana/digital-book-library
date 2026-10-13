using DigitalBookLibrary.Api.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace DigitalBookLibrary.Api.Middleware;

public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        var requestId = ctx.Request.Headers.TryGetValue("X-Request-Id", out var rid) && !string.IsNullOrWhiteSpace(rid)
            ? rid.ToString() : Guid.NewGuid().ToString("N")[..12];
        ctx.Items["RequestId"] = requestId;
        ctx.Response.Headers["X-Request-Id"] = requestId;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await next(ctx);
        }
        catch (AppException ex)
        {
            logger.LogWarning("AppException {Code} on {Path}: {Message}", ex.Code, ctx.Request.Path, ex.Message);
            await WriteError(ctx, ex.StatusCode, ex.Code, ex.Message, ex.Details);
        }
        catch (DbUpdateConcurrencyException)
        {
            await WriteError(ctx, 409, "STALE_VERSION", "The resource was modified by another request. Please re-fetch and try again.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
            await WriteError(ctx, 500, "INTERNAL", "An unexpected error occurred. Reference: " + requestId);
        }
        finally
        {
            sw.Stop();
            logger.LogInformation("HTTP {Method} {Path} -> {Status} in {Latency}ms requestId={RequestId}",
                ctx.Request.Method, ctx.Request.Path, ctx.Response.StatusCode, sw.ElapsedMilliseconds, requestId);
        }
    }

    private static async Task WriteError(HttpContext ctx, int status, string code, string message, Dictionary<string, string[]>? details = null)
    {
        if (ctx.Response.HasStarted) return;
        ctx.Response.Clear();
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json";
        var body = new ApiResponseEnvelope<object>(false, null, new ApiError(code, message, details),
            EnvelopeMetaFactory.Create(ctx));
        await ctx.Response.WriteAsync(JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        }));
    }
}
