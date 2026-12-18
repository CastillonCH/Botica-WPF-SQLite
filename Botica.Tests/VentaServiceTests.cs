using Botica.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Botica.Tests;

public class VentaServiceTests : BaseDatosPrueba
{
    [Fact]
    public async Task Venta_ConsumeLotesPorFefo_SinTocarVencidos()
    {
        var producto = await CrearProductoAsync();
        var vencido = await CrearLoteAsync(producto.Id, "V1", DateTime.Today.AddDays(-5), 10);
        var proximo = await CrearLoteAsync(producto.Id, "L1", DateTime.Today.AddMonths(2), 5);
        var lejano = await CrearLoteAsync(producto.Id, "L2", DateTime.Today.AddYears(1), 20);

        var venta = await Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 8));

        var lotes = await LeerAsync(db => db.Lotes.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.CantidadActual));
        Assert.Equal(10, lotes[vencido.Id]);
        Assert.Equal(0, lotes[proximo.Id]);
        Assert.Equal(17, lotes[lejano.Id]);
        Assert.Equal(27, await LeerAsync(db => db.Productos.Select(p => p.StockActual).FirstAsync()));
        Assert.Equal(20m, venta.Total);
        Assert.Equal(80m, venta.Vuelto);
    }

    [Fact]
    public async Task Venta_NoVendeUnidadesVencidas()
    {
        var producto = await CrearProductoAsync();
        await CrearLoteAsync(producto.Id, "V1", DateTime.Today.AddDays(-1), 10);
        await CrearLoteAsync(producto.Id, "L1", DateTime.Today.AddMonths(3), 2);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 3)));

        Assert.Contains("vencidas", error.Message);
        Assert.Equal(12, await LeerAsync(db => db.Productos.Select(p => p.StockActual).FirstAsync()));
    }

    [Fact]
    public async Task Venta_FallidaNoDejaCambiosPendientes()
    {
        var conStock = await CrearProductoAsync("P001", stock: 10);
        var sinStock = await CrearProductoAsync("P002", stock: 0);
        var venta = NuevaVenta(conStock.Id, 2);
        venta.Detalles.Add(new Core.Entities.DetalleVenta { ProductoId = sinStock.Id, Cantidad = 1, PrecioUnitario = 1 });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().RegistrarVentaAsync(venta));
        await Ventas().RegistrarVentaAsync(NuevaVenta(conStock.Id, 1));

        Assert.Equal(9, await LeerAsync(db => db.Productos.Where(p => p.Id == conStock.Id).Select(p => p.StockActual).FirstAsync()));
    }

    [Fact]
    public async Task Venta_AsignaCorrelativoYCostoHistorico()
    {
        var producto = await CrearProductoAsync(stock: 10);

        var primera = await Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 1));
        var segunda = await Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 1));

        Assert.Equal("T001", segunda.Serie);
        Assert.Equal(primera.Numero + 1, segunda.Numero);
        Assert.Equal(1m, segunda.Detalles.First().CostoUnitario);
    }

    [Fact]
    public async Task Venta_ConEfectivoInsuficiente_SeRechaza()
    {
        var producto = await CrearProductoAsync(stock: 10);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 4, recibido: 5)));
    }

    [Fact]
    public async Task Anular_DevuelveStockALosMismosLotes()
    {
        var producto = await CrearProductoAsync();
        var lote1 = await CrearLoteAsync(producto.Id, "L1", DateTime.Today.AddMonths(1), 3);
        var lote2 = await CrearLoteAsync(producto.Id, "L2", DateTime.Today.AddMonths(6), 10);
        var venta = await Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 5));

        var error = await Ventas().AnularVentaAsync(venta.Id, "Cliente devolvió", UsuarioId);

        Assert.Null(error);
        var lotes = await LeerAsync(db => db.Lotes.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.CantidadActual));
        Assert.Equal(3, lotes[lote1.Id]);
        Assert.Equal(10, lotes[lote2.Id]);
        Assert.Equal(13, await LeerAsync(db => db.Productos.Select(p => p.StockActual).FirstAsync()));
        Assert.Equal(EstadoVenta.Anulada, await LeerAsync(db => db.Ventas.Select(v => v.Estado).FirstAsync()));
        Assert.NotNull(await Ventas().AnularVentaAsync(venta.Id, "otra vez", UsuarioId));
    }

    [Fact]
    public async Task Caja_CuadraConVentasEnEfectivoYMovimientos()
    {
        var producto = await CrearProductoAsync(stock: 10);
        var caja = new Core.Services.CajaService(Fabrica);
        await Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 2));
        var yape = NuevaVenta(producto.Id, 1);
        yape.MetodoPago = MetodoPago.Yape;
        await Ventas().RegistrarVentaAsync(yape);
        await caja.RegistrarMovimientoAsync(CajaId, TipoMovimientoCaja.Egreso, "Pasajes", 3, UsuarioId);

        Assert.Equal(52m, await caja.CalcularMontoSistemaAsync(CajaId));

        var cerrada = await caja.CerrarCajaAsync(CajaId, UsuarioId, 52);
        Assert.Equal(EstadoCaja.Cerrada, cerrada.Estado);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 1)));
    }
}
