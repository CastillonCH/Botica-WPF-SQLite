using Botica.Core.Data;
using Botica.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class DashboardService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public DashboardService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<DashboardResumen> ObtenerResumenAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var hoy = DateTime.Now.Date;
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
        var limiteVencimiento = hoy.AddDays(90);

        var ventasEmitidas = db.Ventas.Where(v => v.Estado == EstadoVenta.Emitida);

        // SQLite no soporta SUM sobre columnas decimal a nivel de SQL: se trae la
        // lista y se suma en memoria.
        var ventasDelDia = (await ventasEmitidas
            .Where(v => v.FechaHora.Date == hoy)
            .Select(v => v.Total)
            .ToListAsync()).Sum();

        var ventasDelMes = (await ventasEmitidas
            .Where(v => v.FechaHora >= inicioMes)
            .Select(v => v.Total)
            .ToListAsync()).Sum();

        var comprasDelMes = (await db.Compras
            .Where(c => c.FechaCompra >= inicioMes)
            .Select(c => c.Total)
            .ToListAsync()).Sum();

        var detallesDelMes = await db.DetallesVenta
            .Include(d => d.Producto)
            .Where(d => d.Venta.Estado == EstadoVenta.Emitida && d.Venta.FechaHora >= inicioMes)
            .ToListAsync();

        var gananciaDelMes = detallesDelMes.Sum(d => d.Subtotal - (d.Cantidad * (d.CostoUnitario > 0 ? d.CostoUnitario : d.Producto.PrecioCompra)));

        var productosStockBajo = await db.Productos
            .CountAsync(p => p.Activo && p.StockActual > 0 && p.StockActual <= p.StockMinimo);

        var productosAgotados = await db.Productos
            .CountAsync(p => p.Activo && p.StockActual == 0);

        var productosProximosAVencer = await db.Lotes
            .CountAsync(l => l.CantidadActual > 0 && l.FechaVencimiento >= hoy && l.FechaVencimiento <= limiteVencimiento);

        var productosVencidos = await db.Lotes
            .CountAsync(l => l.CantidadActual > 0 && l.FechaVencimiento < hoy);

        var productosMasVendidos = detallesDelMes
            .GroupBy(d => d.Producto.Nombre)
            .Select(g => new ProductoMasVendido { Nombre = g.Key, CantidadVendida = g.Sum(d => d.Cantidad) })
            .OrderByDescending(p => p.CantidadVendida)
            .Take(5)
            .ToList();

        var ultimasVentas = await ventasEmitidas
            .OrderByDescending(v => v.FechaHora)
            .Take(5)
            .ToListAsync();

        var ultimasCompras = await db.Compras
            .Include(c => c.Proveedor)
            .OrderByDescending(c => c.FechaCompra)
            .Take(5)
            .ToListAsync();

        return new DashboardResumen
        {
            VentasDelDia = ventasDelDia,
            VentasDelMes = ventasDelMes,
            ComprasDelMes = comprasDelMes,
            GananciaDelMes = gananciaDelMes,
            ProductosStockBajo = productosStockBajo,
            ProductosAgotados = productosAgotados,
            ProductosProximosAVencer = productosProximosAVencer,
            ProductosVencidos = productosVencidos,
            ProductosMasVendidos = productosMasVendidos,
            UltimasVentas = ultimasVentas,
            UltimasCompras = ultimasCompras
        };
    }
}
