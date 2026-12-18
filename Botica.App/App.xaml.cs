using System.Globalization;
using System.IO;
using System.Windows.Markup;
using System.Windows;
using System.Windows.Threading;
using Botica.App.Servicios;
using Botica.App.ViewModels;
using Botica.App.Views;
using Botica.Core.Data;
using Botica.Core.Entities;
using Botica.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Botica.App;

public partial class App : Application
{
    private static Mutex? _instancia;

    public static IServiceProvider Servicios { get; private set; } = null!;
    public static string Version => typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>Base temporal con datos de ejemplo (solo Debug, --datos-demo).</summary>
    public static bool ModoDemo { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var cultura = new CultureInfo("es-PE");
        CultureInfo.DefaultThreadCurrentCulture = cultura;
        CultureInfo.DefaultThreadCurrentUICulture = cultura;
        Thread.CurrentThread.CurrentCulture = cultura;
        Thread.CurrentThread.CurrentUICulture = cultura;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(cultura.IetfLanguageTag)));
        DispatcherUnhandledException += AlErrorNoControlado;
        TaskScheduler.UnobservedTaskException += (_, a) => { Registrar(a.Exception); a.SetObserved(); };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Registrar(a.ExceptionObject as Exception);

#if DEBUG
        ModoDemo = e.Args.Contains("--datos-demo");
