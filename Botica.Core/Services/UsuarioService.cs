using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Reglas;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class UsuarioService
{
    private readonly IDbContextFactory<BoticaDbContext> _fabrica;

    public UsuarioService(IDbContextFactory<BoticaDbContext> fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<List<Usuario>> ObtenerTodosAsync()
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        return await db.Usuarios.OrderBy(u => u.NombreCompleto).ToListAsync();
    }

    public async Task<string?> GuardarAsync(Usuario usuario, string? nuevaContrasena)
    {
        usuario.NombreUsuario = usuario.NombreUsuario?.Trim().ToLowerInvariant() ?? string.Empty;
        usuario.NombreCompleto = usuario.NombreCompleto?.Trim() ?? string.Empty;
        usuario.Email = string.IsNullOrWhiteSpace(usuario.Email) ? null : usuario.Email.Trim();

        if (usuario.NombreUsuario.Length < 3 || usuario.NombreCompleto.Length == 0)
        {
            return "Escriba el nombre completo y un usuario de al menos 3 letras.";
        }

        if (usuario.Id == 0 || !string.IsNullOrEmpty(nuevaContrasena))
        {
            var error = Contrasenas.Validar(nuevaContrasena);
            if (error is not null)
            {
                return usuario.Id == 0 && string.IsNullOrEmpty(nuevaContrasena)
                    ? "La contraseña es obligatoria para un usuario nuevo."
                    : error;
            }
        }

        await using var db = await _fabrica.CreateDbContextAsync();

        if (await db.Usuarios.AnyAsync(u => u.Id != usuario.Id && u.NombreUsuario.ToLower() == usuario.NombreUsuario))
        {
            return "Ya existe un usuario con ese nombre de usuario.";
        }

        if (usuario.Id == 0)
        {
            usuario.PasswordHash = PasswordHasher.Hash(nuevaContrasena!);
            db.Usuarios.Add(usuario);
        }
        else
        {
            var actual = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == usuario.Id);
            if (actual is null)
            {
                return "El usuario ya no existe.";
            }

            if (actual.Rol == RolUsuario.Administrador && usuario.Rol != RolUsuario.Administrador &&
                !await HayOtroAdministradorActivoAsync(db, usuario.Id))
            {
                return "Debe quedar al menos un administrador activo.";
            }

            actual.NombreUsuario = usuario.NombreUsuario;
            actual.NombreCompleto = usuario.NombreCompleto;
            actual.Email = usuario.Email;
            actual.Rol = usuario.Rol;
            if (!string.IsNullOrEmpty(nuevaContrasena))
            {
                actual.PasswordHash = PasswordHasher.Hash(nuevaContrasena);
                actual.IntentosFallidos = 0;
                actual.BloqueadoHasta = null;
            }
        }

        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> CambiarEstadoAsync(int id)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null)
        {
            return null;
        }

        if (usuario.Activo && usuario.Rol == RolUsuario.Administrador && !await HayOtroAdministradorActivoAsync(db, id))
        {
            return "No puede desactivar al único administrador activo.";
        }

        usuario.Activo = !usuario.Activo;
        await db.SaveChangesAsync();
        return null;
    }

    private static Task<bool> HayOtroAdministradorActivoAsync(BoticaDbContext db, int excluirId) =>
        db.Usuarios.AnyAsync(u => u.Id != excluirId && u.Activo && u.Rol == RolUsuario.Administrador);
}
