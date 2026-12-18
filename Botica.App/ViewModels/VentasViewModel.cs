using System.Collections.ObjectModel;
using System.ComponentModel;
using Botica.App.Servicios;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Botica.App.ViewModels;

public partial class VentasViewModel : ViewModelBase, IRequiereUsuario
{
    private readonly ProductoService _productoService;
    private readonly VentaService _ventaService;
    private readonly CajaService _cajaService;
    private readonly ConfiguracionService _configuracionService;
    private readonly TicketService _ticketService;
    private int _usuarioId;
    private Caja? _cajaActual;
    private decimal _tasaIgv = 0.18m;

    public ObservableCollection<Producto> ResultadosBusqueda { get; } = new();
    public ObservableCollection<ItemCarritoVenta> Carrito { get; } = new();
    public ObservableCollection<Venta> HistorialCajaActual { get; } = new();

    [ObservableProperty]
    private string textoBusqueda = string.Empty;

    [ObservableProperty]
    private Producto? productoSeleccionadoBusqueda;

    [ObservableProperty]
    private ItemCarritoVenta? itemSeleccionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsEfectivo))]
    private MetodoPago metodoPago = MetodoPago.Efectivo;

    [ObservableProperty]
    private decimal montoRecibido;

    [ObservableProperty]
    private bool hayCajaAbierta;

    [ObservableProperty]
    private Venta? ventaSeleccionadaHistorial;

    [ObservableProperty]
    private string motivoAnulacion = string.Empty;

    [ObservableProperty]
    private bool imprimirTicket = true;

    public IEnumerable<MetodoPago> MetodosPago => Enum.GetValues<MetodoPago>();

    public bool EsEfectivo => MetodoPago == MetodoPago.Efectivo;
    public decimal Total => Carrito.Sum(i => i.Subtotal);
    public decimal Igv => Math.Round(Total - Total / (1 + _tasaIgv), 2);
    public decimal SubtotalSinIgv => Total - Igv;
    public decimal Vuelto => Math.Max(MontoRecibido - Total, 0);
    public int Unidades => Carrito.Sum(i => i.Cantidad);
    public bool HayReceta => Carrito.Any(i => i.RequiereReceta);
    public decimal TotalVendidoCaja => HistorialCajaActual.Where(v => v.Estado == EstadoVenta.Emitida).Sum(v => v.Total);
    public string EtiquetaIgv => $"IGV ({_tasaIgv:P0})";

    public VentasViewModel(ProductoService productoService, VentaService ventaService, CajaService cajaService,
        ConfiguracionService configuracionService, TicketService ticketService)
    {
        _productoService = productoService;
        _ventaService = ventaService;
        _cajaService = cajaService;
        _configuracionService = configuracionService;
        _ticketService = ticketService;
    }

    public void EstablecerUsuario(int usuarioId) => _usuarioId = usuarioId;

    [RelayCommand]
    private async Task CargarAsync()
    {
        _tasaIgv = (await _configuracionService.ObtenerAsync()).TasaIgv;
        NotificarTotales();

        _cajaActual = await _cajaService.ObtenerCajaAbiertaAsync();
        HayCajaAbierta = _cajaActual is not null;
        if (!HayCajaAbierta)
        {
            Error("La caja está cerrada. Ábrala en el módulo Caja (F3) para poder vender.");
        }

        await CargarHistorialAsync();
    }

    private async Task CargarHistorialAsync()
    {
        HistorialCajaActual.Clear();
        if (_cajaActual is not null)
        {
            foreach (var venta in await _ventaService.ObtenerPorCajaAsync(_cajaActual.Id))
            {
                HistorialCajaActual.Add(venta);
            }
        }

        OnPropertyChanged(nameof(TotalVendidoCaja));
    }

    /// <summary>Enter en el buscador: si hay un solo resultado (p. ej. código de barras) se agrega directo.</summary>
    [RelayCommand]
    private async Task BuscarAsync()
    {
        ResultadosBusqueda.Clear();
        var resultados = await _productoService.BuscarParaVentaAsync(TextoBusqueda);
        foreach (var producto in resultados)
        {
            ResultadosBusqueda.Add(producto);
        }

        var texto = TextoBusqueda.Trim();
        if (resultados.Count == 1 && (resultados[0].Codigo == texto || resultados[0].CodigoBarras == texto))
        {
            ProductoSeleccionadoBusqueda = resultados[0];
            AgregarAlCarrito();
            TextoBusqueda = string.Empty;
            ResultadosBusqueda.Clear();
        }
        else if (resultados.Count == 0 && !string.IsNullOrWhiteSpace(TextoBusqueda))
        {
            Error($"No se encontró \"{TextoBusqueda.Trim()}\".");
        }
        else
        {
            ProductoSeleccionadoBusqueda = resultados.FirstOrDefault();
            Mensaje = string.Empty;
        }
    }

    [RelayCommand]
    private void AgregarAlCarrito()
    {
        if (ProductoSeleccionadoBusqueda is null)
        {
            return;
        }

        var producto = ProductoSeleccionadoBusqueda;
        var existente = Carrito.FirstOrDefault(i => i.ProductoId == producto.Id);
        var enCarrito = existente?.Cantidad ?? 0;
        if (enCarrito + 1 > producto.StockVendible)
        {
            var vencido = producto.StockVencido > 0 ? $"; {producto.StockVencido} vencidas" : string.Empty;
            Error($"No hay más stock de \"{producto.Nombre}\" (disponible: {producto.StockVendible}{vencido}).");
            return;
        }

        if (existente is not null)
        {
            existente.Cantidad += 1;
            ItemSeleccionado = existente;
        }
        else
        {
            var item = new ItemCarritoVenta
            {
                ProductoId = producto.Id,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                Detalle = string.Join(" · ", new[] { producto.Concentracion, producto.Presentacion, producto.Laboratorio?.Nombre }
                    .Where(t => !string.IsNullOrWhiteSpace(t))),
                PrecioUnitario = producto.PrecioVenta,
                StockDisponible = producto.StockVendible,
                RequiereReceta = producto.RequiereReceta,
                Cantidad = 1
            };
            item.PropertyChanged += ItemCarrito_PropertyChanged;
            Carrito.Add(item);
            ItemSeleccionado = item;
        }

        Mensaje = string.Empty;
        NotificarTotales();
    }

    [RelayCommand]
    private void QuitarDelCarrito()
    {
        if (ItemSeleccionado is null)
        {
            return;
        }

        ItemSeleccionado.PropertyChanged -= ItemCarrito_PropertyChanged;
        Carrito.Remove(ItemSeleccionado);
        ItemSeleccionado = Carrito.LastOrDefault();
        NotificarTotales();
    }

    [RelayCommand]
    private void MontoExacto() => MontoRecibido = Total;

    [RelayCommand]
    private async Task ConfirmarVentaAsync()
    {
        if (_cajaActual is null)
        {
            Error("La caja está cerrada. Ábrala en el módulo Caja.");
            return;
        }

        if (Carrito.Count == 0)
        {
            Error("Agregue al menos un producto.");
            return;
        }

        var sinStock = Carrito.FirstOrDefault(i => i.Cantidad <= 0 || i.Cantidad > i.StockDisponible);
        if (sinStock is not null)
        {
            Error($"Revise la cantidad de \"{sinStock.Nombre}\" (stock: {sinStock.StockDisponible}).");
            return;
        }

        if (Carrito.Any(i => i.Descuento < 0 || i.Descuento > i.PrecioUnitario * i.Cantidad))
        {
            Error("El descuento no puede ser negativo ni mayor al importe.");
            return;
        }

        if (EsEfectivo && MontoRecibido < Total)
        {
            Error("El monto recibido es menor al total.");
            return;
        }

        var venta = new Venta
        {
            UsuarioId = _usuarioId,
            CajaId = _cajaActual.Id,
            TipoComprobante = TipoComprobante.Ticket,
            MetodoPago = MetodoPago,
            MontoRecibido = EsEfectivo ? MontoRecibido : Total
        };

        foreach (var item in Carrito)
        {
            venta.Detalles.Add(new DetalleVenta
            {
                ProductoId = item.ProductoId,
                Cantidad = item.Cantidad,
                PrecioUnitario = item.PrecioUnitario,
                Descuento = item.Descuento
            });
        }

        try
        {
            await _ventaService.RegistrarVentaAsync(venta);
        }
        catch (InvalidOperationException ex)
        {
            Error(ex.Message);
            return;
        }

        var resumen = venta.Vuelto > 0
            ? $"Venta {venta.Serie}-{venta.Numero:D6} registrada. Vuelto: S/ {venta.Vuelto:N2}"
            : $"Venta {venta.Serie}-{venta.Numero:D6} registrada por S/ {venta.Total:N2}.";

        NuevaVenta();
        await CargarHistorialAsync();
        Exito(resumen);

        if (ImprimirTicket)
        {
            await ImprimirAsync(venta.Id);
        }
    }

    [RelayCommand]
    private async Task ReimprimirAsync()
    {
        if (VentaSeleccionadaHistorial is not null)
        {
            await ImprimirAsync(VentaSeleccionadaHistorial.Id);
        }
    }

    private async Task ImprimirAsync(int ventaId)
    {
        var venta = await _ventaService.ObtenerConDetalleAsync(ventaId);
        if (venta is null)
        {
            return;
        }

        try
        {
            await _ticketService.ImprimirAsync(await _ticketService.ConstruirAsync(venta));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Printing.PrintSystemException)
        {
            Error($"La venta se guardó, pero no se pudo imprimir el ticket: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task AnularVentaAsync()
    {
        if (VentaSeleccionadaHistorial is null)
        {
            Error("Seleccione una venta del historial.");
            return;
        }

        var numero = $"{VentaSeleccionadaHistorial.Serie}-{VentaSeleccionadaHistorial.Numero:D6}";
        var error = await _ventaService.AnularVentaAsync(VentaSeleccionadaHistorial.Id, MotivoAnulacion, _usuarioId);
        if (error is not null)
        {
            Error(error);
            return;
        }

        MotivoAnulacion = string.Empty;
        await CargarHistorialAsync();
        Exito($"Venta {numero} anulada. El stock volvió a sus lotes.");
    }

    [RelayCommand]
    private void NuevaVenta()
    {
        foreach (var item in Carrito)
        {
            item.PropertyChanged -= ItemCarrito_PropertyChanged;
        }

        Carrito.Clear();
        MontoRecibido = 0;
        MetodoPago = MetodoPago.Efectivo;
        ResultadosBusqueda.Clear();
        TextoBusqueda = string.Empty;
        Mensaje = string.Empty;
        NotificarTotales();
    }

    private void ItemCarrito_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ItemCarritoVenta.Subtotal))
        {
            NotificarTotales();
        }
    }

    partial void OnMontoRecibidoChanged(decimal value) => OnPropertyChanged(nameof(Vuelto));

    private void NotificarTotales()
    {
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(Igv));
        OnPropertyChanged(nameof(SubtotalSinIgv));
        OnPropertyChanged(nameof(Vuelto));
        OnPropertyChanged(nameof(Unidades));
        OnPropertyChanged(nameof(HayReceta));
        OnPropertyChanged(nameof(EtiquetaIgv));
    }
}
