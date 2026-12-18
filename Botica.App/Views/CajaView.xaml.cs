using System.Windows.Controls;
using System.Windows;
using Botica.App.ViewModels;

namespace Botica.App.Views;

public partial class CajaView : UserControl
{
    public CajaViewModel ViewModel { get; }

    public CajaView(CajaViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.CargarCommand.ExecuteAsync(null);
    }
}
