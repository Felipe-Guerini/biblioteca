using System.Globalization;
using System.Text;

namespace Biblioteca.Api.Common;

/// <summary>Deixa o texto fácil de comparar: minúsculo, sem acento e sem espaços sobrando.</summary>
public static class TextNormalizer
{
    public static string Normalize(string s)
    {
        // FormD separa a letra do acento; depois o acento é descartado.
        var result = new StringBuilder(s.Length);
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(c));
        }

        return string.Join(' ', result.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
