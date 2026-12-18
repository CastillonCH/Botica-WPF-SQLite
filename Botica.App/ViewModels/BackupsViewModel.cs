using System.Collections.ObjectModel;
using System.IO;
using Botica.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Botica.App.ViewModels;

public partial class BackupsViewModel : ViewModelBase
{
    private readonly BackupService _service;

    public ObservableCollection<RespaldoItem> Respaldos { get; } = new();

    [ObservableProperty]
    private RespaldoItem? respaldoSeleccionado;

    public string Carpeta => BackupService.ObtenerCarpetaRespaldos();

    public BackupsViewModel(BackupService service)
    {
        _service = service;
    }

    [RelayCommand]
    private void Cargar()
    {
        Respaldos.Clear();
        foreach (var ruta in _service.ObtenerRespaldosDisponibles())
        {
            var info = new FileInfo(ruta);
            Respaldos.Add(new RespaldoItem(ruta, info.Name, info.LastWriteTime, info.Length / 1024d));
        }
    }

    [RelayCommand]
    private async Task CrearRespaldoAsync()
    {
        var ruta = await _service.CrearRespaldoAsync();
        Cargar();
        Exito($"Respaldo creado: {Path.GetFileName(ruta)}");
    }

    /// <summary>Copia el respaldo seleccionado a una USB u otra carpeta.</summary>
    public void CopiarA(string carpeta)
    {
        if (RespaldoSeleccionado is null)
        {
            Error("Seleccione un respaldo de la lista.");
            return;
        }

        try
        {
            BackupService.CopiarA(RespaldoSeleccionado.Ruta, carpeta);
            Exito($"Copiado a {carpeta}.");
        }
        catch (IOException ex)
        {
            Error($"No se pudo copiar: {ex.Message}");
        }
        catch (UnauthorizedAccessException)
        {
            Error("No hay permiso para escribir en esa carpeta.");
        }
    }

    /// <summary>Restaura y devuelve true si hay que reiniciar el sistema.</summary>
    public async Task<bool> RestaurarAsync(string ruta)
    {
        var error = await _service.RestaurarRespaldoAsync(ruta);
        if (error is not null)
        {
            Error(error);
            return false;
        }

        return true;
    }
}

public record RespaldoItem(string Ruta, string Nombre, DateTime Fecha, double TamanoKb)
{
    public string Tipo => Nombre.StartsWith("botica_auto_") ? "Automático"
        : Nombre.StartsWith("botica_antes_") ? "Antes de restaurar" : "Manual";
}
