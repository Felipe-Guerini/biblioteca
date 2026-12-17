using System.Globalization;
using System.Text;

namespace Biblioteca.Api.Common;

/// <summary>Deixa o texto fácil de comparar: minúsculo, sem acento e sem espaços sobrando.</summary>
public static class TextNormalizer
{
    private static string Decompose(string s)
    {
        // Texto com código inválido não separa; a busca usa como veio.
        try { return s.Normalize(NormalizationForm.FormD); }
        catch (ArgumentException) { return s; }
    }

    public static string Normalize(string s)
    {
        // FormD separa a letra do acento; depois o acento é descartado.
        var result = new StringBuilder(s.Length);
        foreach (var c in Decompose(s))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(c));
        }

        return string.Join(' ', result.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
