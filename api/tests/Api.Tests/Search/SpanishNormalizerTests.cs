using Asistente.Api.Search;

namespace Asistente.Api.Tests.Search;

public class SpanishNormalizerTests
{
    [Fact]
    public void Lowercases_removes_accents_and_stop_words()
    {
        var terms = SpanishNormalizer.Terms("¿Cuánto cuesta la Primera Consulta de diagnóstico?");

        Assert.Equal(["cuest", "primer", "consult", "diagnostic"], terms);
    }

    [Theory]
    [InlineData("clientes", "cliente")]
    [InlineData("meses", "mes")]
    [InlineData("abonos", "abono")]
    [InlineData("veces", "vez")]
    [InlineData("vacaciones", "vacación")]
    [InlineData("Socia", "socio")]
    public void Plural_and_singular_meet_on_the_same_term(string plural, string singular)
    {
        Assert.Equal(SpanishNormalizer.Terms(singular), SpanishNormalizer.Terms(plural));
    }

    [Fact]
    public void Thousand_separators_are_dropped_and_numbers_are_not_folded()
    {
        Assert.Equal(["ars", "45000", "dia", "10"], SpanishNormalizer.Terms("ARS 45.000 el día 10"));
    }

    [Fact]
    public void Enye_and_compatibility_forms_fold_to_plain_letters()
    {
        Assert.Equal(SpanishNormalizer.Terms("ano"), SpanishNormalizer.Terms("AÑO"));
        Assert.Equal(SpanishNormalizer.Terms("factura"), SpanishNormalizer.Terms("ｆａｃｔｕｒａ"));
    }

    [Fact]
    public void Is_deterministic_and_counts_frequencies()
    {
        const string text = "El recargo por mora: recargos del 3 % por mes de mora.";

        var first = SpanishNormalizer.TermFrequencies(text);
        var second = SpanishNormalizer.TermFrequencies(text);

        Assert.Equal(first, second);
        Assert.Equal(2, first["recarg"]);
        Assert.Equal(2, first["mor"]);
        Assert.False(first.ContainsKey("por"));
    }

    [Fact]
    public void Empty_or_only_stop_words_gives_no_terms()
    {
        Assert.Empty(SpanishNormalizer.Terms(null));
        Assert.Empty(SpanishNormalizer.Terms("   "));
        Assert.Empty(SpanishNormalizer.Terms("¿Y de qué es lo que hay?"));
    }

    [Fact]
    public void Long_tokens_are_cut_to_the_column_size()
    {
        var term = Assert.Single(SpanishNormalizer.Terms(new string('x', 150)));

        Assert.Equal(SpanishNormalizer.MaxTermLength, term.Length);
    }
}
