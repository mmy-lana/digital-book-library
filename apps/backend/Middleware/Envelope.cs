using DigitalBookLibrary.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBookLibrary.Api.Middleware;

public class AppException(string code, string message, int statusCode, Dictionary<string, string[]>? details = null)
    : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
    public Dictionary<string, string[]>? Details { get; } = details;
}

public sealed class ValidationAppException(Dictionary<string, string[]> details)
    : AppException("VALIDATION_ERROR", "One or more validation errors occurred.", 400, details);

public sealed class NotFoundAppException(string message = "The requested resource was not found.")
    : AppException("NOT_FOUND", message, 404);

public sealed class ConflictAppException(string code, string message)
    : AppException(code, message, 409);

public sealed class ForbiddenAppException(string message = "You do not have access to this resource.")
    : AppException("FORBIDDEN", message, 403);

public sealed class UnauthorizedAppException(string message = "Authentication is required.")
    : AppException("UNAUTHORIZED", message, 401);

public sealed class RateLimitedAppException(string message = "Too many requests. Please slow down.")
    : AppException("RATE_LIMITED", message, 429);

public static class EnvelopeExtensions
{
    public static IActionResult EnvelopeOk<T>(this ControllerBase controller, T? data, EnvelopeMeta? meta = null, int status = 200)
        => new ObjectResult(new ApiResponseEnvelope<T>(true, data, null, meta ?? EnvelopeMetaFactory.Create(controller.HttpContext))) { StatusCode = status };

    public static IActionResult EnvelopeCreated<T>(this ControllerBase controller, T data, string location)
    {
        controller.HttpContext.Response.Headers.Location = location;
        return controller.EnvelopeOk(data, status: 201);
    }

    public static IActionResult EnvelopeNoContent(this ControllerBase controller)
        => new ObjectResult(new ApiResponseEnvelope<object>(true, null, null, EnvelopeMetaFactory.Create(controller.HttpContext))) { StatusCode = 204 };

    public static IActionResult EnvelopeError(this ControllerBase controller, int status, string code, string message, Dictionary<string, string[]>? details = null)
        => new ObjectResult(new ApiResponseEnvelope<object>(false, null, new ApiError(code, message, details), EnvelopeMetaFactory.Create(controller.HttpContext))) { StatusCode = status };
}

public static class EnvelopeMetaFactory
{
    public static EnvelopeMeta Create(HttpContext ctx) => new()
    {
        RequestId = ctx.Items["RequestId"] as string ?? ctx.TraceIdentifier
    };

    public static EnvelopeMeta ForPage(HttpContext ctx, int page, int pageSize, int totalCount, int totalPages) => new()
    {
        RequestId = ctx.Items["RequestId"] as string ?? ctx.TraceIdentifier,
        Page = page, PageSize = pageSize, TotalCount = totalCount, TotalPages = totalPages
    };
}
