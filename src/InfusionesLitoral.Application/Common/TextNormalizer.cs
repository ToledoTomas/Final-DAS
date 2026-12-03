using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace InfusionesLitoral.Application.Common;

/// <summary>
/// Utilidad de normalización de texto para comparaciones insensibles a mayúsculas, tildes y espacios múltiples.
/// </summary>
public static partial class TextNormalizer
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpacesRegex();

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var trimmed = MultipleSpacesRegex().Replace(value.Trim(), " ");
        var decomposed = trimmed.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(ch);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
