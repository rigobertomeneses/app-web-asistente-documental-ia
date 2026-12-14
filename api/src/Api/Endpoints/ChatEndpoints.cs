using Asistente.Api.Ai;
using Asistente.Api.Auth;
using Asistente.Api.Conversations;
using Asistente.Api.Errors;
using Asistente.Api.UseCases;

namespace Asistente.Api.Endpoints;

/// <summary>Conversations and the answer stream (docs/api.md, T7). Every route needs a signed-in user.</summary>
public static class ChatEndpoints
{
    public static IEndpointRouteBuilder MapChat(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/conversations");
        group.MapPost("", CreateAsync);
        group.MapGet("", ListAsync);
        group.MapGet("/{id:int}", GetAsync);
        group.MapDelete("/{id:int}", DeleteAsync);
        group.MapPost("/{id:int}/ask", AskAsync).RequireRateLimiting(AiModule.AskPolicy);
        return api;
    }

    private static string FallbackTitle(HttpContext http) =>
        ApiErrors.IsEnglish(http) ? "New conversation" : "Nueva conversación";

    private static string Language(HttpContext http) => ApiErrors.IsEnglish(http) ? "en" : "es";

    private static async Task<IResult> CreateAsync(
        CreateConversationRequest? body, HttpContext http, CurrentUser me, ConversationService conversations, CancellationToken ct)
    {
        var title = body?.Title?.Trim();
        if (title is { Length: > ConversationService.MaxTitleLength })
        {
            return ApiErrors.Validation(http, new Dictionary<string, string[]>
            {
                ["title"] = [ApiErrors.IsEnglish(http) ? "At most 200 characters." : "Hasta 200 caracteres."],
            });
        }
        var conversation = await conversations.CreateAsync(me.Id, title, ct).ConfigureAwait(false);
        var dto = ConversationMapping.ToDto(conversation, FallbackTitle(http));
        return Results.Created($"/api/v1/conversations/{conversation.Id}", dto);
    }

    private static async Task<IResult> ListAsync(
        int? page, int? pageSize, HttpContext http, CurrentUser me, ConversationService conversations, CancellationToken ct)
    {
        var p = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 20, 1, ConversationService.MaxPageSize);
        var (items, total) = await conversations.ListAsync(me.Id, p, size, ct).ConfigureAwait(false);
        var fallback = FallbackTitle(http);
        return Results.Ok(new PageDto<ConversationDto>(items.Select(c => ConversationMapping.ToDto(c, fallback)).ToList(), p, size, total));
    }

    private static async Task<IResult> GetAsync(
        int id, HttpContext http, CurrentUser me, ConversationService conversations, CancellationToken ct)
    {
        var (access, conversation) = await conversations.FindAsync(me.Id, id, withMessages: true, ct).ConfigureAwait(false);
        if (access != ConversationAccess.Allowed)
        {
            return AccessError(http, access);
        }
        var messages = conversation!.Messages
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(ConversationMapping.ToDto)
            .ToList();
        return Results.Ok(ConversationMapping.ToDto(conversation, FallbackTitle(http), messages));
    }

    private static async Task<IResult> DeleteAsync(
        int id, HttpContext http, CurrentUser me, ConversationService conversations, CancellationToken ct)
    {
        var access = await conversations.DeleteAsync(me.Id, id, ct).ConfigureAwait(false);
        return access == ConversationAccess.Allowed ? Results.NoContent() : AccessError(http, access);
    }

    private static async Task<IResult> AskAsync(
        int id, AskRequest? body, HttpContext http, CurrentUser me, AskQuestion askQuestion)
    {
        var preparation = await askQuestion.PrepareAsync(me.Id, id, body?.Question, http.RequestAborted).ConfigureAwait(false);
        switch (preparation.Rejection)
        {
            case AskRejection.NotFound:
                return ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found");
            case AskRejection.Forbidden:
                return ApiErrors.Result(http, StatusCodes.Status403Forbidden, "forbidden");
            case AskRejection.Invalid:
                return ApiErrors.Validation(http, new Dictionary<string, string[]>
                {
                    ["question"] = [QuestionMessage(http, preparation.ValidationError)],
                });
            case AskRejection.NoReadyDocuments:
                return ApiErrors.Result(http, StatusCodes.Status409Conflict, "document_processing");
        }

        ServerSentEventSink.Prepare(http);
        await askQuestion
            .StreamAsync(preparation, me.Id, Language(http), new ServerSentEventSink(http), http.RequestAborted)
            .ConfigureAwait(false);
        return Results.Empty;
    }

    private static string QuestionMessage(HttpContext http, string? error)
    {
        var english = ApiErrors.IsEnglish(http);
        return error == AskQuestion.QuestionTooLong
            ? english ? "At most 1000 characters." : "Hasta 1000 caracteres."
            : english ? "Write a question." : "Escribí una pregunta.";
    }

    private static IResult AccessError(HttpContext http, ConversationAccess access) => access == ConversationAccess.Forbidden
        ? ApiErrors.Result(http, StatusCodes.Status403Forbidden, "forbidden")
        : ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found");
}
