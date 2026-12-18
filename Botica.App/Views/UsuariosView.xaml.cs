using System.Windows.Controls;
using System.Windows;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class UsuariosView : UserControl
{
    private readonly UsuariosViewModel _viewModel;

    public UsuariosView(UsuariosViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.CargarCommand.ExecuteAsync(null);
    }

    private async void GuardarButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.GuardarCommand.ExecuteAsync(PasswordBox.Password);
        PasswordBox.Clear();
    }
}
