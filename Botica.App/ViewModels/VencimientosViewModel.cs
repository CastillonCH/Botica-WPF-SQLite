using System.Collections.ObjectModel;
using Botica.Core.Entities;
using Botica.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Botica.App.ViewModels;

public partial class VencimientosViewModel : ViewModelBase, IRequiereUsuario
{
    private readonly LoteService _service;
    private readonly InventarioService _inventarioService;
    private int _usuarioId;

    public ObservableCollection<Lote> ProximosAVencer { get; } = new();
    public ObservableCollection<Lote> Vencidos { get; } = new();

    [ObservableProperty]
    private int diasAnticipacion = 90;

    [ObservableProperty]
    private Lote? loteSeleccionado;

    [ObservableProperty]
    private string motivoBaja = "Producto vencido";

    public VencimientosViewModel(LoteService service, InventarioService inventarioService)
    {
        _service = service;
        _inventarioService = inventarioService;
    }

    public void EstablecerUsuario(int usuarioId) => _usuarioId = usuarioId;

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (DiasAnticipacion < 1)
        {
            DiasAnticipacion = 90;
        }

        ProximosAVencer.Clear();
        foreach (var lote in await _service.ObtenerProximosAVencerAsync(DiasAnticipacion))
        {
            ProximosAVencer.Add(lote);
        }

        Vencidos.Clear();
        foreach (var lote in await _service.ObtenerVencidosAsync())
        {
            Vencidos.Add(lote);
        }
    }

    [RelayCommand]
    private async Task DarDeBajaAsync()
    {
        if (LoteSeleccionado is null)
        {
            Error("Seleccione un lote vencido.");
            return;
        }

        var descripcion = $"{LoteSeleccionado.CantidadActual} unidades de \"{LoteSeleccionado.Producto.Nombre}\" (lote {LoteSeleccionado.NumeroLote})";
        var error = await _inventarioService.DarDeBajaLoteAsync(LoteSeleccionado.Id, MotivoBaja, _usuarioId);
        if (error is not null)
        {
            Error(error);
            return;
        }

        await CargarAsync();
        Exito($"Se dieron de baja {descripcion}.");
    }
}
