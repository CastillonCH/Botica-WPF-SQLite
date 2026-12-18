using System.Windows.Controls;
using System.Windows;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class InventarioView : UserControl
{
    public InventarioViewModel ViewModel { get; }

    public InventarioView(InventarioViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.BuscarCommand.ExecuteAsync(null);
    }
}
