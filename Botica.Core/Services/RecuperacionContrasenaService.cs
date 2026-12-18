using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using Botica.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Botica.Core.Services;

public class RecuperacionContrasenaService
{
    private static readonly TimeSpan VigenciaCodigo = TimeSpan.FromMinutes(15);

    private readonly IDbContextFactory<BoticaDbContext> _fabrica;
    private readonly ConfiguracionService _configuracionService;

    public RecuperacionContrasenaService(IDbContextFactory<BoticaDbContext> fabrica, ConfiguracionService configuracionService)
    {
        _fabrica = fabrica;
        _configuracionService = configuracionService;
    }

    public async Task<string?> SolicitarCodigoAsync(string nombreUsuario)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario && u.Activo);

        if (usuario is null)
        {
            return "No existe un usuario activo con ese nombre de usuario.";
        }

        if (string.IsNullOrWhiteSpace(usuario.Email))
        {
            return "Este usuario no tiene un correo registrado. Pide a un administrador que te restablezca la contraseña desde el módulo Usuarios.";
        }

        var configuracion = await _configuracionService.ObtenerAsync();
        if (string.IsNullOrWhiteSpace(configuracion.SmtpHost) || string.IsNullOrWhiteSpace(configuracion.SmtpUsuario))
        {
            return "El envío de correo no está configurado. Pide a un administrador que configure el SMTP en Configuración, o que te restablezca la contraseña desde el módulo Usuarios.";
        }

        var codigo = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        usuario.CodigoRecuperacion = codigo;
        usuario.CodigoRecuperacionExpira = DateTime.Now.Add(VigenciaCodigo);
        await db.SaveChangesAsync();

        try
        {
            await EnviarCorreoAsync(configuracion, usuario.Email, codigo);
        }
        catch (Exception ex)
        {
            return $"No se pudo enviar el correo: {ex.Message}";
        }

        return null;
    }

    public async Task<string?> RestablecerConCodigoAsync(string nombreUsuario, string codigo, string nuevaContrasena)
    {
        await using var db = await _fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario && u.Activo);

        if (usuario is null || string.IsNullOrWhiteSpace(usuario.CodigoRecuperacion))
        {
            return "No hay una solicitud de recuperación vigente para este usuario.";
        }

        if (usuario.CodigoRecuperacionExpira is null || usuario.CodigoRecuperacionExpira < DateTime.Now)
        {
            return "El código expiró. Solicita uno nuevo.";
        }

        if (!string.Equals(usuario.CodigoRecuperacion, codigo?.Trim(), StringComparison.Ordinal))
        {
            return "El código ingresado no es correcto.";
        }

        var error = Reglas.Contrasenas.Validar(nuevaContrasena);
        if (error is not null)
        {
            return error;
        }

        usuario.PasswordHash = PasswordHasher.Hash(nuevaContrasena);
        usuario.CodigoRecuperacion = null;
        usuario.CodigoRecuperacionExpira = null;
        await db.SaveChangesAsync();

        return null;
    }

    private static async Task EnviarCorreoAsync(Entities.ConfiguracionSistema configuracion, string destinatario, string codigo)
    {
        using var mensaje = new MailMessage
        {
            From = new MailAddress(configuracion.SmtpUsuario!, configuracion.SmtpRemitente ?? configuracion.NombreEmpresa),
            Subject = "Código de recuperación de contraseña - Botica",
            Body = $"Tu código de recuperación es: {codigo}\n\nVence en 15 minutos. Si no solicitaste este código, ignora este mensaje.",
            IsBodyHtml = false
        };
        mensaje.To.Add(destinatario);

        using var cliente = new SmtpClient(configuracion.SmtpHost, configuracion.SmtpPuerto)
        {
            EnableSsl = configuracion.SmtpUsarSsl,
            Credentials = new NetworkCredential(configuracion.SmtpUsuario, configuracion.SmtpContrasena)
        };

        await cliente.SendMailAsync(mensaje);
    }
}
