using System.ComponentModel;
using System.Globalization;
using Mascoro.Presentation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Mascoro.UI;

public partial class MainWindow : Window
{
    private AppViewModel? _app;
    private CultureInfo _builtFor = Localization.Current;

    public MainWindow()
    {
        InitializeComponent();
        // Jede Eingabe verschiebt die automatische Sperre (15 Minuten, Phase 11).
        AddHandler(PointerMovedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnActivity(object? sender, RoutedEventArgs e) => (DataContext as AppViewModel)?.RegisterActivity();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_app is not null)
            _app.PropertyChanged -= OnAppChanged;
        _app = DataContext as AppViewModel;
        if (_app is not null)
            _app.PropertyChanged += OnAppChanged;
    }

    /// <summary>
    /// Phase 16: Ansichten lesen ihre Texte beim Aufbau (<c>x:Static</c>), und Avalonia verwendet gleichartige Ansichten wieder.
    /// Nach einem Sprachwechsel darum den ganzen Inhalt frisch aufbauen — sonst blieben alte Texte stehen.
    /// </summary>
    private void OnAppChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AppViewModel.Current) || Equals(_builtFor, Localization.Current))
            return;
        _builtFor = Localization.Current;
        Content = new ContentControl { [!ContentControl.ContentProperty] = new Binding(nameof(AppViewModel.Current)) };
    }
}
