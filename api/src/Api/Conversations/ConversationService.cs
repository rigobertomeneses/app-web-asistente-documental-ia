using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Conversations;

public enum ConversationAccess
{
    Allowed,
    NotFound,
    Forbidden,
}

/// <summary>
/// Conversations of one user (RQ-5). Every read filters by the caller; reading someone else's conversation is a 403,
/// a missing one a 404 (docs/api.md). Without a title, the first question names the conversation.
/// </summary>
public sealed class ConversationService(AppDbContext db, TimeProvider clock)
{
    public const int MaxTitleLength = 200;
    public const int MaxPageSize = 100;
    private const int TitleWords = 8;
    private const int TitleChars = 80;

    public async Task<Conversation> CreateAsync(int userId, string? title, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var conversation = new Conversation
        {
            UserId = userId,
            // Empty until the first question names it (see TitleFromQuestion).
            Title = title?.Trim() ?? "",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return conversation;
    }

    public async Task<(IReadOnlyList<Conversation> Items, int Total)> ListAsync(int userId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Conversations.AsNoTracking().Where(c => c.UserId == userId);
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(c => c.UpdatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return (items, total);
    }

    /// <summary>Finds a conversation and says whether the caller may use it.</summary>
    public async Task<(ConversationAccess Access, Conversation? Conversation)> FindAsync(
        int userId, int conversationId, bool withMessages, CancellationToken ct)
    {
        IQueryable<Conversation> query = db.Conversations;
        if (withMessages)
        {
            query = query.AsNoTracking()
                .Include(c => c.Messages).ThenInclude(m => m.Citations)
                .Include(c => c.Messages).ThenInclude(m => m.Usage)
                .AsSplitQuery();
        }
        var conversation = await query.FirstOrDefaultAsync(c => c.Id == conversationId, ct).ConfigureAwait(false);
        if (conversation is null)
        {
            return (ConversationAccess.NotFound, null);
        }
        return conversation.UserId == userId
            ? (ConversationAccess.Allowed, conversation)
            : (ConversationAccess.Forbidden, null);
    }

    public async Task<ConversationAccess> DeleteAsync(int userId, int conversationId, CancellationToken ct)
    {
        var (access, conversation) = await FindAsync(userId, conversationId, withMessages: false, ct).ConfigureAwait(false);
        if (access != ConversationAccess.Allowed)
        {
            return access;
        }
        db.Conversations.Remove(conversation!);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return ConversationAccess.Allowed;
    }

    /// <summary>The first words of a question, at most 8 words or 80 characters, with «…» when cut.</summary>
    public static string TitleFromQuestion(string question)
    {
        ArgumentNullException.ThrowIfNull(question);
        var words = question.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var title = string.Join(' ', words.Take(TitleWords));
        var cut = words.Length > TitleWords;
        if (title.Length > TitleChars)
        {
            title = title[..TitleChars].TrimEnd();
            cut = true;
        }
        return cut ? title + "…" : title;
    }
}
