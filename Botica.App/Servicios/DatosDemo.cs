#if DEBUG
using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Botica.App.Servicios;

/// <summary>Datos de ejemplo para la base temporal de --datos-demo (exposición y capturas).</summary>
public static class DatosDemo
{
    public const string ClaveAdmin = "admin1234";

    public static async Task SembrarAsync(IServiceProvider sp)
    {
        var fabrica = sp.GetRequiredService<IDbContextFactory<BoticaDbContext>>();
        await using var db = await fabrica.CreateDbContextAsync();
        if (await db.Usuarios.AnyAsync())
        {
            return;
        }

        db.ConfiguracionSistema.Add(new ConfiguracionSistema
        {
            NombreEmpresa = "Botica Santa Rosa",
            Ruc = "10456789123",
            Direccion = "Av. Próceres de la Independencia 1520, SJL",
            Telefono = "987 654 321"
        });

        var admin = new Usuario { NombreUsuario = "admin", NombreCompleto = "Rosa Quispe", Rol = RolUsuario.Administrador, PasswordHash = PasswordHasher.Hash(ClaveAdmin) };
        var cajero = new Usuario { NombreUsuario = "caja", NombreCompleto = "Luis Ramos", Rol = RolUsuario.Cajero, PasswordHash = PasswordHasher.Hash("caja1234") };
        db.Usuarios.AddRange(admin, cajero);

        var categorias = new[] { "Analgésicos", "Antibióticos", "Antigripales", "Vitaminas", "Dermatológicos", "Cuidado personal" }
            .Select(n => new Categoria { Nombre = n }).ToArray();
        var labs = new[] { "Medifarma", "Laboratorios Portugal", "Genfar", "Bayer", "Teva" }
            .Select(n => new Laboratorio { Nombre = n }).ToArray();
        db.Categorias.AddRange(categorias);
        db.Laboratorios.AddRange(labs);
        db.Proveedores.Add(new Proveedor { RazonSocial = "Droguería Lima Norte S.A.C.", Ruc = "20512345678", Telefono = "01 555 1234" });
        await db.SaveChangesAsync();

        var hoy = DateTime.Today;
        (string Codigo, string Nombre, string Generico, string Conc, string Pres, int Cat, int Lab, decimal Costo, decimal Precio, bool Receta, (string, int, int)[] Lotes)[] datos =
        [
            ("P0001", "Paracetamol 500 mg", "Paracetamol", "500 mg", "Tableta", 0, 0, 0.08m, 0.30m, false, [("PA2401", 400, 14), ("PA2312", 60, -1)]),
            ("P0002", "Ibuprofeno 400 mg", "Ibuprofeno", "400 mg", "Tableta", 0, 1, 0.12m, 0.50m, false, [("IB2405", 300, 20)]),
            ("P0003", "Amoxicilina 500 mg", "Amoxicilina", "500 mg", "Cápsula", 1, 2, 0.25m, 0.80m, true, [("AM2403", 200, 2)]),
            ("P0004", "Azitromicina 500 mg", "Azitromicina", "500 mg", "Tableta", 1, 4, 1.10m, 3.50m, true, [("AZ2402", 45, 9)]),
            ("P0005", "Panadol Antigripal", "Paracetamol + fenilefrina", "500 mg", "Tableta", 2, 3, 0.45m, 1.20m, false, [("PG2406", 150, 18)]),
            ("P0006", "Vitamina C 1 g efervescente", "Ácido ascórbico", "1 g", "Tableta efervescente", 3, 3, 0.60m, 1.50m, false, [("VC2404", 120, 1)]),
            ("P0007", "Clotrimazol crema 1 %", "Clotrimazol", "1 %", "Crema 20 g", 4, 1, 3.20m, 7.50m, false, [("CL2401", 25, 24)]),
            ("P0008", "Alcohol 70° 1 L", "Alcohol etílico", "70°", "Frasco 1 L", 5, 0, 4.50m, 9.00m, false, [("AL2407", 30, 30)]),
            ("P0009", "Loratadina 10 mg", "Loratadina", "10 mg", "Tableta", 2, 2, 0.10m, 0.50m, false, [("LO2402", 8, 12)]),
            ("P0010", "Omeprazol 20 mg", "Omeprazol", "20 mg", "Cápsula", 0, 4, 0.15m, 0.60m, false, [("OM2311", 40, -2), ("OM2408", 100, 16)]),
        ];

        foreach (var d in datos)
        {
            var producto = new Producto
            {
                Codigo = d.Codigo, Nombre = d.Nombre, NombreGenerico = d.Generico, Concentracion = d.Conc, Presentacion = d.Pres,
                CategoriaId = categorias[d.Cat].Id, LaboratorioId = labs[d.Lab].Id, PrecioCompra = d.Costo, PrecioVenta = d.Precio,
                RequiereReceta = d.Receta, StockMinimo = 20, CodigoBarras = "775" + d.Codigo[1..].PadLeft(10, '0')
            };
            foreach (var (numero, cantidad, meses) in d.Lotes)
            {
                producto.Lotes.Add(new Lote
                {
                    NumeroLote = numero,
                    FechaVencimiento = meses < 0 ? hoy.AddDays(meses * 20) : hoy.AddMonths(meses),
                    CantidadInicial = cantidad,
                    CantidadActual = cantidad
                });
                producto.StockActual += cantidad;
            }

            db.Productos.Add(producto);
        }

        var caja = new Caja { UsuarioAperturaId = admin.Id, MontoApertura = 100, FechaApertura = DateTime.Now.AddHours(-4) };
        db.Cajas.Add(caja);
        await db.SaveChangesAsync();

        var ventas = sp.GetRequiredService<VentaService>();
        var productos = await db.Productos.AsNoTracking().OrderBy(p => p.Codigo).ToListAsync();
        int[][] canastas = [[0, 4], [1], [5, 8, 0], [2], [6], [9, 0]];
        var metodos = new[] { MetodoPago.Efectivo, MetodoPago.Yape, MetodoPago.Efectivo, MetodoPago.Plin, MetodoPago.Efectivo, MetodoPago.Tarjeta };
        for (var i = 0; i < canastas.Length; i++)
        {
            var venta = new Venta { CajaId = caja.Id, UsuarioId = i % 2 == 0 ? admin.Id : cajero.Id, MetodoPago = metodos[i], MontoRecibido = 50 };
            foreach (var indice in canastas[i])
            {
                venta.Detalles.Add(new DetalleVenta { ProductoId = productos[indice].Id, Cantidad = 2 + i, PrecioUnitario = productos[indice].PrecioVenta });
            }

            await ventas.RegistrarVentaAsync(venta);
        }
    }
}
#endif
