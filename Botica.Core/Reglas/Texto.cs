using System.Globalization;
using System.Text;

namespace Botica.Core.Reglas;

public static class Texto
{
    /// <summary>Minúsculas y sin tildes, para comparar búsquedas.</summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var c in texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Cada palabra del filtro debe aparecer en alguno de los campos.</summary>
    public static bool Coincide(string? filtro, params string?[] campos)
    {
        var palabras = Normalizar(filtro).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (palabras.Length == 0)
        {
            return true;
        }

        var contenido = string.Join(' ', campos.Select(Normalizar));
        return palabras.All(contenido.Contains);
    }
}
