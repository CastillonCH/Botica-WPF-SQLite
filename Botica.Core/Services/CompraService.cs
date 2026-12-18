using Botica.Core.Data;
using Botica.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class CompraService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public CompraService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    /// <summary>Ingresa la mercadería: suma stock, crea o completa lotes y actualiza el último costo.</summary>
    public async Task<Compra> RegistrarCompraAsync(Compra compra)
    {
        if (compra.ProveedorId == 0)
        {
            throw new InvalidOperationException("Seleccione el proveedor.");
        }

        if (compra.Detalles.Count == 0)
        {
            throw new InvalidOperationException("Agregue al menos un producto.");
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        await using var transaccion = await db.Database.BeginTransactionAsync();

        foreach (var detalle in compra.Detalles)
        {
            if (detalle.Cantidad <= 0 || detalle.PrecioUnitario < 0)
            {
                throw new InvalidOperationException("Revise cantidades y precios: deben ser mayores a cero.");
            }

            detalle.NumeroLote = detalle.NumeroLote?.Trim() ?? string.Empty;
            if (detalle.NumeroLote.Length == 0)
            {
                throw new InvalidOperationException("Cada producto debe tener número de lote.");
            }

            if (detalle.FechaVencimiento.Date <= DateTime.Today)
            {
                throw new InvalidOperationException($"El lote {detalle.NumeroLote} ya está vencido o vence hoy.");
            }

            var producto = await db.Productos.FindAsync(detalle.ProductoId)
                ?? throw new InvalidOperationException("Producto no encontrado.");

            producto.StockActual += detalle.Cantidad;
            producto.PrecioCompra = detalle.PrecioUnitario;
            detalle.Subtotal = detalle.Cantidad * detalle.PrecioUnitario;

            var lote = db.Lotes.Local.FirstOrDefault(l =>
                           l.ProductoId == detalle.ProductoId && l.NumeroLote == detalle.NumeroLote)
                       ?? await db.Lotes.FirstOrDefaultAsync(l =>
                           l.ProductoId == detalle.ProductoId && l.NumeroLote == detalle.NumeroLote);

            if (lote is not null)
            {
                if (lote.FechaVencimiento.Date != detalle.FechaVencimiento.Date)
                {
                    throw new InvalidOperationException(
                        $"El lote {lote.NumeroLote} de \"{producto.Nombre}\" ya existe con vencimiento {lote.FechaVencimiento:dd/MM/yyyy}.");
                }

                lote.CantidadInicial += detalle.Cantidad;
                lote.CantidadActual += detalle.Cantidad;
            }
            else
            {
                db.Lotes.Add(new Lote
                {
                    ProductoId = detalle.ProductoId,
                    NumeroLote = detalle.NumeroLote,
                    FechaVencimiento = detalle.FechaVencimiento.Date,
                    CantidadInicial = detalle.Cantidad,
                    CantidadActual = detalle.Cantidad
                });
            }
        }

        compra.Total = compra.Detalles.Sum(d => d.Subtotal);
        db.Compras.Add(compra);
        await db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return compra;
    }

    public async Task<List<Compra>> ObtenerTodosAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Compras
            .AsNoTracking()
            .Include(c => c.Proveedor)
            .Include(c => c.Detalles)
            .OrderByDescending(c => c.FechaCompra)
            .ToListAsync();
    }
}
