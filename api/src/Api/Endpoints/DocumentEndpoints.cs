using Asistente.Api.Auth;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.Documents;
using Asistente.Api.Errors;
using Asistente.Api.Search;
using Asistente.Api.UseCases;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Endpoints;

/// <summary>Documents and chunks (docs/api.md, task T5). Reading is for any signed-in user; upload and delete for owners.</summary>
public static class DocumentEndpoints
{
    private const int MaxPageSize = 100;

    // Room for the multipart boundaries and the title field on top of the 10 MB file.
    private const long MaxRequestBytes = IngestDocument.MaxFileBytes + (64 * 1024);

    private static readonly string[] Statuses = [DocumentStatus.Processing, DocumentStatus.Ready, DocumentStatus.Failed];

    public static IEndpointRouteBuilder MapDocuments(this IEndpointRouteBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/documents", ListAsync);
        api.MapPost("/documents", UploadAsync).RequireAuthorization(AuthModule.OwnerOnly);
        api.MapGet("/documents/{id:int}", GetAsync);
        api.MapGet("/documents/{id:int}/chunks", ChunksAsync);
        api.MapGet("/chunks/{id:int}", ChunkAsync);
        api.MapDelete("/documents/{id:int}", DeleteAsync).RequireAuthorization(AuthModule.OwnerOnly);
        return api;
    }

    private static async Task<IResult> ListAsync(
        HttpContext http, AppDbContext db, string? status, string? q, int? page, int? pageSize, CancellationToken ct)
    {
        var errors = PagingErrors(http, page, pageSize);
        if (status is not null && !Statuses.Contains(status, StringComparer.Ordinal))
        {
            errors["status"] = [Say(http, "El estado tiene que ser processing, ready o failed.", "Status must be processing, ready or failed.")];
        }
        if (q is { Length: > 200 })
        {
            errors["q"] = [Say(http, "La búsqueda admite hasta 200 caracteres.", "Search text allows up to 200 characters.")];
        }
        if (errors.Count > 0)
        {
            return ApiErrors.Validation(http, errors);
        }

        var query = db.Documents.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(d => d.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var text = q.Trim();
            query = query.Where(d => d.Title.Contains(text) || d.FileName.Contains(text));
        }

        var (number, size) = (page ?? 1, pageSize ?? 20);
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(d => d.UploadedAt).ThenByDescending(d => d.Id)
            .Skip((number - 1) * size).Take(size)
            .Select(d => new DocumentSummary(
                d.Id, d.Title, d.FileName, d.MediaType, d.Status, d.PageCount, d.ChunkCount, d.UploadedBy!.Name, Utc.Mark(d.UploadedAt)))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Results.Ok(new PageOf<DocumentSummary>(items, number, size, total));
    }

    private static async Task<IResult> UploadAsync(HttpContext http, IngestDocument ingest, AppDbContext db, CurrentUser me, CancellationToken ct)
    {
        if (http.Request.ContentLength > MaxRequestBytes)
        {
            return ApiErrors.Result(http, StatusCodes.Status413PayloadTooLarge, "file_too_large");
        }
        if (!http.Request.HasFormContentType)
        {
            return ApiErrors.Validation(http, FileRequired(http));
        }

        IFormCollection form;
        try
        {
            form = await http.Request.ReadFormAsync(new FormOptions { MultipartBodyLengthLimit = MaxRequestBytes }, ct).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            return ApiErrors.Result(http, StatusCodes.Status413PayloadTooLarge, "file_too_large");
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return ApiErrors.Result(http, StatusCodes.Status413PayloadTooLarge, "file_too_large");
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
        {
            return ApiErrors.Validation(http, FileRequired(http));
        }
        if (file.Length > IngestDocument.MaxFileBytes)
        {
            return ApiErrors.Result(http, StatusCodes.Status413PayloadTooLarge, "file_too_large");
        }
        var title = form["title"].ToString().Trim();
        if (title.Length > IngestDocument.MaxTitleLength)
        {
            return ApiErrors.Validation(http, new Dictionary<string, string[]>
            {
                ["title"] = [Say(http, "El título admite hasta 200 caracteres.", "The title allows up to 200 characters.")],
            });
        }

        byte[] content;
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, ct).ConfigureAwait(false);
            content = buffer.ToArray();
        }

