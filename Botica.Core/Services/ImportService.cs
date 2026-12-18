using Botica.Core.Data;
using Botica.Core.Entities;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class ImportService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public ImportService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<int> ImportarCategoriasAsync(string rutaArchivo)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        using var libro = new XLWorkbook(rutaArchivo);
        var hoja = libro.Worksheet(1);
        var importados = 0;

        foreach (var fila in hoja.RowsUsed().Skip(1))
        {
            var nombre = fila.Cell(1).GetString().Trim();
            if (string.IsNullOrWhiteSpace(nombre))
            {
                continue;
            }

            var existente = db.Categorias.Local.FirstOrDefault(c => c.Nombre == nombre)
                            ?? await db.Categorias.FirstOrDefaultAsync(c => c.Nombre == nombre);
            if (existente is not null)
            {
                continue;
            }

            db.Categorias.Add(new Categoria
            {
                Nombre = nombre,
                Descripcion = fila.Cell(2).GetString().Trim()
            });
            importados++;
        }

        await db.SaveChangesAsync();
        return importados;
    }

    public async Task<int> ImportarLaboratoriosAsync(string rutaArchivo)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        using var libro = new XLWorkbook(rutaArchivo);
        var hoja = libro.Worksheet(1);
        var importados = 0;

        foreach (var fila in hoja.RowsUsed().Skip(1))
        {
            var nombre = fila.Cell(1).GetString().Trim();
            if (string.IsNullOrWhiteSpace(nombre))
            {
                continue;
            }

            var existente = db.Laboratorios.Local.FirstOrDefault(l => l.Nombre == nombre)
                            ?? await db.Laboratorios.FirstOrDefaultAsync(l => l.Nombre == nombre);
            if (existente is not null)
            {
                continue;
            }

            db.Laboratorios.Add(new Laboratorio { Nombre = nombre });
            importados++;
        }

        await db.SaveChangesAsync();
        return importados;
    }

    public async Task<int> ImportarProveedoresAsync(string rutaArchivo)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        using var libro = new XLWorkbook(rutaArchivo);
        var hoja = libro.Worksheet(1);
        var importados = 0;

        foreach (var fila in hoja.RowsUsed().Skip(1))
        {
            var razonSocial = fila.Cell(1).GetString().Trim();
            if (string.IsNullOrWhiteSpace(razonSocial))
            {
                continue;
            }

            db.Proveedores.Add(new Proveedor
            {
                RazonSocial = razonSocial,
                Ruc = fila.Cell(2).GetString().Trim(),
                Direccion = fila.Cell(3).GetString().Trim(),
                Telefono = fila.Cell(4).GetString().Trim()
            });
            importados++;
        }

        await db.SaveChangesAsync();
        return importados;
    }

    public async Task<int> ImportarProductosAsync(string rutaArchivo)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        // Columnas esperadas: Codigo, Nombre, PrecioCompra, PrecioVenta, StockMinimo, StockActual
        using var libro = new XLWorkbook(rutaArchivo);
        var hoja = libro.Worksheet(1);
        var importados = 0;

        foreach (var fila in hoja.RowsUsed().Skip(1))
        {
            var codigo = fila.Cell(1).GetString().Trim();
            var nombre = fila.Cell(2).GetString().Trim();
            if (string.IsNullOrWhiteSpace(codigo) || string.IsNullOrWhiteSpace(nombre))
            {
                continue;
            }

            var existente = db.Productos.Local.FirstOrDefault(p => p.Codigo == codigo)
                            ?? await db.Productos.FirstOrDefaultAsync(p => p.Codigo == codigo);
            if (existente is not null)
            {
                continue;
            }

            // Filas con números inválidos o negativos se omiten.
            if (!fila.Cell(3).TryGetValue(out decimal precioCompra) || !fila.Cell(4).TryGetValue(out decimal precioVenta) ||
                !fila.Cell(5).TryGetValue(out int stockMinimo) || !fila.Cell(6).TryGetValue(out int stockActual) ||
                precioCompra < 0 || precioVenta <= 0 || stockMinimo < 0 || stockActual < 0)
            {
                continue;
            }

            db.Productos.Add(new Producto
            {
                Codigo = codigo,
                Nombre = nombre,
                PrecioCompra = precioCompra,
                PrecioVenta = precioVenta,
                StockMinimo = stockMinimo,
                StockActual = stockActual
            });
            importados++;
        }

        await db.SaveChangesAsync();
        return importados;
    }
}
