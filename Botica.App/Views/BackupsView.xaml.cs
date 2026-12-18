using System.Windows;
using System.Windows.Controls;
using Botica.App.ViewModels;
using Microsoft.Win32;

namespace Botica.App.Views;

public partial class BackupsView : UserControl
{
    private readonly BackupsViewModel _viewModel;

    public BackupsView(BackupsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.CargarCommand.Execute(null);
    }

    private void Copiar_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFolderDialog { Title = "Carpeta donde copiar el respaldo (por ejemplo una USB)" };
        if (dialogo.ShowDialog() == true)
        {
            _viewModel.CopiarA(dialogo.FolderName);
        }
    }

    private async void Restaurar_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.RespaldoSeleccionado is null)
        {
            MessageBox.Show(Window.GetWindow(this)!, "Seleccione un respaldo de la lista.", "Restaurar respaldo");
            return;
        }

        await RestaurarAsync(_viewModel.RespaldoSeleccionado.Ruta, _viewModel.RespaldoSeleccionado.Fecha.ToString("dd/MM/yyyy HH:mm"));
    }

    private async void RestaurarArchivo_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFileDialog { Filter = "Respaldo de Botica (*.db)|*.db", Title = "Elegir respaldo" };
        if (dialogo.ShowDialog() == true)
        {
            await RestaurarAsync(dialogo.FileName, System.IO.Path.GetFileName(dialogo.FileName));
        }
    }

    private async Task RestaurarAsync(string ruta, string descripcion)
    {
        var respuesta = MessageBox.Show(Window.GetWindow(this)!,
            $"Se reemplazarán TODOS los datos actuales por los del respaldo {descripcion}.\n\n¿Desea continuar?",
            "Confirmar restauración", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (respuesta != MessageBoxResult.Yes)
        {
            return;
        }

        if (await _viewModel.RestaurarAsync(ruta))
        {
            MessageBox.Show(Window.GetWindow(this)!, "Respaldo restaurado. El sistema se reiniciará.", "Restaurar respaldo",
                MessageBoxButton.OK, MessageBoxImage.Information);
            App.Reiniciar();
        }
    }
}