        var outcome = await ingest
            .StartAsync(new IngestUpload(file.FileName, file.ContentType, title.Length > 0 ? title : null, content, me.Id), ct)
            .ConfigureAwait(false);
        if (outcome.Document is not { } document)
        {
            return outcome.ErrorCode == "validation_failed"
                ? ApiErrors.Validation(http, FileRequired(http))
                : ApiErrors.Result(http, outcome.StatusCode, outcome.ErrorCode ?? "bad_request");
        }

        var summary = await db.Documents.AsNoTracking()
            .Where(d => d.Id == document.Id)
            .Select(d => new DocumentSummary(
                d.Id, d.Title, d.FileName, d.MediaType, d.Status, d.PageCount, d.ChunkCount, d.UploadedBy!.Name, Utc.Mark(d.UploadedAt)))
            .FirstAsync(ct)
            .ConfigureAwait(false);
        return Results.Accepted($"/api/v1/documents/{document.Id}", summary);
    }

    private static async Task<IResult> GetAsync(int id, HttpContext http, AppDbContext db, CancellationToken ct)
    {
        var detail = await db.Documents.AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new DocumentDetail(
                d.Id, d.Title, d.FileName, d.MediaType, d.Status, d.PageCount, d.ChunkCount, d.UploadedBy!.Name, Utc.Mark(d.UploadedAt),
                d.SizeBytes, d.FailureReason))
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        return detail is null ? ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found") : Results.Ok(detail);
    }

    private static async Task<IResult> ChunksAsync(int id, HttpContext http, AppDbContext db, int? page, int? pageSize, CancellationToken ct)
    {
        var errors = PagingErrors(http, page, pageSize);
        if (errors.Count > 0)
        {
            return ApiErrors.Validation(http, errors);
        }
        if (!await db.Documents.AnyAsync(d => d.Id == id, ct).ConfigureAwait(false))
        {
            return ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found");
        }

        var (number, size) = (page ?? 1, pageSize ?? 20);
        var query = db.Chunks.AsNoTracking().Where(c => c.DocumentId == id);
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var items = await query
            .OrderBy(c => c.Ordinal)
            .Skip((number - 1) * size).Take(size)
            .Select(c => new ChunkDto(c.Id, c.DocumentId, c.Document!.Title, c.Ordinal, c.Page, c.Heading, c.Text))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Results.Ok(new PageOf<ChunkDto>(items, number, size, total));
    }

    private static async Task<IResult> ChunkAsync(int id, HttpContext http, AppDbContext db, CancellationToken ct)
    {
        var chunk = await db.Chunks.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ChunkDto(c.Id, c.DocumentId, c.Document!.Title, c.Ordinal, c.Page, c.Heading, c.Text))
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        return chunk is null ? ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found") : Results.Ok(chunk);
    }

    private static async Task<IResult> DeleteAsync(int id, HttpContext http, InvertedIndex index, TimeProvider clock, CancellationToken ct)
    {
        var removed = await index.RemoveAsync(id, clock.GetUtcNow().UtcDateTime, ct).ConfigureAwait(false);
        return removed ? Results.NoContent() : ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found");
    }

    private static Dictionary<string, string[]> PagingErrors(HttpContext http, int? page, int? pageSize)
    {
        var errors = new Dictionary<string, string[]>();
        if (page is < 1)
        {
            errors["page"] = [Say(http, "La página empieza en 1.", "Page starts at 1.")];
        }
        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [Say(http, "El tamaño de página va de 1 a 100.", "Page size goes from 1 to 100.")];
        }
        return errors;
    }

    private static Dictionary<string, string[]> FileRequired(HttpContext http) => new()
    {
        ["file"] = [Say(http, "Elegí un archivo PDF, Markdown o de texto.", "Choose a PDF, Markdown or text file.")],
    };

    private static string Say(HttpContext http, string es, string en) => ApiErrors.IsEnglish(http) ? en : es;
}
