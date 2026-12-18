using System.Windows;
using System.Windows.Controls;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class VencimientosView : UserControl
{
    private readonly VencimientosViewModel _viewModel;

    public VencimientosView(VencimientosViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.CargarCommand.ExecuteAsync(null);
    }

    private async void DarDeBaja_Click(object sender, RoutedEventArgs e)
    {
        var lote = _viewModel.LoteSeleccionado;
        if (lote is not null && MessageBox.Show(Window.GetWindow(this)!,
                $"¿Retirar del stock {lote.CantidadActual} unidades de \"{lote.Producto.Nombre}\" (lote {lote.NumeroLote})?",
                "Dar de baja", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        await _viewModel.DarDeBajaCommand.ExecuteAsync(null);
    }
}
