namespace Botica.Core.Data;

public static class BoticaDbPath
{
    private static string? _carpetaDatos;

    /// <summary>Carpeta con la base de datos, respaldos y registro de errores.</summary>
    public static string CarpetaDatos
    {
        get
        {
            var carpeta = _carpetaDatos ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Botica");
            Directory.CreateDirectory(carpeta);
            return carpeta;
        }
        set => _carpetaDatos = value;
    }

    public static string GetDefaultDbPath() => Path.Combine(CarpetaDatos, "botica.db");

    public static string GetDefaultConnectionString() => $"Data Source={GetDefaultDbPath()}";
}
