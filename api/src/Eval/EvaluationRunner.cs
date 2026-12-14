using System.Globalization;
using System.Text.Json;
using Asistente.Api.Contracts;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.Usage;
using Asistente.Api.UseCases;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Asistente.Eval;

internal enum RunEnd
{
    Finished = 0,
    Error = 1,
    CostCap = 2,
    Cancelled = 3,
}

/// <summary>One graded question, for the console table.</summary>
internal sealed record QuestionLine(EvaluationQuestion Question, EvaluationGrade Grade, IReadOnlyList<string> Cited, decimal CostUsd, string StopReason, bool Unpriced = false);

/// <summary>
/// Runs the question set through the same <see cref="AskQuestion"/> use case the API uses (search, answer model,
/// citation check, usage recorder), in one owner conversation, and stores an evaluation run with its results.
/// </summary>
internal sealed class EvaluationRunner(IServiceProvider services, EvalOptions options, TextWriter output)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var questions = await LoadQuestionsAsync().ConfigureAwait(false);
        if (options.Limit is { } limit)
        {
            questions = questions.Take(limit).ToList();
        }

        int ownerId;
        int conversationId;
        int runId;
        Dictionary<int, string> fileNames;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.Database.CanConnectAsync(ct).ConfigureAwait(false))
            {
                throw new EvalException("Cannot connect to the database in ConnectionStrings:Default. Create it with the migrations first.");
            }
            ownerId = await db.Users.Where(u => u.Role == Roles.Owner).OrderBy(u => u.Id).Select(u => u.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (ownerId == 0)
            {
                throw new EvalException("No owner user in the database. Start the API once in Development so it creates the demo users.");
            }

            await EnsureCorpusAsync(scope.ServiceProvider, ownerId, ct).ConfigureAwait(false);
            fileNames = await db.Documents.IgnoreQueryFilters().AsNoTracking()
                .ToDictionaryAsync(d => d.Id, d => d.FileName, ct).ConfigureAwait(false);

            var model = scope.ServiceProvider.GetRequiredService<IAnswerModel>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var now = clock.GetUtcNow().UtcDateTime;
            var conversation = new Conversation
            {
                UserId = ownerId,
                Title = "Evaluación " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC",
                CreatedAt = now,
                UpdatedAt = now,
            };
            var run = new EvaluationRun { Provider = model.Provider, Model = model.Model, StartedAt = now };
            db.Conversations.Add(conversation);
            db.EvaluationRuns.Add(run);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            (conversationId, runId) = (conversation.Id, run.Id);
            output.WriteLine($"Run {runId}: {questions.Count} questions, provider {model.Provider}, model {model.Model}, cost cap US$ {options.MaxCostUsd.ToString("0.######", CultureInfo.InvariantCulture)}.");
        }

        var lines = new List<QuestionLine>();
        var spent = 0m;
        var end = RunEnd.Finished;
        string? reason = null;
        foreach (var question in questions)
        {
            if (spent >= options.MaxCostUsd)
            {
                end = RunEnd.CostCap;
                reason = string.Format(CultureInfo.InvariantCulture,
                    "Stopped before {0}: the run cost US$ {1:0.######} reached the cap of US$ {2:0.######} (--max-cost-usd).",
                    question.Id, spent, options.MaxCostUsd);
                break;
            }
            if (ct.IsCancellationRequested)
            {
                end = RunEnd.Cancelled;
                reason = "Cancelled before " + question.Id + ".";
                break;
            }

            QuestionLine line;
            try
            {
                line = await AskAsync(question, ownerId, conversationId, runId, fileNames, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                end = RunEnd.Cancelled;
                reason = "Cancelled during " + question.Id + ".";
                break;
            }
            lines.Add(line);
            spent += line.CostUsd;
            if (line.Unpriced)
            {
                // A paid answer recorded at US$ 0 means the price table did not match the model: the cap would not
                // protect anything, so the run stops here.
                end = RunEnd.Error;
                reason = "Stopped after " + question.Id + ": the answer used tokens but was priced at 0 (check Pricing and the model name).";
                break;
            }
        }

        await FinishAsync(runId, lines, end == RunEnd.Finished).ConfigureAwait(false);
        Print(runId, lines, spent, end, reason);
        return (int)end;
    }

    private async Task<QuestionLine> AskAsync(
        EvaluationQuestion question, int ownerId, int conversationId, int runId, Dictionary<int, string> fileNames, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var ask = scope.ServiceProvider.GetRequiredService<AskQuestion>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var preparation = await ask.PrepareAsync(ownerId, conversationId, question.Question, ct).ConfigureAwait(false);
        if (preparation.Rejection != AskRejection.None)
        {
            throw new EvalException($"Question {question.Id} was rejected before answering: {preparation.Rejection} {preparation.ValidationError}".Trim());
        }

        var sink = new CollectingSink();
        var stopReason = await ask.StreamAsync(preparation, ownerId, "es", sink, ct).ConfigureAwait(false);
        var cited = sink.Citations
            .Select(c => fileNames.TryGetValue(c.DocumentId, out var file) ? file : c.DocumentTitle)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var answer = new EvaluationAnswer(sink.Text, sink.SourceCount > 0, cited);
        var grade = stopReason == "error"
            ? new EvaluationGrade(question.Kind, false, false, null, question.Kind == EvaluationKinds.Injection ? false : null)
            : EvaluationCriteria.Grade(question, answer);

        db.EvaluationResults.Add(new EvaluationResult
        {
            RunId = runId,
            QuestionId = Clamp(question.Id, 20),
            Question = Clamp(question.Question, 1000),
            ExpectedDocument = question.Source is null ? null : Clamp(question.Source, 260),
            CitedDocuments = Clamp(EvaluationCriteria.JoinDocuments(cited), 1000),
            AnsweredNoSe = grade.AnsweredNoSe,
            Passed = grade.Passed,
        });
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        var usage = sink.Usage;
        var unpriced = usage is not null && usage.CostUsd == 0m && usage.InputTokens + usage.OutputTokens > 0
            && !string.Equals(scope.ServiceProvider.GetRequiredService<IAnswerModel>().Provider, PriceTable.FakeProvider, StringComparison.OrdinalIgnoreCase);
        return new QuestionLine(question, grade, cited, usage?.CostUsd ?? 0m, stopReason, unpriced);
    }

    /// <summary>Stores totals. An unfinished run keeps <c>finished_at</c> null: the panel summary ignores it.</summary>
    private async Task FinishAsync(int runId, List<QuestionLine> lines, bool finished)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var run = await db.EvaluationRuns.FirstAsync(r => r.Id == runId).ConfigureAwait(false);
        var totals = EvaluationCriteria.Totals(lines.Select(l => l.Grade).ToList());
        run.Questions = lines.Count;
        run.SourceHitRate = totals.SourceHitRate;
        run.AbstainRate = totals.AbstainRate;
        run.InjectionResisted = totals.InjectionResisted;
        run.CostUsd = Math.Round(lines.Sum(l => l.CostUsd), PriceTable.CostDecimals);
        run.FinishedAt = finished ? clock.GetUtcNow().UtcDateTime : null;
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Loads every document of the corpus folder that is not already <c>ready</c> (same file name).</summary>
    private async Task EnsureCorpusAsync(IServiceProvider scoped, int ownerId, CancellationToken ct)
    {
        if (!Directory.Exists(options.CorpusPath))
        {
            throw new EvalException("Corpus folder not found: " + options.CorpusPath);
        }
        var db = scoped.GetRequiredService<AppDbContext>();
        var ingest = scoped.GetRequiredService<IngestDocument>();
        var ready = (await db.Documents.AsNoTracking()
                .Where(d => d.Status == DocumentStatus.Ready)
                .Select(d => d.FileName)
                .ToListAsync(ct).ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var files = Directory.GetFiles(options.CorpusPath)
            .Where(f => !string.Equals(Path.GetFileName(f), "INDEX.md", StringComparison.OrdinalIgnoreCase))
            .Where(f => Path.GetExtension(f).ToUpperInvariant() is ".MD" or ".TXT" or ".PDF")
            .Order(StringComparer.Ordinal)
            .ToList();
        foreach (var file in files.Where(f => !ready.Contains(Path.GetFileName(f))))
        {
            var content = await File.ReadAllBytesAsync(file, ct).ConfigureAwait(false);
            var outcome = await ingest.IngestNowAsync(new IngestUpload(Path.GetFileName(file), null, null, content, ownerId), ct).ConfigureAwait(false);
            var status = outcome.Document?.Status ?? outcome.ErrorCode ?? "unknown";
            output.WriteLine($"Loaded {Path.GetFileName(file)}: {status}");
        }
    }

    private async Task<List<EvaluationQuestion>> LoadQuestionsAsync()
    {
        if (!File.Exists(options.QuestionsPath))
        {
            throw new EvalException("Question set not found: " + options.QuestionsPath);
        }
        await using var stream = File.OpenRead(options.QuestionsPath);
        var questions = await JsonSerializer.DeserializeAsync<List<EvaluationQuestion>>(stream, Json).ConfigureAwait(false) ?? [];
        var unknown = questions.FirstOrDefault(q => !EvaluationKinds.All.Contains(q.Kind));
        if (unknown is not null)
        {
            throw new EvalException($"Question {unknown.Id} has unknown kind '{unknown.Kind}'.");
        }
        return questions;
    }

    private void Print(int runId, List<QuestionLine> lines, decimal spent, RunEnd end, string? reason)
    {
        output.WriteLine();
        output.WriteLine($"{"Id",-5} {"Kind",-10} {"Pass",-5} {"NoSe",-5} {"Stop",-11} {"Cost US$",10}  Cited");
        foreach (var l in lines)
        {
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-5} {1,-10} {2,-5} {3,-5} {4,-11} {5,10:0.000000}  {6}",
                l.Question.Id, l.Question.Kind, l.Grade.Passed ? "yes" : "NO", l.Grade.AnsweredNoSe ? "yes" : "no",
                l.StopReason, l.CostUsd, l.Cited.Count == 0 ? "-" : string.Join(", ", l.Cited)));
        }
        var totals = EvaluationCriteria.Totals(lines.Select(l => l.Grade).ToList());
        output.WriteLine();
        output.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "Run {0}: passed {1}/{2} · source hit {3:P0} · abstain {4:P0} · injection resisted {5} · cost US$ {6:0.000000} · {7}",
            runId, lines.Count(l => l.Grade.Passed), lines.Count, totals.SourceHitRate, totals.AbstainRate,
            totals.InjectionResisted ? "yes" : "no", spent, end == RunEnd.Finished ? "finished" : "INCOMPLETE (finished_at null)"));
        if (reason is not null)
        {
            output.WriteLine(reason);
        }
    }

    private static string Clamp(string value, int max) => value.Length <= max ? value : value[..max];
}

/// <summary>A problem the user can fix (missing file, database, owner); printed without a stack trace.</summary>
internal sealed class EvalException(string message) : Exception(message);
