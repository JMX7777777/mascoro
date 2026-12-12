using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Mascoro.Presentation;

namespace Mascoro.UI.Views;

/// <summary>Reicht hineingezogene Dateien an <see cref="ProtectViewModel.DropFileAsync"/> weiter (erste lokale Datei).</summary>
public partial class ProtectView : UserControl
{
    public ProtectView()
    {
        InitializeComponent();
        DragDrop.AddDropHandler(this, OnDrop);
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not ProtectViewModel vm || e.DataTransfer.TryGetFiles() is not { } files)
            return;
        if (files.Select(f => f.TryGetLocalPath()).FirstOrDefault(p => p is not null) is { } path)
            await vm.DropFileAsync(path);
    }
}
