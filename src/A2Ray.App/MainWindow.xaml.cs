using System.Windows;
using A2Ray.App.ViewModels;

namespace A2Ray.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
