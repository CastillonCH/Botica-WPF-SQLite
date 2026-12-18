using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Reglas;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class ProductoService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;
    private readonly AuditoriaService _auditoriaService;

    public ProductoService(IDbContextFactory<BoticaDbContext> fabrica, AuditoriaService auditoriaService)
    {
        _fabrica = fabrica;
        _auditoriaService = auditoriaService;
    }

    public async Task<List<Producto>> ObtenerTodosAsync(string? textoBusqueda = null)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var productos = await db.Productos
            .AsNoTracking()
            .Include(p => p.Categoria)
            .Include(p => p.Laboratorio)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        return productos.Where(p => Coincide(p, textoBusqueda)).ToList();
    }

    /// <summary>Productos activos para vender: sin distinguir tildes y con el stock que realmente se puede vender.</summary>
    public async Task<List<Producto>> BuscarParaVentaAsync(string textoBusqueda)
    {
        if (string.IsNullOrWhiteSpace(textoBusqueda))
        {
            return new List<Producto>();
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        var texto = textoBusqueda.Trim();

        // Lectura de código de barras: coincidencia exacta primero.
        var resultado = await db.Productos.AsNoTracking().Include(p => p.Laboratorio)
            .Where(p => p.Activo && (p.CodigoBarras == texto || p.Codigo == texto))
            .ToListAsync();

        if (resultado.Count == 0)
        {
            var activos = await db.Productos.AsNoTracking().Include(p => p.Laboratorio)
                .Where(p => p.Activo)
                .ToListAsync();
            var inicio = Texto.Normalizar(texto);
            resultado = activos.Where(p => Coincide(p, texto))
                .OrderByDescending(p => Texto.Normalizar(p.Nombre).StartsWith(inicio))
                .ThenBy(p => p.Nombre)
                .Take(40)
                .ToList();
        }

        var ids = resultado.Select(p => p.Id).ToList();
        var hoy = DateTime.Today;
        var vencidos = await db.Lotes
            .Where(l => ids.Contains(l.ProductoId) && l.CantidadActual > 0 && l.FechaVencimiento < hoy)
            .GroupBy(l => l.ProductoId)
            .Select(g => new { g.Key, Cantidad = g.Sum(l => l.CantidadActual) })
            .ToDictionaryAsync(x => x.Key, x => x.Cantidad);
        foreach (var producto in resultado)
        {
            producto.StockVencido = vencidos.GetValueOrDefault(producto.Id);
        }

        return resultado;
    }

    private static bool Coincide(Producto p, string? filtro) =>
        Texto.Coincide(filtro, p.Nombre, p.NombreGenerico, p.Codigo, p.CodigoBarras, p.Concentracion,
            p.Presentacion, p.Laboratorio?.Nombre, p.Categoria?.Nombre);

    /// <summary>
    /// Crea o actualiza un producto. El stock de un producto existente no se edita aquí:
    /// cambia solo con compras, ventas y ajustes para que el kardex cuadre.
    /// </summary>
    public async Task<string?> GuardarAsync(Producto producto, int usuarioId)
    {
        producto.Codigo = producto.Codigo?.Trim() ?? string.Empty;
        producto.Nombre = producto.Nombre?.Trim() ?? string.Empty;
        producto.CodigoBarras = string.IsNullOrWhiteSpace(producto.CodigoBarras) ? null : producto.CodigoBarras.Trim();

        if (producto.Codigo.Length == 0 || producto.Nombre.Length == 0)
        {
            return "Código y nombre son obligatorios.";
        }

        if (producto.PrecioVenta <= 0)
        {
            return "El precio de venta debe ser mayor a cero.";
        }

        if (producto.PrecioCompra < 0 || producto.StockMinimo < 0 || producto.StockActual < 0)
        {
            return "Precios y cantidades no pueden ser negativos.";
        }

        await using var db = await _fabrica.CreateDbContextAsync();

        if (await db.Productos.AnyAsync(p => p.Id != producto.Id && p.Codigo == producto.Codigo))
        {
            return "Ya existe un producto con ese código.";
        }

        if (producto.CodigoBarras is not null &&
            await db.Productos.AnyAsync(p => p.Id != producto.Id && p.CodigoBarras == producto.CodigoBarras))
        {
            return "Ya existe un producto con ese código de barras.";
        }

        producto.Categoria = null;
        producto.Laboratorio = null;

        if (producto.Id == 0)
        {
            db.Productos.Add(producto);
            await db.SaveChangesAsync();
            await _auditoriaService.RegistrarAsync(usuarioId, "Producto", producto.Id, AccionAuditoria.Creacion,
                $"Producto \"{producto.Nombre}\" registrado.");
            return null;
        }

        var anterior = await db.Productos.FirstOrDefaultAsync(p => p.Id == producto.Id);
        if (anterior is null)
        {
            return "El producto ya no existe.";
        }

        var precioAnterior = anterior.PrecioVenta;
        producto.StockActual = anterior.StockActual;
        producto.FechaCreacion = anterior.FechaCreacion;
        db.Entry(anterior).CurrentValues.SetValues(producto);
        await db.SaveChangesAsync();

        if (precioAnterior != producto.PrecioVenta)
        {
            await _auditoriaService.RegistrarAsync(usuarioId, "Producto", producto.Id, AccionAuditoria.Modificacion,
                $"Precio venta: {precioAnterior:N2} -> {producto.PrecioVenta:N2}");
        }

        return null;
    }

    public async Task CambiarEstadoAsync(int id, int usuarioId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var producto = await db.Productos.FindAsync(id);
        if (producto is null)
        {
            return;
        }

        producto.Activo = !producto.Activo;
        await db.SaveChangesAsync();

        await _auditoriaService.RegistrarAsync(usuarioId, "Producto", producto.Id, AccionAuditoria.Modificacion,
            $"Activo cambiado a {producto.Activo}.");
    }

    public async Task<bool> EliminarAsync(int id, int usuarioId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var producto = await db.Productos.FindAsync(id);
        if (producto is null)
        {
            return false;
        }

        var nombre = producto.Nombre;
        db.Productos.Remove(producto);

        try
        {
            await db.SaveChangesAsync();
            await _auditoriaService.RegistrarAsync(usuarioId, "Producto", id, AccionAuditoria.Eliminacion,
                $"Producto \"{nombre}\" eliminado.");
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }
}
