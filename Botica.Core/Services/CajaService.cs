using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class CajaService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public CajaService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<Caja?> ObtenerCajaAbiertaAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Cajas.AsNoTracking().FirstOrDefaultAsync(c => c.Estado == EstadoCaja.Abierta);
    }

    public async Task<Caja> AbrirCajaAsync(int usuarioId, decimal montoApertura)
    {
        if (montoApertura < 0)
        {
            throw new InvalidOperationException("El monto de apertura no puede ser negativo.");
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        if (await db.Cajas.AnyAsync(c => c.Estado == EstadoCaja.Abierta))
        {
            throw new InvalidOperationException("Ya hay una caja abierta.");
        }

        var caja = new Caja
        {
            UsuarioAperturaId = usuarioId,
            MontoApertura = montoApertura,
            Estado = EstadoCaja.Abierta
        };

        db.Cajas.Add(caja);
        await db.SaveChangesAsync();

        return caja;
    }

    public async Task RegistrarMovimientoAsync(int cajaId, TipoMovimientoCaja tipo, string concepto, decimal monto,
        int usuarioId)
    {
        if (monto <= 0)
        {
            throw new InvalidOperationException("El monto debe ser mayor a cero.");
        }

        if (string.IsNullOrWhiteSpace(concepto))
        {
            throw new InvalidOperationException("Escriba el concepto del movimiento.");
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        if (!await db.Cajas.AnyAsync(c => c.Id == cajaId && c.Estado == EstadoCaja.Abierta))
        {
            throw new InvalidOperationException("La caja ya está cerrada.");
        }

        db.MovimientosCaja.Add(new MovimientoCaja
        {
            CajaId = cajaId,
            Tipo = tipo,
            Concepto = concepto.Trim(),
            Monto = monto,
            UsuarioId = usuarioId
        });

        await db.SaveChangesAsync();
    }

    public async Task<decimal> CalcularMontoSistemaAsync(int cajaId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var caja = await db.Cajas.FirstAsync(c => c.Id == cajaId);

        // SQLite no soporta SUM sobre columnas decimal a nivel de SQL: se trae la
        // lista y se suma en memoria.
        var ingresos = (await db.MovimientosCaja
            .Where(m => m.CajaId == cajaId && m.Tipo == TipoMovimientoCaja.Ingreso)
            .Select(m => m.Monto)
            .ToListAsync()).Sum();

        var egresos = (await db.MovimientosCaja
            .Where(m => m.CajaId == cajaId && m.Tipo == TipoMovimientoCaja.Egreso)
            .Select(m => m.Monto)
            .ToListAsync()).Sum();

        var ventasEfectivo = (await db.Ventas
            .Where(v => v.CajaId == cajaId && v.Estado == EstadoVenta.Emitida && v.MetodoPago == MetodoPago.Efectivo)
            .Select(v => v.Total)
            .ToListAsync()).Sum();

        return caja.MontoApertura + ingresos - egresos + ventasEfectivo;
    }

    public async Task<Caja> CerrarCajaAsync(int cajaId, int usuarioCierreId, decimal montoDeclarado)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        if (montoDeclarado < 0)
        {
            throw new InvalidOperationException("El monto contado no puede ser negativo.");
        }

        var caja = await db.Cajas.FirstAsync(c => c.Id == cajaId);
        if (caja.Estado == EstadoCaja.Cerrada)
        {
            throw new InvalidOperationException("La caja ya está cerrada.");
        }

        var montoSistema = await CalcularMontoSistemaAsync(cajaId);

        caja.MontoCierreSistema = montoSistema;
        caja.MontoCierreDeclarado = montoDeclarado;
        caja.UsuarioCierreId = usuarioCierreId;
        caja.FechaCierre = DateTime.Now;
        caja.Estado = EstadoCaja.Cerrada;

        await db.SaveChangesAsync();

        return caja;
    }

    public async Task<List<MovimientoCaja>> ObtenerMovimientosAsync(int cajaId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.MovimientosCaja
            .Where(m => m.CajaId == cajaId)
            .OrderByDescending(m => m.FechaHora)
            .ToListAsync();
    }
}
