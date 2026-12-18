using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Reglas;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class AuthService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public AuthService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    private const int IntentosPermitidos = 5;
    private static readonly TimeSpan TiempoBloqueo = TimeSpan.FromMinutes(2);

    public async Task<bool> ExistenUsuariosAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Usuarios.AnyAsync();
    }

    /// <summary>Primer uso: crea el administrador. Solo funciona si aún no hay usuarios.</summary>
    public async Task<string?> CrearAdministradorInicialAsync(string nombreCompleto, string nombreUsuario,
        string contrasena, string? email)
    {
        nombreUsuario = nombreUsuario?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nombreCompleto) || nombreUsuario.Length < 3)
        {
            return "Escriba su nombre y un usuario de al menos 3 letras.";
        }

        var error = Contrasenas.Validar(contrasena);
        if (error is not null)
        {
            return error;
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        if (await db.Usuarios.AnyAsync())
        {
            return "El administrador ya fue creado.";
        }

        db.Usuarios.Add(new Usuario
        {
            NombreCompleto = nombreCompleto.Trim(),
            NombreUsuario = nombreUsuario,
            PasswordHash = PasswordHasher.Hash(contrasena),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            Rol = RolUsuario.Administrador,
            Activo = true
        });
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Valida credenciales. Tras 5 intentos fallidos bloquea al usuario 2 minutos.</summary>
    public async Task<(Usuario? Usuario, string? Error)> IniciarSesionAsync(string nombreUsuario, string password)
    {
        const string incorrecto = "Usuario o contraseña incorrectos.";
        nombreUsuario = nombreUsuario?.Trim() ?? string.Empty;
        if (nombreUsuario.Length == 0 || string.IsNullOrEmpty(password))
        {
            return (null, "Ingrese usuario y contraseña.");
        }

        await using var db = await _fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.NombreUsuario.ToLower() == nombreUsuario.ToLower());
        if (usuario is null)
        {
            return (null, incorrecto);
        }

        if (usuario.BloqueadoHasta > DateTime.Now)
        {
            var segundos = (int)Math.Ceiling((usuario.BloqueadoHasta.Value - DateTime.Now).TotalSeconds);
            return (null, $"Demasiados intentos. Espere {segundos} segundos.");
        }

        if (!PasswordHasher.Verify(password, usuario.PasswordHash))
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= IntentosPermitidos)
            {
                usuario.IntentosFallidos = 0;
                usuario.BloqueadoHasta = DateTime.Now.Add(TiempoBloqueo);
            }

            await db.SaveChangesAsync();
            return (null, incorrecto);
        }

        if (!usuario.Activo)
        {
            return (null, "Este usuario está desactivado.");
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        db.HistorialAccesos.Add(new HistorialAcceso
        {
            UsuarioId = usuario.Id,
            TipoEvento = TipoEventoAcceso.Login,
            EquipoOrigen = Environment.MachineName
        });
        await db.SaveChangesAsync();

        return (usuario, null);
    }

    public async Task CerrarSesionAsync(int usuarioId)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        db.HistorialAccesos.Add(new HistorialAcceso
        {
            UsuarioId = usuarioId,
            TipoEvento = TipoEventoAcceso.Logout,
            EquipoOrigen = Environment.MachineName
        });
        await db.SaveChangesAsync();
    }

    public async Task<string?> CambiarContrasenaAsync(int usuarioId, string contrasenaActual, string contrasenaNueva)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios.FindAsync(usuarioId);
        if (usuario is null || !PasswordHasher.Verify(contrasenaActual, usuario.PasswordHash))
        {
            return "La contraseña actual es incorrecta.";
        }

        var error = Contrasenas.Validar(contrasenaNueva);
        if (error is not null)
        {
            return error;
        }

        usuario.PasswordHash = PasswordHasher.Hash(contrasenaNueva);
        await db.SaveChangesAsync();

        return null;
    }

    public async Task<List<HistorialAcceso>> ObtenerHistorialAccesosAsync(int limite = 200)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.HistorialAccesos
            .Include(h => h.Usuario)
            .OrderByDescending(h => h.FechaHora)
            .Take(limite)
            .ToListAsync();
    }
}
