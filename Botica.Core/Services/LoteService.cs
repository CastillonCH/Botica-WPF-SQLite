using Botica.Core.Data;
using Botica.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class LoteService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public LoteService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<List<Lote>> ObtenerPorProductoAsync(int productoId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Lotes
            .Where(l => l.ProductoId == productoId)
            .OrderBy(l => l.FechaVencimiento)
            .ToListAsync();
    }

    public async Task<List<Lote>> ObtenerProximosAVencerAsync(int dias)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var limite = DateTime.Now.Date.AddDays(dias);

        return await db.Lotes
            .Include(l => l.Producto)
            .Where(l => l.CantidadActual > 0 && l.FechaVencimiento <= limite && l.FechaVencimiento >= DateTime.Now.Date)
            .OrderBy(l => l.FechaVencimiento)
            .ToListAsync();
    }

    public async Task<List<Lote>> ObtenerVencidosAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Lotes
            .Include(l => l.Producto)
            .Where(l => l.CantidadActual > 0 && l.FechaVencimiento < DateTime.Now.Date)
            .OrderBy(l => l.FechaVencimiento)
            .ToListAsync();
    }
}
