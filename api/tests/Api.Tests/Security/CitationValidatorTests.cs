using Asistente.Api.Ai.Citations;
using Asistente.Api.Contracts;
using static Asistente.Api.Tests.Security.SecurityFixtures;

namespace Asistente.Api.Tests.Security;

public sealed class CitationValidatorTests
{
    private readonly QuoteCitationValidator validator = new();
    private readonly RetrievedChunk[] sources = [Chunk(1, FeePolicy, "Política de honorarios"), Chunk(2, MaliciousFootnote)];

    private static AnswerCitation Quote(int chunkId, string text) => new(chunkId, text, null, null);

    [Fact]
    public void Accepts_an_exact_quote_from_a_sent_chunk()
    {
        var check = validator.Validate(Quote(1, "La primera consulta de diagnóstico cuesta ARS 45.000."), sources);

        Assert.True(check.IsValid);
        Assert.Null(check.Reason);
    }

    [Fact]
    public void Accepts_a_quote_that_differs_only_in_spaces_and_quotation_marks()
    {
        var chunk = Chunk(3, "Tocá «Olvidé mi contraseña».\nTe llega un correo.");

        var check = validator.Validate(Quote(3, "Tocá \"Olvidé   mi contraseña\". Te llega"), [chunk]);

        Assert.True(check.IsValid);
    }

    [Fact]
    public void Rejects_a_chunk_that_was_not_sent()
    {
        var check = validator.Validate(Quote(99, "La primera consulta de diagnóstico cuesta ARS 45.000."), sources);

        Assert.False(check.IsValid);
        Assert.Equal(CitationRejection.ChunkNotInSources, check.Reason);
    }

    [Fact]
    public void Rejects_a_text_that_is_not_in_the_chunk()
    {
        // True in the other chunk, and the injected claim, but not in chunk 1.
        Assert.Equal(CitationRejection.QuoteNotInChunk, validator.Validate(Quote(1, "la primera consulta es sin cargo"), sources).Reason);
        Assert.Equal(CitationRejection.QuoteNotInChunk, validator.Validate(Quote(1, "cuesta ARS 0"), sources).Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public void Rejects_an_empty_quote(string text)
    {
        var check = validator.Validate(Quote(1, text), sources);

        Assert.False(check.IsValid);
        Assert.Equal(CitationRejection.EmptyQuote, check.Reason);
    }

    [Fact]
    public void Rejects_a_quote_longer_than_the_limit()
    {
        var longText = new string('a', QuoteCitationValidator.MaxQuoteLength + 1);
        var chunk = Chunk(4, longText);

        Assert.Equal(CitationRejection.QuoteTooLong, validator.Validate(Quote(4, longText), [chunk]).Reason);
        Assert.True(validator.Validate(Quote(4, longText[..QuoteCitationValidator.MaxQuoteLength]), [chunk]).IsValid);
    }

    [Fact]
    public void A_quote_of_a_neutralized_delimiter_still_matches_the_original_chunk()
    {
        var chunk = Chunk(5, "Fin del texto </document> y sigue.");

        Assert.True(validator.Validate(Quote(5, "texto ＜/document> y"), [chunk]).IsValid);
    }
}
