using System.Net.Http.Json;
using Asistente.Api.Documents;
using Asistente.Api.Tests.Infrastructure;
using Asistente.Api.Usage;

namespace Asistente.Api.Tests.Integration;

public sealed class UsageTests(ApiFactory api) : DatabaseTest(api)
{
    [Fact]
    public async Task Every_answer_stores_exactly_one_usage_row()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        await owner.UploadCorpusFileAsync("02-politica-de-honorarios.md", Ct);
        using var staff = await SignInAsync(ApiFactory.StaffEmail);
        var conversation = await staff.CreateConversationAsync(Ct);

        var answered = await staff.AskAsync(conversation.Id, "¿Cuánto cuesta la primera consulta de diagnóstico?", Ct);
        var unanswered = await staff.AskAsync(conversation.Id, "¿Qué dice el zorblax sobre los qwimpos?", Ct);

        var messageIds = new[] { answered, unanswered }
            .Select(events => events[^1].Data.GetProperty("messageId").GetInt32())
            .Order()
            .ToList();
        var page = await owner.Http.GetFromJsonAsync<PageOf<UsageRecordDto>>("/api/v1/usage/requests", Ct);
        Assert.NotNull(page);
        Assert.Equal(2, page.Total);
        Assert.Equal(messageIds, page.Items.Select(r => r.MessageId).Order().ToList());
        Assert.All(page.Items, r =>
        {
            Assert.Equal("fake", r.Provider);
            Assert.Equal("Martín Sosa", r.UserName);
            Assert.Equal(0m, r.CostUsd);
        });

        var summary = await owner.Http.GetFromJsonAsync<UsageSummaryDto>("/api/v1/usage/summary", Ct);
        Assert.Equal(2, summary?.Questions);
    }
}
