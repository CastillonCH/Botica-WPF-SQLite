using Botica.Core.Data;
using Botica.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class CategoriaService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public CategoriaService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<List<Categoria>> ObtenerTodosAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Categorias.OrderBy(c => c.Nombre).ToListAsync();
    }

    public async Task GuardarAsync(Categoria categoria)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        if (categoria.Id == 0)
        {
            db.Categorias.Add(categoria);
        }
        else
        {
            db.Categorias.Update(categoria);
        }

        await db.SaveChangesAsync();
    }

    public async Task<bool> EliminarAsync(int id)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var categoria = await db.Categorias.FindAsync(id);
        if (categoria is null)
        {
            return false;
        }

        db.Categorias.Remove(categoria);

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
}
