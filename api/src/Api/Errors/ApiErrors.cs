using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;

namespace Asistente.Api.Errors;

/// <summary>
/// One error shape for every response: <c>{ message, code }</c> plus <c>errors</c> on 422 (docs/api.md).
/// Clients translate the <c>code</c>; the <c>message</c> follows <c>Accept-Language</c> (es by default, en).
/// </summary>
public static class ApiErrors
{
    private static readonly Dictionary<string, (string Es, string En)> Messages = new()
    {
        ["bad_request"] = ("La solicitud no es válida.", "The request is not valid."),
        ["unauthenticated"] = ("Necesitás iniciar sesión.", "You need to sign in."),
        ["invalid_credentials"] = ("Correo o contraseña incorrectos.", "Wrong email or password."),
        ["forbidden"] = ("No tenés permiso para esto.", "You are not allowed to do this."),
        ["not_found"] = ("No existe.", "It does not exist."),
        ["document_processing"] = ("Todavía no hay documentos listos para preguntar.", "No document is ready to ask about yet."),
        ["file_too_large"] = ("El archivo pasa de 10 MB.", "The file is over 10 MB."),
        ["unsupported_file_type"] = ("Tipo de archivo no admitido: subí PDF, Markdown o texto.", "Unsupported file type: upload PDF, Markdown or text."),
        ["duplicate_document"] = ("Ese archivo ya está cargado.", "That file is already loaded."),
        ["validation_failed"] = ("Revisá los datos marcados.", "Check the highlighted fields."),
        ["rate_limited"] = ("Demasiadas preguntas seguidas: esperá un minuto.", "Too many questions in a row: wait a minute."),
        ["model_unavailable"] = ("El modelo no respondió. Probá de nuevo en un momento.", "The model did not answer. Try again in a moment."),
        ["internal_error"] = ("Algo falló de nuestro lado.", "Something failed on our side."),
    };

    public static string Message(string code, HttpContext? http)
    {
        var english = IsEnglish(http);
        return Messages.TryGetValue(code, out var m) ? (english ? m.En : m.Es) : code;
    }

    public static bool IsEnglish(HttpContext? http)
    {
        var header = http?.Request.Headers.AcceptLanguage.ToString();
        return !string.IsNullOrEmpty(header) && header.StartsWith("en", true, CultureInfo.InvariantCulture);
    }

    public static IResult Result(HttpContext http, int status, string code) =>
        Results.Json(new ErrorBody(Message(code, http), code), statusCode: status);

    public static IResult Validation(HttpContext http, IDictionary<string, string[]> errors) =>
        Results.Json(new ValidationErrorBody(Message("validation_failed", http), "validation_failed", errors), statusCode: StatusCodes.Status422UnprocessableEntity);

    public static async Task WriteAsync(HttpContext http, int status, string code)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(new ErrorBody(Message(code, http), code)).ConfigureAwait(false);
    }

    /// <summary>Unhandled exceptions become 500 <c>internal_error</c>, never a stack trace.</summary>
    public static void UseApiErrors(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseExceptionHandler(builder => builder.Run(async http =>
        {
            var error = http.Features.Get<IExceptionHandlerFeature>()?.Error;
            var (status, code) = error switch
            {
                BadHttpRequestException => (StatusCodes.Status400BadRequest, "bad_request"),
                _ => (StatusCodes.Status500InternalServerError, "internal_error"),
            };
            await WriteAsync(http, status, code).ConfigureAwait(false);
        }));

        app.UseStatusCodePages(async context =>
        {
            var http = context.HttpContext;
            if (http.Response.HasStarted || http.Response.ContentLength > 0)
            {
                return;
            }
            var code = http.Response.StatusCode switch
            {
                StatusCodes.Status401Unauthorized => "unauthenticated",
                StatusCodes.Status403Forbidden => "forbidden",
                StatusCodes.Status404NotFound => "not_found",
                StatusCodes.Status429TooManyRequests => "rate_limited",
                _ => null,
            };
            if (code is not null)
            {
                await WriteAsync(http, http.Response.StatusCode, code).ConfigureAwait(false);
            }
        });
    }
}

public sealed record ErrorBody(string Message, string Code);

public sealed record ValidationErrorBody(string Message, string Code, IDictionary<string, string[]> Errors);
