using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Reglas;
using Microsoft.EntityFrameworkCore;

namespace Botica.Tests;

public class InventarioTests : BaseDatosPrueba
{
    [Fact]
    public async Task Compra_CreaLoteSumaStockYActualizaCosto()
    {
        var producto = await CrearProductoAsync();
        var proveedor = await CrearProveedorAsync();
        var compra = new Compra
        {
            ProveedorId = proveedor,
            UsuarioId = UsuarioId,
            Detalles =
            {
                new DetalleCompra { ProductoId = producto.Id, Cantidad = 30, PrecioUnitario = 0.80m, NumeroLote = "A1", FechaVencimiento = DateTime.Today.AddYears(1) },
                new DetalleCompra { ProductoId = producto.Id, Cantidad = 20, PrecioUnitario = 0.80m, NumeroLote = "A1", FechaVencimiento = DateTime.Today.AddYears(1) }
            }
        };

        await Compras().RegistrarCompraAsync(compra);

        var lote = await LeerAsync(db => db.Lotes.SingleAsync());
        Assert.Equal(50, lote.CantidadActual);
        Assert.Equal(40m, compra.Total);
        var guardado = await LeerAsync(db => db.Productos.SingleAsync());
        Assert.Equal(50, guardado.StockActual);
        Assert.Equal(0.80m, guardado.PrecioCompra);
    }

    [Fact]
    public async Task Compra_RechazaLoteVencido()
    {
        var producto = await CrearProductoAsync();
        var compra = new Compra
        {
            ProveedorId = await CrearProveedorAsync(),
            UsuarioId = UsuarioId,
            Detalles = { new DetalleCompra { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 1, NumeroLote = "X", FechaVencimiento = DateTime.Today } }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => Compras().RegistrarCompraAsync(compra));
        Assert.Equal(0, await LeerAsync(db => db.Productos.Select(p => p.StockActual).FirstAsync()));
    }

    [Fact]
    public async Task BajaDeLote_RetiraSoloEseLote()
    {
        var producto = await CrearProductoAsync();
        var vencido = await CrearLoteAsync(producto.Id, "V1", DateTime.Today.AddDays(-2), 4);
        await CrearLoteAsync(producto.Id, "L1", DateTime.Today.AddMonths(4), 6);

        Assert.Null(await Inventario().DarDeBajaLoteAsync(vencido.Id, "Vencido", UsuarioId));

        Assert.Equal(6, await LeerAsync(db => db.Productos.Select(p => p.StockActual).FirstAsync()));
        Assert.Equal(0, await LeerAsync(db => db.Lotes.Where(l => l.Id == vencido.Id).Select(l => l.CantidadActual).FirstAsync()));
        var kardex = await Inventario().ObtenerKardexAsync(producto.Id);
        Assert.Equal(6, kardex.First().Saldo);
    }

    [Fact]
    public async Task AjusteSalida_DescuentaPrimeroVencidos()
    {
        var producto = await CrearProductoAsync();
        var vencido = await CrearLoteAsync(producto.Id, "V1", DateTime.Today.AddDays(-2), 3);
        var vigente = await CrearLoteAsync(producto.Id, "L1", DateTime.Today.AddMonths(4), 6);

        Assert.Null(await Inventario().RegistrarAjusteAsync(producto.Id, TipoAjusteInventario.Salida, 4, "Merma", UsuarioId));

        var lotes = await LeerAsync(db => db.Lotes.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.CantidadActual));
        Assert.Equal(0, lotes[vencido.Id]);
        Assert.Equal(5, lotes[vigente.Id]);
    }

    [Fact]
    public async Task Kardex_IncluyeSaldoInicialDeProductoImportado()
    {
        var producto = await CrearProductoAsync(stock: 12);
        await Ventas().RegistrarVentaAsync(NuevaVenta(producto.Id, 2));

        var kardex = await Inventario().ObtenerKardexAsync(producto.Id);

        Assert.Equal(10, kardex.First().Saldo);
        Assert.Equal("Saldo inicial", kardex.Last().TipoMovimiento);
    }

    [Theory]
    [InlineData("abc", false)]
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    [InlineData("botica2026", true)]
    public void Contrasena_Politica(string clave, bool valida) => Assert.Equal(valida, Contrasenas.Validar(clave) is null);

    [Theory]
    [InlineData("amoxi 500", "Amoxicilina 500 mg", true)]
    [InlineData("ibuprofeno", "Ibuprofeno", true)]
    [InlineData("acido", "Ácido fólico", true)]
    [InlineData("jarabe", "Paracetamol", false)]
    public void Busqueda_SinTildesNiMayusculas(string filtro, string nombre, bool coincide) =>
        Assert.Equal(coincide, Texto.Coincide(filtro, nombre));
}
