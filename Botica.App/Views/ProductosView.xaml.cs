using System.Windows.Controls;
using System.Windows;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class ProductosView : UserControl
{
    public ProductosViewModel ViewModel { get; }

    public ProductosView(ProductosViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.CargarCommand.ExecuteAsync(null);
    }
}
