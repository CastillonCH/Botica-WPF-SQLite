using System.Windows;
using Botica.Core.Services;

namespace Botica.App.Views;

/// <summary>Se muestra solo si la base de datos no tiene usuarios.</summary>
public partial class PrimerUsoWindow : Window
{
    private readonly AuthService _authService;
    private readonly ConfiguracionService _configuracionService;

    public PrimerUsoWindow(AuthService authService, ConfiguracionService configuracionService)
    {
        InitializeComponent();
        _authService = authService;
        _configuracionService = configuracionService;
        Loaded += (_, _) => BoticaTextBox.Focus();
    }

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        ErrorTextBlock.Text = string.Empty;
        if (string.IsNullOrWhiteSpace(BoticaTextBox.Text))
        {
            ErrorTextBlock.Text = "Escriba el nombre de la botica.";
            return;
        }

        if (ClaveBox.Password != ConfirmarBox.Password)
        {
            ErrorTextBlock.Text = "Las contraseñas no coinciden.";
            return;
        }

        CrearButton.IsEnabled = false;
        try
        {
            var error = await _authService.CrearAdministradorInicialAsync(NombreTextBox.Text, UsuarioTextBox.Text,
                ClaveBox.Password, CorreoTextBox.Text);
            if (error is not null)
            {
                ErrorTextBlock.Text = error;
                return;
            }

            var configuracion = await _configuracionService.ObtenerAsync();
            configuracion.NombreEmpresa = BoticaTextBox.Text.Trim();
            await _configuracionService.GuardarAsync(configuracion);

            MessageBox.Show(this, $"Listo. Ingrese con el usuario \"{UsuarioTextBox.Text.Trim().ToLowerInvariant()}\" y su contraseña.",
                "Botica", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        finally
        {
            CrearButton.IsEnabled = true;
        }
    }
}
