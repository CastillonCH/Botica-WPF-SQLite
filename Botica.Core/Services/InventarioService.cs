using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class InventarioService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;
    private readonly AuditoriaService _auditoriaService;

    public InventarioService(IDbContextFactory<BoticaDbContext> fabrica, AuditoriaService auditoriaService)
    {
        _fabrica = fabrica;
        _auditoriaService = auditoriaService;
    }

    /// <summary>
    /// Entrada: suma stock sin lote. Salida: descuenta primero de lotes vencidos y luego por FEFO.
    /// </summary>
    public async Task<string?> RegistrarAjusteAsync(int productoId, TipoAjusteInventario tipo, int cantidad,
        string motivo, int usuarioId)
    {
        if (cantidad <= 0)
        {
            return "La cantidad debe ser mayor a cero.";
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            return "Escriba el motivo del ajuste.";
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        var producto = await db.Productos.FindAsync(productoId);
        if (producto is null)
        {
            return "Producto no encontrado.";
        }

        if (tipo == TipoAjusteInventario.Salida)
        {
            if (producto.StockActual < cantidad)
            {
                return $"Stock insuficiente: hay {producto.StockActual}.";
            }

            var lotes = await db.Lotes
                .Where(l => l.ProductoId == productoId && l.CantidadActual > 0)
                .OrderBy(l => l.FechaVencimiento)
                .ToListAsync();

            var restante = cantidad;
            foreach (var lote in lotes)
            {
                if (restante == 0)
                {
                    break;
                }

                var consumo = Math.Min(lote.CantidadActual, restante);
                lote.CantidadActual -= consumo;
                restante -= consumo;
            }
        }

        producto.StockActual += tipo == TipoAjusteInventario.Entrada ? cantidad : -cantidad;

        db.AjustesInventario.Add(new AjusteInventario
        {
            ProductoId = productoId,
            Tipo = tipo,
            Cantidad = cantidad,
            Motivo = motivo.Trim(),
            UsuarioId = usuarioId
        });

        await db.SaveChangesAsync();

        await _auditoriaService.RegistrarAsync(usuarioId, "Producto", productoId, AccionAuditoria.Modificacion,
            $"Ajuste de inventario ({tipo}): {cantidad}. Motivo: {motivo.Trim()}");

        return null;
    }

    /// <summary>Retira del stock lo que queda de un lote (vencido, dañado o devuelto al proveedor).</summary>
    public async Task<string?> DarDeBajaLoteAsync(int loteId, string motivo, int usuarioId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var lote = await db.Lotes.Include(l => l.Producto).FirstOrDefaultAsync(l => l.Id == loteId);
        if (lote is null || lote.CantidadActual == 0)
        {
            return "El lote ya no tiene unidades.";
        }

        var cantidad = lote.CantidadActual;
        lote.CantidadActual = 0;
        lote.Producto.StockActual = Math.Max(lote.Producto.StockActual - cantidad, 0);

        db.AjustesInventario.Add(new AjusteInventario
        {
            ProductoId = lote.ProductoId,
            Tipo = TipoAjusteInventario.Salida,
            Cantidad = cantidad,
            Motivo = string.IsNullOrWhiteSpace(motivo) ? "Baja de lote" : motivo.Trim(),
            NumeroLote = lote.NumeroLote,
            UsuarioId = usuarioId
        });

        await db.SaveChangesAsync();

        await _auditoriaService.RegistrarAsync(usuarioId, "Producto", lote.ProductoId, AccionAuditoria.Modificacion,
            $"Baja del lote {lote.NumeroLote}: {cantidad} unidades.");

        return null;
    }

    public async Task<List<MovimientoKardex>> ObtenerKardexAsync(int productoId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var movimientos = new List<MovimientoKardex>();

        movimientos.AddRange(await db.DetallesCompra
            .Where(d => d.ProductoId == productoId)
            .Select(d => new MovimientoKardex
            {
                FechaHora = d.Compra.FechaCompra,
                TipoMovimiento = "Compra",
                Entrada = d.Cantidad,
                Detalle = "Comprobante " + (d.Compra.NumeroComprobante ?? "-") + " · Lote " + d.NumeroLote
            })
            .ToListAsync());

        movimientos.AddRange(await db.DetallesVenta
            .Where(d => d.ProductoId == productoId && d.Venta.Estado == EstadoVenta.Emitida)
            .Select(d => new MovimientoKardex
            {
                FechaHora = d.Venta.FechaHora,
                TipoMovimiento = "Venta",
                Salida = d.Cantidad,
                Detalle = d.Venta.Numero == null ? "Venta #" + d.VentaId : "Ticket " + d.Venta.Serie + "-" + d.Venta.Numero
            })
            .ToListAsync());

        movimientos.AddRange(await db.AjustesInventario
            .Where(a => a.ProductoId == productoId)
            .Select(a => new MovimientoKardex
            {
                FechaHora = a.FechaHora,
                TipoMovimiento = a.Tipo == TipoAjusteInventario.Entrada ? "Ajuste (entrada)" : "Ajuste (salida)",
                Entrada = a.Tipo == TipoAjusteInventario.Entrada ? a.Cantidad : 0,
                Salida = a.Tipo == TipoAjusteInventario.Salida ? a.Cantidad : 0,
                Detalle = a.NumeroLote == null ? a.Motivo : a.Motivo + " · Lote " + a.NumeroLote
            })
            .ToListAsync());

        var ordenados = movimientos.OrderBy(m => m.FechaHora).ToList();

        // El stock cargado al crear o importar el producto no tiene movimiento propio.
        var stockActual = await db.Productos.Where(p => p.Id == productoId).Select(p => p.StockActual).FirstAsync();
        var inicial = stockActual - ordenados.Sum(m => m.Entrada - m.Salida);
        if (inicial != 0)
        {
            ordenados.Insert(0, new MovimientoKardex
            {
                FechaHora = ordenados.FirstOrDefault()?.FechaHora ?? DateTime.Now,
                TipoMovimiento = "Saldo inicial",
                Entrada = Math.Max(inicial, 0),
                Salida = Math.Max(-inicial, 0),
                Detalle = "Stock registrado al crear o importar el producto"
            });
        }

        var saldo = 0;
        foreach (var movimiento in ordenados)
        {
            saldo += movimiento.Entrada - movimiento.Salida;
            movimiento.Saldo = saldo;
        }

        ordenados.Reverse();
        return ordenados;
    }
}
