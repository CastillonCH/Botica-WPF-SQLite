using Botica.Core.Data;
using Botica.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class LaboratorioService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public LaboratorioService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<List<Laboratorio>> ObtenerTodosAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Laboratorios.OrderBy(l => l.Nombre).ToListAsync();
    }

    public async Task GuardarAsync(Laboratorio laboratorio)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        if (laboratorio.Id == 0)
        {
            db.Laboratorios.Add(laboratorio);
        }
        else
        {
            db.Laboratorios.Update(laboratorio);
        }

        await db.SaveChangesAsync();
    }

    public async Task<bool> EliminarAsync(int id)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var laboratorio = await db.Laboratorios.FindAsync(id);
        if (laboratorio is null)
        {
            return false;
        }

        db.Laboratorios.Remove(laboratorio);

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
