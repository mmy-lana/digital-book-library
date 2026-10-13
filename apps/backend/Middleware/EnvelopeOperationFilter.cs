using DigitalBookLibrary.Api.Contracts;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace DigitalBookLibrary.Api.Middleware;

/// <summary>
/// Documents that every 2xx response body is wrapped in ApiResponseEnvelope&lt;T&gt;.
/// </summary>
public sealed class EnvelopeOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        foreach (var (statusCode, response) in operation.Responses)
        {
            if (!statusCode.StartsWith('2')) continue;
            var schema = response.Content.TryGetValue("application/json", out var media) ? media.Schema : null;
            if (schema is null || schema.Reference is not null) continue;
            response.Content["application/json"].Schema = new OpenApiSchema
            {
                Type = "object",
                Properties = new Dictionary<string, OpenApiSchema>
                {
                    ["success"] = new() { Type = "boolean" },
                    ["data"] = schema,
                    ["error"] = new()
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenApiSchema>
                        {
                            ["code"] = new() { Type = "string" },
                            ["message"] = new() { Type = "string" },
                            ["details"] = new() { Type = "object" }
                        }
                    },
                    ["meta"] = new()
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenApiSchema>
                        {
                            ["requestId"] = new() { Type = "string" },
                            ["page"] = new() { Type = "integer", Nullable = true },
                            ["pageSize"] = new() { Type = "integer", Nullable = true },
                            ["totalCount"] = new() { Type = "integer", Nullable = true },
                            ["totalPages"] = new() { Type = "integer", Nullable = true }
                        }
                    }
                },
                Required = new HashSet<string> { "success", "data", "error", "meta" }
            };
        }
    }
}
