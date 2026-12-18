using Botica.Core.Data;
using Botica.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class ProveedorService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public ProveedorService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<List<Proveedor>> ObtenerTodosAsync(string? textoBusqueda = null)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var query = db.Proveedores.AsQueryable();

        if (!string.IsNullOrWhiteSpace(textoBusqueda))
        {
            var texto = textoBusqueda.Trim();
            query = query.Where(p => p.RazonSocial.Contains(texto) || (p.Ruc != null && p.Ruc.Contains(texto)));
        }

        return await query.OrderBy(p => p.RazonSocial).ToListAsync();
    }

    public async Task GuardarAsync(Proveedor proveedor)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        if (proveedor.Id == 0)
        {
            db.Proveedores.Add(proveedor);
        }
        else
        {
            db.Proveedores.Update(proveedor);
        }

        await db.SaveChangesAsync();
    }

    public async Task<bool> EliminarAsync(int id)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var proveedor = await db.Proveedores.FindAsync(id);
        if (proveedor is null)
        {
            return false;
        }

        db.Proveedores.Remove(proveedor);

        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public async Task<List<Compra>> ObtenerHistorialComprasAsync(int proveedorId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Compras
            .Where(c => c.ProveedorId == proveedorId)
            .OrderByDescending(c => c.FechaCompra)
            .ToListAsync();
    }
}
