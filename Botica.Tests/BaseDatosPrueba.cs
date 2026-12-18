using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Botica.Tests;

/// <summary>Base SQLite en memoria con las migraciones reales, un usuario y una caja abierta.</summary>
public abstract class BaseDatosPrueba : IAsyncLifetime
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    protected IDbContextFactory<BoticaDbContext> Fabrica { get; private set; } = null!;
    protected int UsuarioId { get; private set; }
    protected int CajaId { get; private set; }

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<BoticaDbContext>().UseSqlite(_conexion).Options;
        Fabrica = new FabricaPrueba(opciones);

        await using var db = await Fabrica.CreateDbContextAsync();
        await db.Database.MigrateAsync();

        var usuario = new Usuario { NombreUsuario = "caja", NombreCompleto = "Cajera", PasswordHash = PasswordHasher.Hash("clave1234"), Rol = RolUsuario.Cajero };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        UsuarioId = usuario.Id;

        var caja = new Caja { UsuarioAperturaId = usuario.Id, MontoApertura = 50 };
        db.Cajas.Add(caja);
        await db.SaveChangesAsync();
        CajaId = caja.Id;
    }

    public Task DisposeAsync() => _conexion.DisposeAsync().AsTask();

    protected AuditoriaService Auditoria() => new(Fabrica);
    protected VentaService Ventas() => new(Fabrica, Auditoria());
    protected CompraService Compras() => new(Fabrica);
    protected InventarioService Inventario() => new(Fabrica, Auditoria());

    protected async Task<Producto> CrearProductoAsync(string codigo = "P001", int stock = 0, decimal precio = 2.50m)
    {
        await using var db = await Fabrica.CreateDbContextAsync();
        var producto = new Producto { Codigo = codigo, Nombre = "Paracetamol 500 mg", PrecioVenta = precio, PrecioCompra = 1, StockActual = stock };
        db.Productos.Add(producto);
        await db.SaveChangesAsync();
        return producto;
    }

    protected async Task<int> CrearProveedorAsync()
    {
        await using var db = await Fabrica.CreateDbContextAsync();
        var proveedor = new Proveedor { RazonSocial = "Droguería Lima SAC", Ruc = "20123456789" };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();
        return proveedor.Id;
    }

    /// <summary>Inserta un lote directamente (permite lotes ya vencidos para las pruebas).</summary>
    protected async Task<Lote> CrearLoteAsync(int productoId, string numero, DateTime vence, int cantidad)
    {
        await using var db = await Fabrica.CreateDbContextAsync();
        var lote = new Lote { ProductoId = productoId, NumeroLote = numero, FechaVencimiento = vence, CantidadInicial = cantidad, CantidadActual = cantidad };
        db.Lotes.Add(lote);
        var producto = await db.Productos.FindAsync(productoId);
        producto!.StockActual += cantidad;
        await db.SaveChangesAsync();
        return lote;
    }

    protected Venta NuevaVenta(int productoId, int cantidad, decimal precio = 2.50m, decimal recibido = 100) => new()
    {
        CajaId = CajaId,
        UsuarioId = UsuarioId,
        MetodoPago = MetodoPago.Efectivo,
        MontoRecibido = recibido,
        Detalles = { new DetalleVenta { ProductoId = productoId, Cantidad = cantidad, PrecioUnitario = precio } }
    };

    protected async Task<T> LeerAsync<T>(Func<BoticaDbContext, Task<T>> consulta)
    {
        await using var db = await Fabrica.CreateDbContextAsync();
        return await consulta(db);
    }

    private sealed class FabricaPrueba(DbContextOptions<BoticaDbContext> opciones) : IDbContextFactory<BoticaDbContext>
    {
        public BoticaDbContext CreateDbContext() => new(opciones);
    }
}
