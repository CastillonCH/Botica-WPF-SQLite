using System.IO;
using Botica.Core.Services;
using CommunityToolkit.Mvvm.Input;

namespace Botica.App.ViewModels;

public partial class ImportacionViewModel : ViewModelBase
{
    private readonly ImportService _service;

    public ImportacionViewModel(ImportService service)
    {
        _service = service;
    }

    [RelayCommand]
    private Task ImportarCategoriasAsync(string ruta) => ImportarAsync(() => _service.ImportarCategoriasAsync(ruta), "categorías");

    [RelayCommand]
    private Task ImportarLaboratoriosAsync(string ruta) => ImportarAsync(() => _service.ImportarLaboratoriosAsync(ruta), "laboratorios");

    [RelayCommand]
    private Task ImportarProveedoresAsync(string ruta) => ImportarAsync(() => _service.ImportarProveedoresAsync(ruta), "proveedores");

    [RelayCommand]
    private Task ImportarProductosAsync(string ruta) => ImportarAsync(() => _service.ImportarProductosAsync(ruta), "productos");

    private async Task ImportarAsync(Func<Task<int>> importar, string que)
    {
        try
        {
            var cantidad = await importar();
            Exito($"{cantidad} {que} importados. Las filas repetidas o con datos inválidos se omitieron.");
        }
        catch (IOException)
        {
            Error("No se pudo leer el archivo. Ciérrelo en Excel e intente de nuevo.");
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException)
        {
            Error($"El archivo no tiene el formato esperado: {ex.Message}");
        }
    }
}
