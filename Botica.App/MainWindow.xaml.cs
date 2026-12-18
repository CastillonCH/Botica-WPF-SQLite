using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Botica.App.ViewModels;
using Botica.App.Views;
using Botica.Core.Entities;
using Botica.Core.Enums;
using Botica.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Botica.App;

public partial class MainWindow : Window
{
    private static readonly CultureInfo CulturaFechaHora = new("es-PE");

    private readonly Usuario _usuario;
    private readonly AuthService _authService;
    private readonly IServiceProvider _serviceProvider;
    private readonly DashboardViewModel _dashboardViewModel;
    private readonly DispatcherTimer _relojTimer;
    private readonly Dictionary<RadioButton, Modulo> _modulos = new();
    private bool _cerrandoSesion;

    public event EventHandler? SesionCerrada;
    public event EventHandler? AppCerrandose;

    private sealed record Modulo(string Titulo, string Subtitulo, Func<FrameworkElement>? Crear, RolUsuario[] Roles);

    public MainWindow(Usuario usuario, AuthService authService, IServiceProvider serviceProvider)
    {
        InitializeComponent();

        _usuario = usuario;
        _authService = authService;
        _serviceProvider = serviceProvider;
        UsuarioConectadoTextBlock.Text = $"{_usuario.NombreCompleto} ({NombreRol(_usuario.Rol)})";
        InicialUsuarioTextBlock.Text = _usuario.NombreCompleto.Length > 0
            ? _usuario.NombreCompleto[..1].ToUpperInvariant()
            : "?";
        VersionTextBlock.Text = $"Versión {App.Version}";

        _dashboardViewModel = _serviceProvider.GetRequiredService<DashboardViewModel>();
        DashboardScrollViewer.DataContext = _dashboardViewModel;

        RegistrarModulos();
        AplicarPermisos();

        ActualizarRelojEncabezado();
        _relojTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _relojTimer.Tick += (_, _) => ActualizarRelojEncabezado();
        _relojTimer.Start();

        Closed += MainWindow_Closed;
        Closed += (_, _) => _relojTimer.Stop();
        PreviewKeyDown += AtajosTeclado;
        Loaded += (_, _) => MenuInicio.IsChecked = true;
    }

    private void RegistrarModulos()
    {
        var todos = Enum.GetValues<RolUsuario>();
        RolUsuario[] admin = [RolUsuario.Administrador];
        RolUsuario[] mostrador = [RolUsuario.Administrador, RolUsuario.Farmaceutico, RolUsuario.Cajero];
        RolUsuario[] almacen = [RolUsuario.Administrador, RolUsuario.Farmaceutico, RolUsuario.Almacenero];
        RolUsuario[] gestion = [RolUsuario.Administrador, RolUsuario.Farmaceutico];

        Agregar(MenuInicio, "Resumen general", "Un vistazo rápido al estado de tu botica", null, todos);
        Agregar(MenuVentas, "Ventas", "Busca por nombre, genérico o código de barras y cobra", CrearPagina<VentasView>, mostrador);
        Agregar(MenuCaja, "Caja", "Apertura, ingresos, egresos y cierre del día", CrearPagina<CajaView>, mostrador);
        Agregar(MenuCompras, "Compras", "Ingreso de mercadería por lote y vencimiento", CrearPagina<ComprasView>, almacen);
        Agregar(MenuInventario, "Inventario", "Kardex por producto y ajustes de stock", CrearPagina<InventarioView>, almacen);
        Agregar(MenuVencimientos, "Vencimientos", "Lotes vencidos y próximos a vencer", CrearPagina<VencimientosView>, todos);
        Agregar(MenuReportes, "Reportes", "Ventas, compras, ganancias y stock", CrearPagina<ReportesView>, gestion);
        Agregar(MenuProductos, "Productos", "Catálogo de medicamentos y productos", CrearPagina<ProductosView>, almacen);
        Agregar(MenuCategorias, "Categorías", "Agrupa tus productos", CrearPagina<CategoriasView>, almacen);
        Agregar(MenuLaboratorios, "Laboratorios", "Fabricantes de los productos", CrearPagina<LaboratoriosView>, almacen);
        Agregar(MenuProveedores, "Proveedores", "Droguerías y distribuidores", CrearPagina<ProveedoresView>, almacen);
        Agregar(MenuUsuarios, "Usuarios", "Cuentas y roles del personal", CrearPagina<UsuariosView>, admin);
        Agregar(MenuRespaldos, "Respaldos", "Copias de seguridad de la base de datos", CrearPagina<BackupsView>, admin);
        Agregar(MenuConfiguracion, "Configuración", "Datos de la botica, ticket y correo", CrearPagina<ConfiguracionView>, admin);
        Agregar(MenuAuditoria, "Auditoría", "Historial de cambios y accesos", CrearPagina<AuditoriaView>, admin);
        Agregar(MenuImportacion, "Importación", "Carga masiva desde Excel", CrearPagina<ImportacionView>, admin);
    }

