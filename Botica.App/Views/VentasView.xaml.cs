using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class VentasView : UserControl
{
    public VentasViewModel ViewModel { get; }

    public VentasView(VentasViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) =>
        {
            await viewModel.CargarCommand.ExecuteAsync(null);
            Buscador.Focus();
        };
        PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.F9)
            {
                e.Handled = true;
                await viewModel.ConfirmarVentaCommand.ExecuteAsync(null);
                Buscador.Focus();
            }
        };
    }

    private async void Buscador_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await ViewModel.BuscarCommand.ExecuteAsync(null);
            if (ViewModel.ResultadosBusqueda.Count > 1)
            {
                Resultados.Focus();
            }
        }
        else if (e.Key == Key.Down && ViewModel.ResultadosBusqueda.Count > 0)
        {
            e.Handled = true;
            Resultados.Focus();
        }
    }

    private void Resultados_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Agregar_Click(sender, e);
        }
    }

    private void Agregar_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.AgregarAlCarritoCommand.Execute(null);
        Buscador.SelectAll();
        Buscador.Focus();
    }

    private void NuevaVenta_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.NuevaVentaCommand.Execute(null);
        Buscador.Focus();
    }

    private async void Anular_Click(object sender, RoutedEventArgs e)
    {
        var venta = ViewModel.VentaSeleccionadaHistorial;
        if (venta is null)
        {
            await ViewModel.AnularVentaCommand.ExecuteAsync(null);
            return;
        }

        var respuesta = MessageBox.Show(Window.GetWindow(this)!,
            $"¿Anular la venta {venta.Serie}-{venta.Numero:D6} por S/ {venta.Total:N2}?\nEl stock volverá al inventario.",
            "Anular venta", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (respuesta == MessageBoxResult.Yes)
        {
            await ViewModel.AnularVentaCommand.ExecuteAsync(null);
        }
    }

    private void SeleccionarTodo(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox caja)
        {
            caja.SelectAll();
        }
    }
}
