using System.Windows;
using A2Ray.App.ViewModels;

namespace A2Ray.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
