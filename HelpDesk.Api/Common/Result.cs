using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace HelpDesk.Api.Common;

public class Result<T> : IResult, IEndpointMetadataProvider
{
    // Описание успешного ответа для OpenAPI: по нему генерируются типы фронтенда
    public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder) =>
        builder.Metadata.Add(new ProducesResponseTypeAttribute(typeof(Result<T>), StatusCodes.Status200OK, "application/json"));

    public int Code { get; private init; }
    public bool IsSuccess => Code is >= 200 and < 300;

    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Message { get; private init; }

    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public T? Value { get; private init; }

    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public List<string>? Errors { get; private init; }

    public static Result<T> Ok(T? value = default, string? message = null) =>
        new() { Code = 200, Value = value, Message = message };
    public static Result<T> Created(T? value = default, string? message = null) =>
        new() { Code = 201, Value = value, Message = message };

    public static Result<T> BadRequest(string? message = null, List<string>? errors = null) =>
        new() { Code = 400, Message = message, Errors = errors };
    public static Result<T> Unauthorized(string? message = null) =>
        new() { Code = 401, Message = message };
    public static Result<T> Forbidden(string? message = null) =>
        new() { Code = 403, Message = message };
    public static Result<T> NotFound(string? message = null) =>
        new() { Code = 404, Message = message };
    public static Result<T> Conflict(string? message = null) =>
        new() { Code = 409, Message = message };
    public static Result<T> InternalServerError(string? message = null) =>
        new() { Code = 500, Message = message };

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = Code;
        httpContext.Response.ContentType = "application/json; charset=utf-8";
        await httpContext.Response.WriteAsync(JsonConvert.SerializeObject(this, JsonDefaults.Settings));
    }
}