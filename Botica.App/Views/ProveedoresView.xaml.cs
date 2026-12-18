using System.Windows.Controls;
using System.Windows;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class ProveedoresView : UserControl
{
    public ProveedoresView(ProveedoresViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.CargarCommand.ExecuteAsync(null);
    }
}
