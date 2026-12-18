using Botica.App.Servicios;
using Botica.Core.Entities;
using Botica.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Botica.App.ViewModels;

public partial class ConfiguracionViewModel : ViewModelBase
{
    private readonly ConfiguracionService _service;
    private readonly TicketService _ticketService;

    [ObservableProperty]
    private ConfiguracionSistema configuracion = new();

    public List<string> Impresoras { get; } = TicketService.Impresoras();
    public int[] AnchosTicket { get; } = [80, 58];
    public string Version => $"Versión del sistema: {App.Version} · Datos en {Core.Data.BoticaDbPath.CarpetaDatos}";

    public ConfiguracionViewModel(ConfiguracionService service, TicketService ticketService)
    {
        _service = service;
        _ticketService = ticketService;
    }

    [RelayCommand]
    private async Task CargarAsync()
    {
        Configuracion = await _service.ObtenerAsync();
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        var error = await _service.GuardarAsync(Configuracion);
        if (error is not null)
        {
            Error(error);
            return;
        }

        OnPropertyChanged(nameof(Configuracion));
        Exito("Configuración guardada.");
    }

    [RelayCommand]
    private async Task ProbarImpresionAsync()
    {
        var error = await _service.GuardarAsync(Configuracion);
        if (error is not null)
        {
            Error(error);
            return;
        }

        var prueba = new Venta
        {
            Serie = Configuracion.SerieTicket,
            Numero = 0,
            FechaHora = DateTime.Now,
            Total = 10,
            Igv = Math.Round(10 - 10 / (1 + Configuracion.TasaIgv), 2),
            MontoRecibido = 10,
            Detalles = { new DetalleVenta { Cantidad = 1, PrecioUnitario = 10, Subtotal = 10, Producto = new Producto { Nombre = "PRUEBA DE IMPRESIÓN" } } }
        };
        prueba.Subtotal = prueba.Total - prueba.Igv;

        try
        {
            if (await _ticketService.ImprimirAsync(await _ticketService.ConstruirAsync(prueba)))
            {
                Exito("Ticket de prueba enviado a la impresora.");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Printing.PrintSystemException)
        {
            Error($"No se pudo imprimir: {ex.Message}");
        }
    }
}
