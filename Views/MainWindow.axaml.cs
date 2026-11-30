using Avalonia.Controls;
using AnotherHabitTracker.ViewModels;

namespace AnotherHabitTracker.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Refresh after the app is brought back to the foreground after midnight.
        Activated += (_, _) => (DataContext as MainViewModel)?.RefreshForDateChange();
    }
}
