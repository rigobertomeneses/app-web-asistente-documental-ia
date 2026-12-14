using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace Asistente.Api.Search;

/// <summary>
/// Turns Spanish text into index terms, the same way for documents and for questions (ADR 0001):
/// lower case, accents and compatibility forms removed (<c>ñ</c> becomes <c>n</c>), split on anything that is not a
/// letter or digit, Spanish stop words dropped, and a simple suffix folding so singular and plural meet
/// (<c>clientes</c>, <c>cliente</c> → <c>client</c>; <c>meses</c>, <c>mes</c> → <c>mes</c>; <c>veces</c> → <c>vez</c>).
/// Dots between digits are thousand separators and are dropped (<c>45.000</c> → <c>45000</c>).
/// Deterministic: no culture, no dictionary, no randomness.
/// </summary>
public static class SpanishNormalizer
{
    /// <summary>Same as the <c>terms.value</c> column.</summary>
    public const int MaxTermLength = 100;

    // Written without accents: the check runs after accents are removed and before suffix folding.
    private static readonly FrozenSet<string> StopWords = new[]
    {
        "a", "al", "algo", "algun", "alguna", "algunas", "alguno", "algunos", "ante", "antes", "aqui", "asi", "aun",
        "cada", "como", "con", "contra", "cual", "cuales", "cuando", "cuanta", "cuantas", "cuanto", "cuantos",
        "de", "del", "desde", "donde", "durante", "e", "el", "ella", "ellas", "ello", "ellos", "en", "entre", "era",
        "eran", "es", "esa", "esas", "ese", "eso", "esos", "esta", "estan", "estar", "estas", "este", "esto", "estos",
        "fue", "fueron", "ha", "han", "hasta", "hay", "he", "la", "las", "le", "les", "lo", "los", "mas", "me", "mi",
        "mis", "muy", "ni", "no", "nos", "o", "os", "otra", "otras", "otro", "otros", "para", "pero", "por",
        "porque", "que", "quien", "quienes", "se", "sea", "segun", "ser", "si", "sin", "sobre", "son", "su", "sus",
        "tambien", "te", "tu", "tus", "u", "un", "una", "unas", "uno", "unos", "usted", "ustedes", "y", "ya", "yo",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Index terms in text order, repeated as often as they appear.</summary>
    public static IReadOnlyList<string> Terms(string? text)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        foreach (var token in Tokenize(Fold(text)))
        {
            var isNumber = char.IsAsciiDigit(token[0]);
            if ((token.Length < 2 && !isNumber) || StopWords.Contains(token))
            {
                continue;
            }
            var term = token.Any(char.IsAsciiDigit) ? token : FoldSuffix(token);
            result.Add(term.Length > MaxTermLength ? term[..MaxTermLength] : term);
        }
        return result;
    }

    /// <summary>Term → how many times it appears in the text.</summary>
    public static Dictionary<string, int> TermFrequencies(string? text)
    {
        var frequencies = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var term in Terms(text))
        {
            frequencies[term] = frequencies.GetValueOrDefault(term) + 1;
        }
        return frequencies;
    }

    /// <summary>Plural folding: <c>-ces</c> → <c>-z</c>; otherwise drop a final <c>s</c>, then a final <c>a/e/o</c>.</summary>
    internal static string FoldSuffix(string word)
    {
        if (word.Length > 4 && word.EndsWith("ces", StringComparison.Ordinal))
        {
            return string.Concat(word.AsSpan(0, word.Length - 3), "z");
        }
        if (word.Length > 3 && word[^1] == 's')
        {
            word = word[..^1];
        }
        if (word.Length > 3 && word[^1] is 'a' or 'e' or 'o')
        {
            word = word[..^1];
        }
        return word;
    }

    /// <summary>Lower case without accents or compatibility forms (full-width letters, ligatures).</summary>
    internal static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormKD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            switch (c)
            {
                case 'ß':
                    sb.Append("ss");
                    break;
                case 'æ' or 'Æ':
                    sb.Append("ae");
                    break;
                case 'œ' or 'Œ':
                    sb.Append("oe");
                    break;
                default:
                    sb.Append(char.ToLowerInvariant(c));
                    break;
            }
        }
        return sb.ToString();
    }

    private static IEnumerable<string> Tokenize(string folded)
    {
        var current = new StringBuilder();
        for (var i = 0; i < folded.Length; i++)
        {
            var c = folded[i];
            if (char.IsLetterOrDigit(c))
            {
                current.Append(c);
                continue;
            }
            var thousandSeparator = c == '.' && current.Length > 0 && char.IsAsciiDigit(current[^1])
                && i + 1 < folded.Length && char.IsAsciiDigit(folded[i + 1]);
            if (thousandSeparator)
            {
                continue;
            }
            if (current.Length > 0)
            {
                yield return current.ToString();
                current.Clear();
            }
        }
        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }
}
