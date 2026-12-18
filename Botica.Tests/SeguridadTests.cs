using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;

namespace Botica.Tests;

public class SeguridadTests : BaseDatosPrueba
{
    [Fact]
    public async Task Login_BloqueaTrasCincoIntentosFallidos()
    {
        var auth = new AuthService(Fabrica);
        for (var i = 0; i < 5; i++)
        {
            Assert.Null((await auth.IniciarSesionAsync("caja", "mala")).Usuario);
        }

        var (usuario, error) = await auth.IniciarSesionAsync("caja", "clave1234");

        Assert.Null(usuario);
        Assert.Contains("Espere", error);
    }

    [Fact]
    public async Task Login_CorrectoNoDistingueMayusculasEnUsuario()
    {
        var (usuario, _) = await new AuthService(Fabrica).IniciarSesionAsync("CAJA", "clave1234");
        Assert.NotNull(usuario);
    }

    [Fact]
    public async Task AdministradorInicial_SoloSiNoHayUsuarios()
    {
        var error = await new AuthService(Fabrica).CrearAdministradorInicialAsync("Dueño", "dueno", "botica2026", null);
        Assert.NotNull(error);
    }

    [Fact]
    public async Task NoSePuedeDesactivarAlUnicoAdministrador()
    {
        var servicio = new UsuarioService(Fabrica);
        var admin = new Usuario { NombreUsuario = "admin2", NombreCompleto = "Dueño", Rol = RolUsuario.Administrador };
        Assert.Null(await servicio.GuardarAsync(admin, "botica2026"));

        Assert.NotNull(await servicio.CambiarEstadoAsync(admin.Id));
    }
}
