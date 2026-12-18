using Botica.Core.Data;
using Botica.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class ConfiguracionService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public ConfiguracionService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<ConfiguracionSistema> ObtenerAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var configuracion = await db.ConfiguracionSistema.FirstOrDefaultAsync();
        if (configuracion is not null)
        {
            return configuracion;
        }

        configuracion = new ConfiguracionSistema { NombreEmpresa = "Mi Botica" };
        db.ConfiguracionSistema.Add(configuracion);
        await db.SaveChangesAsync();

        return configuracion;
    }

    public async Task<string?> GuardarAsync(ConfiguracionSistema configuracion)
    {
        configuracion.NombreEmpresa = configuracion.NombreEmpresa?.Trim() ?? string.Empty;
        configuracion.Ruc = string.IsNullOrWhiteSpace(configuracion.Ruc) ? null : configuracion.Ruc.Trim();
        configuracion.SerieTicket = (configuracion.SerieTicket ?? "T001").Trim().ToUpperInvariant();

        if (configuracion.NombreEmpresa.Length == 0)
        {
            return "Escriba el nombre de la botica.";
        }

        if (configuracion.Ruc is not null && (configuracion.Ruc.Length != 11 || !configuracion.Ruc.All(char.IsDigit)))
        {
            return "El RUC debe tener 11 dígitos.";
        }

        if (configuracion.TasaIgv is < 0 or > 0.3m)
        {
            return "La tasa de IGV debe estar entre 0 y 0.30 (0.18 = 18 %).";
        }

        if (configuracion.SerieTicket.Length != 4)
        {
            return "La serie del ticket debe tener 4 caracteres (por ejemplo T001).";
        }

        if (configuracion.AnchoTicketMm is not (58 or 80))
        {
            configuracion.AnchoTicketMm = 80;
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        db.ConfiguracionSistema.Update(configuracion);
        await db.SaveChangesAsync();
        return null;
    }
}
