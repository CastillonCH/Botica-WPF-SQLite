using System.Collections.ObjectModel;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Botica.App.ViewModels;

public partial class CajaViewModel : ViewModelBase, IRequiereUsuario
{
    private readonly CajaService _service;
    private int _usuarioId;

    public ObservableCollection<MovimientoCaja> Movimientos { get; } = new();

    [ObservableProperty]
    private Caja? cajaActual;

    [ObservableProperty]
    private decimal montoAperturaNuevo;

    [ObservableProperty]
    private string conceptoMovimiento = string.Empty;

    [ObservableProperty]
    private decimal montoMovimiento;

    [ObservableProperty]
    private decimal montoDeclaradoCierre;

    [ObservableProperty]
    private decimal? montoSistemaCalculado;

    public bool HayCajaAbierta => CajaActual is not null;

    /// <summary>Contado menos lo que el sistema espera (positivo = sobra).</summary>
    public decimal? Diferencia => MontoSistemaCalculado is null ? null : MontoDeclaradoCierre - MontoSistemaCalculado;

    partial void OnMontoDeclaradoCierreChanged(decimal value) => OnPropertyChanged(nameof(Diferencia));
    public bool NoHayCajaAbierta => CajaActual is null;

    public CajaViewModel(CajaService service)
    {
        _service = service;
    }

    public void EstablecerUsuario(int usuarioId) => _usuarioId = usuarioId;

    partial void OnCajaActualChanged(Caja? value)
    {
        OnPropertyChanged(nameof(HayCajaAbierta));
        OnPropertyChanged(nameof(NoHayCajaAbierta));
    }

    [RelayCommand]
    private async Task CargarAsync()
    {
        CajaActual = await _service.ObtenerCajaAbiertaAsync();
        Mensaje = string.Empty;

        if (CajaActual is not null)
        {
            await CargarMovimientosAsync();
        }
    }

    private async Task CargarMovimientosAsync()
    {
        Movimientos.Clear();
        foreach (var movimiento in await _service.ObtenerMovimientosAsync(CajaActual!.Id))
        {
            Movimientos.Add(movimiento);
        }
    }

    [RelayCommand]
    private async Task AbrirCajaAsync()
    {
        if (MontoAperturaNuevo < 0)
        {
            Error("El monto de apertura no puede ser negativo.");
            return;
        }

        try
        {
            CajaActual = await _service.AbrirCajaAsync(_usuarioId, MontoAperturaNuevo);
        }
        catch (InvalidOperationException ex)
        {
            Error(ex.Message);
            await CargarAsync();
            return;
        }

        Exito($"Caja abierta con S/ {MontoAperturaNuevo:N2}.");
        MontoAperturaNuevo = 0;
        await CargarMovimientosAsync();
    }

    [RelayCommand]
    private async Task RegistrarIngresoAsync() => await RegistrarMovimientoAsync(TipoMovimientoCaja.Ingreso);

    [RelayCommand]
    private async Task RegistrarEgresoAsync() => await RegistrarMovimientoAsync(TipoMovimientoCaja.Egreso);

    private async Task RegistrarMovimientoAsync(TipoMovimientoCaja tipo)
    {
        if (CajaActual is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(ConceptoMovimiento) || MontoMovimiento <= 0)
        {
            Error("Ingrese un concepto y un monto válido.");
            return;
        }

        try
        {
            await _service.RegistrarMovimientoAsync(CajaActual.Id, tipo, ConceptoMovimiento, MontoMovimiento, _usuarioId);
        }
        catch (InvalidOperationException ex)
        {
            Error(ex.Message);
            return;
        }

        Exito($"{(tipo == TipoMovimientoCaja.Ingreso ? "Ingreso" : "Egreso")} de S/ {MontoMovimiento:N2} registrado.");
        ConceptoMovimiento = string.Empty;
        MontoMovimiento = 0;
        MontoSistemaCalculado = null;
        await CargarMovimientosAsync();
    }

    [RelayCommand]
    private async Task CalcularCierreAsync()
    {
        if (CajaActual is null)
        {
            return;
        }

        MontoSistemaCalculado = await _service.CalcularMontoSistemaAsync(CajaActual.Id);
        OnPropertyChanged(nameof(Diferencia));
    }

    [RelayCommand]
    private async Task CerrarCajaAsync()
    {
        if (CajaActual is null)
        {
            return;
        }

        if (MontoSistemaCalculado is null)
        {
            Error("Primero pulse \"Calcular efectivo esperado\" y cuente el dinero.");
            return;
        }

        Caja cerrada;
        try
        {
            cerrada = await _service.CerrarCajaAsync(CajaActual.Id, _usuarioId, MontoDeclaradoCierre);
        }
        catch (InvalidOperationException ex)
        {
            Error(ex.Message);
            return;
        }

        MontoDeclaradoCierre = 0;
        MontoSistemaCalculado = null;
        await CargarAsync();

        var diferencia = (cerrada.MontoCierreDeclarado ?? 0) - (cerrada.MontoCierreSistema ?? 0);
        var detalle = diferencia switch
        {
            0 => "cuadre exacto",
            > 0 => $"sobrante de S/ {diferencia:N2}",
            _ => $"faltante de S/ {-diferencia:N2}"
        };
        Exito($"Caja cerrada. Sistema S/ {cerrada.MontoCierreSistema:N2}, contado S/ {cerrada.MontoCierreDeclarado:N2}: {detalle}.");
    }
}
