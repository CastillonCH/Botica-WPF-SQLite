using Botica.Core.Data;
using Microsoft.Data.Sqlite;

namespace Botica.Core.Services;

public class BackupService
{
    private const string PrefijoAutomatico = "botica_auto_";
    private const int AutomaticosConservados = 15;

    public static string ObtenerCarpetaRespaldos()
    {
        var carpeta = Path.Combine(BoticaDbPath.CarpetaDatos, "Backups");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    public Task<string> CrearRespaldoAsync() => CrearAsync($"botica_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db");

    /// <summary>Un respaldo por día al abrir el sistema; conserva los últimos 15.</summary>
    public async Task RespaldoAutomaticoSiCorrespondeAsync()
    {
        var carpeta = ObtenerCarpetaRespaldos();
        var hoy = $"{PrefijoAutomatico}{DateTime.Now:yyyyMMdd}";
        if (Directory.GetFiles(carpeta, hoy + "*.db").Length > 0)
        {
            return;
        }

        await CrearAsync($"{hoy}_{DateTime.Now:HHmmss}.db");

        foreach (var viejo in Directory.GetFiles(carpeta, PrefijoAutomatico + "*.db")
                     .OrderByDescending(f => f).Skip(AutomaticosConservados))
        {
            File.Delete(viejo);
        }
    }

    private static Task<string> CrearAsync(string nombreArchivo)
    {
        var rutaDestino = Path.Combine(ObtenerCarpetaRespaldos(), nombreArchivo);
        return Task.Run(() =>
        {
            using (var origen = new SqliteConnection(BoticaDbPath.GetDefaultConnectionString()))
            using (var destino = new SqliteConnection($"Data Source={rutaDestino};Pooling=False"))
            {
                origen.Open();
                destino.Open();
                origen.BackupDatabase(destino);
            }

            return rutaDestino;
        });
    }

    public List<string> ObtenerRespaldosDisponibles()
    {
        return Directory.GetFiles(ObtenerCarpetaRespaldos(), "*.db")
            .OrderByDescending(File.GetLastWriteTime)
            .ToList();
    }

    /// <summary>
    /// Reemplaza los datos actuales por los del respaldo. Antes valida el archivo y guarda una copia
    /// de seguridad. Después hay que reiniciar el sistema.
    /// </summary>
    public async Task<string?> RestaurarRespaldoAsync(string rutaRespaldo)
    {
        if (!File.Exists(rutaRespaldo))
        {
            return "El archivo de respaldo no existe.";
        }

        if (!EsRespaldoValido(rutaRespaldo))
        {
            return "El archivo no es un respaldo válido de este sistema.";
        }

        await CrearAsync($"botica_antes_de_restaurar_{DateTime.Now:yyyyMMdd_HHmmss}.db");

        await Task.Run(() =>
        {
            SqliteConnection.ClearAllPools();
            using var origen = new SqliteConnection($"Data Source={rutaRespaldo};Mode=ReadOnly;Pooling=False");
            using var destino = new SqliteConnection($"{BoticaDbPath.GetDefaultConnectionString()};Pooling=False");
            origen.Open();
            destino.Open();
            origen.BackupDatabase(destino);
        });
        SqliteConnection.ClearAllPools();

        return null;
    }

    private static bool EsRespaldoValido(string ruta)
    {
        try
        {
            using var conexion = new SqliteConnection($"Data Source={ruta};Mode=ReadOnly;Pooling=False");
            conexion.Open();
            using var comando = conexion.CreateCommand();
            comando.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Productos','Ventas','Usuarios')";
            return Convert.ToInt32(comando.ExecuteScalar()) == 3;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public static void CopiarA(string rutaRespaldo, string carpetaDestino)
    {
        File.Copy(rutaRespaldo, Path.Combine(carpetaDestino, Path.GetFileName(rutaRespaldo)), overwrite: true);
    }
}
