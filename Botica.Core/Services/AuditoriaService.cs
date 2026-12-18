using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class AuditoriaService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public AuditoriaService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task RegistrarAsync(int usuarioId, string tipoEntidad, int entidadId, AccionAuditoria accion,
        string detalle)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        db.AuditoriaEventos.Add(new AuditoriaEvento
        {
            UsuarioId = usuarioId,
            TipoEntidad = tipoEntidad,
            EntidadId = entidadId,
            Accion = accion,
            Detalle = detalle
        });

        await db.SaveChangesAsync();
    }

    public async Task<List<AuditoriaEvento>> ObtenerTodosAsync(int limite = 200)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.AuditoriaEventos
            .Include(a => a.Usuario)
            .OrderByDescending(a => a.FechaHora)
            .Take(limite)
            .ToListAsync();
    }
}