    private void Agregar(RadioButton boton, string titulo, string subtitulo, Func<FrameworkElement>? crear, RolUsuario[] roles)
    {
        _modulos[boton] = new Modulo(titulo, subtitulo, crear, roles);
        boton.Checked += (_, _) => Navegar(boton);
    }

    private FrameworkElement CrearPagina<T>() where T : FrameworkElement
    {
        var vista = _serviceProvider.GetRequiredService<T>();
        if (vista.DataContext is IRequiereUsuario conUsuario)
        {
            conUsuario.EstablecerUsuario(_usuario.Id);
        }

        return vista;
    }

    private void AplicarPermisos()
    {
        foreach (var (boton, modulo) in _modulos)
        {
            boton.Visibility = modulo.Roles.Contains(_usuario.Rol) ? Visibility.Visible : Visibility.Collapsed;
        }

        OperacionesLabel.Visibility = Visible(MenuVentas, MenuCaja, MenuCompras, MenuInventario, MenuVencimientos, MenuReportes);
        CatalogoLabel.Visibility = Visible(MenuProductos, MenuCategorias, MenuLaboratorios, MenuProveedores);
        AdministracionLabel.Visibility = Visible(MenuUsuarios, MenuRespaldos, MenuConfiguracion, MenuAuditoria, MenuImportacion);
    }

    private static Visibility Visible(params RadioButton[] botones) =>
        botones.Any(b => b.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Abre un módulo dentro de la ventana principal (cada vez con datos frescos).</summary>
    public void Navegar(RadioButton boton)
    {
        var modulo = _modulos[boton];
        if (!modulo.Roles.Contains(_usuario.Rol))
        {
            return;
        }

        if (!boton.IsChecked.GetValueOrDefault())
        {
            boton.IsChecked = true;
            return;
        }

        TituloPagina.Text = modulo.Titulo;
        SubtituloPagina.Text = modulo.Subtitulo;

        if (modulo.Crear is null)
        {
            Pagina.Content = null;
            Pagina.Visibility = Visibility.Collapsed;
            DashboardScrollViewer.Visibility = Visibility.Visible;
            _ = _dashboardViewModel.CargarCommand.ExecuteAsync(null);
            return;
        }

        DashboardScrollViewer.Visibility = Visibility.Collapsed;
        Pagina.Visibility = Visibility.Visible;
        Pagina.Content = modulo.Crear();
    }

    private void AtajosTeclado(object sender, KeyEventArgs e)
    {
        var destino = e.Key switch
        {
            Key.F1 => MenuInicio,
            Key.F2 => MenuVentas,
            Key.F3 => MenuCaja,
            Key.F4 => MenuProductos,
            _ => null
        };

        if (destino is not null && destino.Visibility == Visibility.Visible)
        {
            Navegar(destino);
            e.Handled = true;
        }
    }

    public static string NombreRol(RolUsuario rol) => rol switch
    {
        RolUsuario.Administrador => "Administrador",
        RolUsuario.Farmaceutico => "Químico farmacéutico",
        RolUsuario.Cajero => "Cajero",
        RolUsuario.Almacenero => "Almacenero",
        _ => rol.ToString()
    };

    private void ActualizarRelojEncabezado()
    {
        var ahora = DateTime.Now;
        var fecha = ahora.ToString("dddd, d 'de' MMMM 'de' yyyy", CulturaFechaHora);
        FechaTextBlock.Text = char.ToUpper(fecha[0], CulturaFechaHora) + fecha[1..];
        HoraTextBlock.Text = ahora.ToString("HH:mm:ss", CulturaFechaHora);
    }

    private async void CerrarSesionButton_Click(object sender, RoutedEventArgs e)
    {
        await _authService.CerrarSesionAsync(_usuario.Id);
        _cerrandoSesion = true;
        Close();
    }

    private void CambiarContrasenaButton_Click(object sender, RoutedEventArgs e)
    {
        var ventana = _serviceProvider.GetRequiredService<CambiarContrasenaWindow>();
        ((CambiarContrasenaViewModel)ventana.DataContext).EstablecerUsuario(_usuario.Id);
        ventana.Owner = this;
        ventana.ShowDialog();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        if (_cerrandoSesion)
        {
            SesionCerrada?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            AppCerrandose?.Invoke(this, EventArgs.Empty);
        }
    }
}