#endif
        if (!ModoDemo && !TomarInstanciaUnica(esperar: e.Args.Contains("--reinicio")))
        {
            MessageBox.Show("Botica ya está abierto. Revise la barra de tareas.", "Botica",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // --carpeta-datos <ruta>: llevar el sistema en una USB o separar dos boticas en la misma PC.
        var iCarpeta = Array.IndexOf(e.Args, "--carpeta-datos");
        if (iCarpeta >= 0 && e.Args.Length > iCarpeta + 1)
        {
            BoticaDbPath.CarpetaDatos = e.Args[iCarpeta + 1];
        }
        else if (ModoDemo)
        {
            var temporal = Path.Combine(Path.GetTempPath(), "BoticaDemo");
            if (Directory.Exists(temporal))
            {
                Directory.Delete(temporal, recursive: true);
            }

            BoticaDbPath.CarpetaDatos = temporal;
        }

        var services = new ServiceCollection();
        ConfigurarServicios(services);
        Servicios = services.BuildServiceProvider();

        try
        {
            var fabrica = Servicios.GetRequiredService<IDbContextFactory<BoticaDbContext>>();
            await using (var db = await fabrica.CreateDbContextAsync())
            {
                await db.Database.MigrateAsync();
            }

            if (!ModoDemo)
            {
                _ = Servicios.GetRequiredService<BackupService>().RespaldoAutomaticoSiCorrespondeAsync();
            }
        }
        catch (Exception ex)
        {
            Registrar(ex);
            MessageBox.Show($"No se pudo abrir la base de datos:\n{ex.GetBaseException().Message}\n\nCarpeta: {BoticaDbPath.CarpetaDatos}",
                "Botica", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

#if DEBUG
        if (ModoDemo)
        {
            await DatosDemo.SembrarAsync(Servicios);
            var iCapturas = Array.IndexOf(e.Args, "--capturas");
            if (iCapturas >= 0 && e.Args.Length > iCapturas + 1)
            {
                await Capturas.GenerarAsync(e.Args[iCapturas + 1]);
                Shutdown();
                return;
            }

            if (e.Args.Contains("--entrar"))
            {
                var (admin, _) = await Servicios.GetRequiredService<AuthService>().IniciarSesionAsync("admin", DatosDemo.ClaveAdmin);
                MostrarPrincipal(admin!);
                return;
            }
        }
#endif

        if (!await Servicios.GetRequiredService<AuthService>().ExistenUsuariosAsync())
        {
            var primerUso = Servicios.GetRequiredService<PrimerUsoWindow>();
            if (primerUso.ShowDialog() != true)
            {
                Shutdown();
                return;
            }
        }

        MostrarLogin();
    }

    private static void ConfigurarServicios(ServiceCollection services)
    {
        var conexion = BoticaDbPath.GetDefaultConnectionString();
        services.AddDbContextFactory<BoticaDbContext>(options => options.UseSqlite(conexion));

        services.AddSingleton<AuthService>();
        services.AddSingleton<CategoriaService>();
        services.AddSingleton<LaboratorioService>();
        services.AddSingleton<ProductoService>();
        services.AddSingleton<CajaService>();
        services.AddSingleton<VentaService>();
        services.AddSingleton<ProveedorService>();
        services.AddSingleton<LoteService>();
        services.AddSingleton<CompraService>();
        services.AddSingleton<DashboardService>();
        services.AddSingleton<UsuarioService>();
        services.AddSingleton<BackupService>();
        services.AddSingleton<ConfiguracionService>();
        services.AddSingleton<AuditoriaService>();
        services.AddSingleton<InventarioService>();
        services.AddSingleton<ReportesService>();
        services.AddSingleton<ImportService>();
        services.AddSingleton<RecuperacionContrasenaService>();
        services.AddSingleton<TicketService>();

        services.AddTransient<LoginViewModel>();
        services.AddTransient<LoginWindow>();
        services.AddTransient<PrimerUsoWindow>();
        services.AddTransient<RecuperarContrasenaViewModel>();
        services.AddTransient<RecuperarContrasenaWindow>();
        services.AddTransient<CambiarContrasenaViewModel>();
        services.AddTransient<CambiarContrasenaWindow>();
        services.AddTransient<DashboardViewModel>();

        services.AddTransient<CategoriasViewModel>();
        services.AddTransient<CategoriasView>();
        services.AddTransient<LaboratoriosViewModel>();
        services.AddTransient<LaboratoriosView>();
        services.AddTransient<ProductosViewModel>();
        services.AddTransient<ProductosView>();
        services.AddTransient<CajaViewModel>();
        services.AddTransient<CajaView>();
        services.AddTransient<VentasViewModel>();
        services.AddTransient<VentasView>();
        services.AddTransient<ProveedoresViewModel>();
        services.AddTransient<ProveedoresView>();
        services.AddTransient<ComprasViewModel>();
        services.AddTransient<ComprasView>();
        services.AddTransient<VencimientosViewModel>();
        services.AddTransient<VencimientosView>();
        services.AddTransient<UsuariosViewModel>();
        services.AddTransient<UsuariosView>();
        services.AddTransient<BackupsViewModel>();
        services.AddTransient<BackupsView>();
        services.AddTransient<ConfiguracionViewModel>();
        services.AddTransient<ConfiguracionView>();
        services.AddTransient<AuditoriaViewModel>();
        services.AddTransient<AuditoriaView>();
        services.AddTransient<InventarioViewModel>();
        services.AddTransient<InventarioView>();
        services.AddTransient<ReportesViewModel>();
        services.AddTransient<ReportesView>();
        services.AddTransient<ImportacionViewModel>();
        services.AddTransient<ImportacionView>();
    }

    private void MostrarLogin()
    {
        var loginWindow = Servicios.GetRequiredService<LoginWindow>();
        if (loginWindow.ShowDialog() != true)
        {
            Shutdown();
            return;
        }

        MostrarPrincipal(((LoginViewModel)loginWindow.DataContext).UsuarioAutenticado!);
    }

    public MainWindow MostrarPrincipal(Usuario usuario)
    {
        var mainWindow = new MainWindow(usuario, Servicios.GetRequiredService<AuthService>(), Servicios);
        mainWindow.SesionCerrada += (_, _) => MostrarLogin();
        mainWindow.AppCerrandose += (_, _) => Shutdown();
        mainWindow.Show();
        return mainWindow;
    }

    /// <summary>Evita abrir el sistema dos veces sobre la misma base de datos.</summary>
    private static bool TomarInstanciaUnica(bool esperar)
    {
        _instancia = new Mutex(true, @"Local\Botica.Instancia", out var creada);
        if (creada)
        {
            return true;
        }

        try
        {
            // Si la instancia anterior se cerró de golpe, el mutex queda libre (abandonado).
            return _instancia.WaitOne(esperar ? TimeSpan.FromSeconds(10) : TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    /// <summary>Cierra y vuelve a abrir el programa (por ejemplo, después de restaurar un respaldo).</summary>
    public static void Reiniciar()
    {
        var exe = Environment.ProcessPath;
        _instancia?.ReleaseMutex();
        if (exe is not null)
        {
            var carpeta = BoticaDbPath.CarpetaDatos;
            System.Diagnostics.Process.Start(exe, $"--reinicio --carpeta-datos \"{carpeta}\"");
        }

        Current.Shutdown();
    }

    private static void Registrar(Exception? ex)
    {
        if (ex is null)
        {
            return;
        }

        try
        {
            File.AppendAllText(Path.Combine(BoticaDbPath.CarpetaDatos, "errores.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] v{Version} {ex}\n\n");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Sin registro: el aviso al usuario sigue mostrándose.
        }
    }

    private void AlErrorNoControlado(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Registrar(e.Exception);
        MessageBox.Show($"Ocurrió un error inesperado:\n{e.Exception.GetBaseException().Message}\n\nEl detalle quedó guardado en errores.log.",
            "Botica", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
