using System.Windows;

namespace InventraAI.Desktop;

public partial class MainWindow : Window
{
    private readonly MainViewModel model = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = model;
        model.PropertyChanged += (_, args) =>
        {
            if ((string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == nameof(MainViewModel.SignedIn)) && model.SignedIn)
                Password.Clear();
        };
    }

    private void PasswordChanged(object sender, RoutedEventArgs args) => model.Password = Password.Password;
}
