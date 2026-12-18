using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class VentaService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;
    private readonly AuditoriaService _auditoriaService;

    public VentaService(IDbContextFactory<BoticaDbContext> fabrica, AuditoriaService auditoriaService)
    {
        _fabrica = fabrica;
        _auditoriaService = auditoriaService;
    }

    /// <summary>
    /// Registra la venta descontando stock por FEFO, sin tocar lotes vencidos.
    /// Recalcula los totales y asigna el correlativo del ticket.
    /// </summary>
    public async Task<Venta> RegistrarVentaAsync(Venta venta)
    {
        if (venta.Detalles.Count == 0)
        {
            throw new InvalidOperationException("Agregue al menos un producto.");
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        await using var transaccion = await db.Database.BeginTransactionAsync();

        if (!await db.Cajas.AnyAsync(c => c.Id == venta.CajaId && c.Estado == EstadoCaja.Abierta))
        {
            throw new InvalidOperationException("La caja está cerrada. Ábrala antes de vender.");
        }

        var configuracion = await db.ConfiguracionSistema.AsNoTracking().FirstOrDefaultAsync()
            ?? new ConfiguracionSistema();
        var hoy = DateTime.Today;

        foreach (var detalle in venta.Detalles)
        {
            if (detalle.Cantidad <= 0)
            {
                throw new InvalidOperationException("Las cantidades deben ser mayores a cero.");
            }

            if (detalle.PrecioUnitario < 0 || detalle.Descuento < 0)
            {
                throw new InvalidOperationException("El precio y el descuento no pueden ser negativos.");
            }

            var producto = await db.Productos.FindAsync(detalle.ProductoId)
                ?? throw new InvalidOperationException("Producto no encontrado.");

            if (!producto.Activo)
            {
                throw new InvalidOperationException($"\"{producto.Nombre}\" está desactivado.");
            }

            var lotes = await db.Lotes
                .Where(l => l.ProductoId == producto.Id && l.CantidadActual > 0)
                .OrderBy(l => l.FechaVencimiento)
                .ToListAsync();

            var vencidas = lotes.Where(l => l.FechaVencimiento < hoy).Sum(l => l.CantidadActual);
            var disponible = producto.StockActual - vencidas;
            if (disponible < detalle.Cantidad)
            {
                var extra = vencidas > 0 ? $" ({vencidas} unidades vencidas no se pueden vender)" : string.Empty;
                throw new InvalidOperationException(
                    $"Stock insuficiente para \"{producto.Nombre}\": disponible {Math.Max(disponible, 0)}{extra}.");
            }

            var restante = detalle.Cantidad;
            foreach (var lote in lotes.Where(l => l.FechaVencimiento >= hoy))
            {
                if (restante == 0)
                {
                    break;
                }

                var consumo = Math.Min(lote.CantidadActual, restante);
                lote.CantidadActual -= consumo;
                restante -= consumo;
                detalle.Lotes.Add(new DetalleVentaLote { LoteId = lote.Id, Cantidad = consumo });
            }

            // Lo que no cubren los lotes sale del stock registrado sin lote (importación o ajustes).
            producto.StockActual -= detalle.Cantidad;
            detalle.CostoUnitario = producto.PrecioCompra;
            detalle.Subtotal = Math.Max(detalle.Cantidad * detalle.PrecioUnitario - detalle.Descuento, 0);
        }

        var tasa = configuracion.TasaIgv;
        venta.Total = venta.Detalles.Sum(d => d.Subtotal);
        venta.Descuento = venta.Detalles.Sum(d => d.Descuento);
        venta.Igv = Math.Round(venta.Total - venta.Total / (1 + tasa), 2);
        venta.Subtotal = venta.Total - venta.Igv;

        if (venta.MetodoPago == MetodoPago.Efectivo)
        {
            if ((venta.MontoRecibido ?? 0) < venta.Total)
            {
                throw new InvalidOperationException("El monto recibido es menor al total.");
            }

            venta.Vuelto = venta.MontoRecibido - venta.Total;
        }
        else
        {
            venta.MontoRecibido = venta.Total;
            venta.Vuelto = 0;
        }

        venta.Serie = string.IsNullOrWhiteSpace(configuracion.SerieTicket) ? "T001" : configuracion.SerieTicket.Trim();
        venta.Numero = (await db.Ventas.Where(v => v.Serie == venta.Serie).MaxAsync(v => (int?)v.Numero) ?? 0) + 1;
        venta.FechaHora = DateTime.Now;
        venta.Estado = EstadoVenta.Emitida;

        db.Ventas.Add(venta);
        await db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return venta;
    }

    /// <summary>Anula una venta de la caja abierta y devuelve el stock a los mismos lotes.</summary>
    public async Task<string?> AnularVentaAsync(int ventaId, string motivo, int usuarioId)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return "Ingrese el motivo de la anulación.";
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        var venta = await db.Ventas
            .Include(v => v.Caja)
            .Include(v => v.Detalles).ThenInclude(d => d.Lotes)
            .FirstOrDefaultAsync(v => v.Id == ventaId);

        if (venta is null)
        {
            return "La venta no existe.";
        }

        if (venta.Estado == EstadoVenta.Anulada)
        {
            return "La venta ya estaba anulada.";
        }

        if (venta.Caja.Estado != EstadoCaja.Abierta)
        {
            return "Solo se anulan ventas de la caja abierta.";
        }

        foreach (var detalle in venta.Detalles)
        {
            var producto = await db.Productos.FindAsync(detalle.ProductoId);
            if (producto is not null)
            {
                producto.StockActual += detalle.Cantidad;
            }

            foreach (var consumo in detalle.Lotes)
            {
                var lote = await db.Lotes.FindAsync(consumo.LoteId);
                if (lote is not null)
                {
                    lote.CantidadActual += consumo.Cantidad;
                }
            }
        }

        venta.Estado = EstadoVenta.Anulada;
        venta.MotivoAnulacion = motivo.Trim();
        await db.SaveChangesAsync();

        await _auditoriaService.RegistrarAsync(usuarioId, "Venta", venta.Id, AccionAuditoria.Modificacion,
            $"Venta {venta.Serie}-{venta.Numero:D6} anulada. Motivo: {venta.MotivoAnulacion}");

        return null;
    }

    public async Task<List<Venta>> ObtenerPorCajaAsync(int cajaId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Ventas
            .AsNoTracking()
            .Include(v => v.Detalles).ThenInclude(d => d.Producto)
            .Where(v => v.CajaId == cajaId)
            .OrderByDescending(v => v.FechaHora)
            .ToListAsync();
    }

    public async Task<Venta?> ObtenerConDetalleAsync(int ventaId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Ventas
            .AsNoTracking()
            .Include(v => v.Usuario)
            .Include(v => v.Detalles).ThenInclude(d => d.Producto)
            .FirstOrDefaultAsync(v => v.Id == ventaId);
    }
}
