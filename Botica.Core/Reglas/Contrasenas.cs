namespace Botica.Core.Reglas;

public static class Contrasenas
{
    public const int LongitudMinima = 8;

    /// <summary>Devuelve el motivo por el que la contraseña no es válida, o null si cumple la política.</summary>
    public static string? Validar(string? contrasena)
    {
        if (string.IsNullOrWhiteSpace(contrasena) || contrasena.Length < LongitudMinima)
        {
            return $"La contraseña debe tener al menos {LongitudMinima} caracteres.";
        }

        if (!contrasena.Any(char.IsLetter) || !contrasena.Any(char.IsDigit))
        {
            return "La contraseña debe combinar letras y números.";
        }

        return null;
    }
}
