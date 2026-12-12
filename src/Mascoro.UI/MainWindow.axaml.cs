using Mascoro.Presentation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Mascoro.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Jede Eingabe verschiebt die automatische Sperre (15 Minuten, Phase 11).
        AddHandler(PointerMovedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnActivity(object? sender, RoutedEventArgs e) => (DataContext as AppViewModel)?.RegisterActivity();
}
