using Mascoro.Presentation.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Mascoro.UI;

/// <summary>Datei-Auswahl, Zwischenablage und Oberflächen-Thread über Avalonia (Windows, macOS, Linux).</summary>
internal sealed class AvaloniaUiServices : IFileDialogService, IClipboardService, IUiThread
{
    private static readonly string[] Patterns =
        ["*.txt", "*.csv", "*.docx", "*.xlsx", "*.pdf", "*.rtf", "*.eml", "*.msg", "*.png", "*.jpg", "*.jpeg", "*.tif", "*.tiff"];

    private static TopLevel? Window =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public async Task<string?> PickDocumentAsync(CancellationToken cancellationToken = default)
    {
        if (Window is not { } window)
            return null;
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Dokument wählen",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Dokumente und Scans") { Patterns = Patterns }],
        });
        return files.Count == 1 ? files[0].TryGetLocalPath() : null;
    }

    /// <summary>
    /// Speichern über den System-Dialog. Geschrieben wird über den Datenstrom des Dialogs (nicht über einen Pfad) —
    /// so funktioniert es auch in abgeschotteten Umgebungen (macOS-Sandbox, Flatpak-Portale unter Linux).
    /// </summary>
    public async Task<bool> SaveTextAsync(string suggestedName, string content, CancellationToken cancellationToken = default)
    {
        if (Window is not { } window)
            return false;
        var extension = Path.GetExtension(suggestedName).TrimStart('.');
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Speichern unter",
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = [$"*.{extension}"] }],
        });
        if (file is null)
            return false;
        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        await writer.WriteAsync(content.AsMemory(), cancellationToken);
        return true;
    }

    /// <summary>
    /// Speicherort einer Sicherung. Die Sicherung wird über einen lokalen Pfad geschrieben (temporäre Datei daneben, Prüfung, dann
    /// umbenennen — nie halb). Ohne lokalen Pfad (abgeschottete Umgebung) wird abgelehnt statt still woanders gespeichert.
    /// </summary>
    public async Task<string?> PickBackupTargetAsync(string suggestedName, CancellationToken cancellationToken = default)
    {
        if (Window is not { } window)
            return null;
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Sicherung speichern unter",
            SuggestedFileName = suggestedName,
            DefaultExtension = "mascoro-backup",
            ShowOverwritePrompt = true,
            FileTypeChoices = [BackupFiles],
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickBackupFileAsync(CancellationToken cancellationToken = default)
    {
        if (Window is not { } window)
            return null;
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Sicherungsdatei wählen",
            AllowMultiple = false,
            FileTypeFilter = [BackupFiles, FilePickerFileTypes.All],
        });
        return files.Count == 1 ? files[0].TryGetLocalPath() : null;
    }

    private static readonly FilePickerFileType BackupFiles = new("Mascoro-Sicherung") { Patterns = ["*.mascoro-backup"] };

    /// <summary>Paketdatei über den Datenstrom des Dialogs lesen (Sandbox-tauglich), höchstens 1 MB + 1 Byte, damit „zu groß“ auffällt.</summary>
    public async Task<string?> OpenPackageAsync(CancellationToken cancellationToken = default)
    {
        if (Window is not { } window)
            return null;
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Paketdatei wählen",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Mascoro-Paket") { Patterns = ["*.json"] }, FilePickerFileTypes.All],
        });
        if (files.Count != 1)
            return null;
        await using var stream = await files[0].OpenReadAsync();
        var buffer = new byte[Mascoro.Application.Packages.PackageValidator.MaximumBytes + 1];
        var length = 0;
        int read;
        while (length < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken)) > 0)
            length += read;
        if (length > Mascoro.Application.Packages.PackageValidator.MaximumBytes)
            throw new ArgumentException("Die Paketdatei ist zu groß (höchstens 1 MB).");
        return System.Text.Encoding.UTF8.GetString(buffer, 0, length);
    }

    public Task SetSensitiveTextAsync(string text) =>
        Window?.Clipboard is { } clipboard ? clipboard.SetDataAsync(SensitiveClipboard.Create(text, SensitiveClipboard.Current)) : Task.CompletedTask;

    public Task SetTextAsync(string text) => Window?.Clipboard is { } clipboard ? clipboard.SetTextAsync(text) : Task.CompletedTask;

    public async Task<string?> GetTextAsync() => Window?.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null;

    public Task ClearAsync() => Window?.Clipboard is { } clipboard ? clipboard.ClearAsync() : Task.CompletedTask;

    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
