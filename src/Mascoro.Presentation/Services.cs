using Mascoro.Application.Anonymization;
using Mascoro.Application.Audit;
using Mascoro.Application.Sessions;

namespace Mascoro.Presentation.Services
{
    /// <summary>Datei-Auswahl (Oberfläche). <c>null</c> = abgebrochen.</summary>
    public interface IFileDialogService
    {
        Task<string?> PickDocumentAsync(CancellationToken cancellationToken = default);

        /// <summary>Fragt nach dem Speicherort und schreibt den Text (UTF-8). <c>false</c> = abgebrochen.</summary>
        Task<bool> SaveTextAsync(string suggestedName, string content, CancellationToken cancellationToken = default);

        /// <summary>Speicherort für eine Sicherung (lokaler Pfad, z. B. auf einem USB-Stick). <c>null</c> = abgebrochen.</summary>
        Task<string?> PickBackupTargetAsync(string suggestedName, CancellationToken cancellationToken = default);

        /// <summary>Eine vorhandene Sicherungsdatei wählen (lokaler Pfad). <c>null</c> = abgebrochen.</summary>
        Task<string?> PickBackupFileAsync(CancellationToken cancellationToken = default);

        /// <summary>Phase 15e: Paketdatei (JSON) wählen und ihren Inhalt lesen (höchstens 1 MB). <c>null</c> = abgebrochen.</summary>
        /// <exception cref="ArgumentException">Datei zu groß.</exception>
        Task<string?> OpenPackageAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>Zwischenablage (Oberfläche).</summary>
    public interface IClipboardService
    {
        Task SetTextAsync(string text);

        /// <summary>
        /// Phase 14: Text mit Originalwerten — mit den Markierungen der Systeme, damit er nicht im Zwischenablage-Verlauf (Win+V,
        /// Klipper) landet und nicht in die Cloud-Zwischenablage hochgeladen wird.
        /// </summary>
        Task SetSensitiveTextAsync(string text);
        Task<string?> GetTextAsync();
        Task ClearAsync();
    }

    /// <summary>Bringt Arbeit auf den Oberflächen-Thread (z. B. die automatische Sperre aus einem Zeitgeber).</summary>
    public interface IUiThread
    {
        void Post(Action action);
    }

    /// <summary>Ohne Oberfläche (Tests, Container-Prüfung): keine Datei-Auswahl.</summary>
    internal sealed class NoFileDialog : IFileDialogService
    {
        public Task<string?> PickDocumentAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<bool> SaveTextAsync(string suggestedName, string content, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<string?> PickBackupTargetAsync(string suggestedName, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> PickBackupFileAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> OpenPackageAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    /// <summary>Ohne Oberfläche: Zwischenablage nur im Speicher.</summary>
    internal sealed class MemoryClipboard : IClipboardService
    {
        private string? _text;
        public Task SetTextAsync(string text) { _text = text; return Task.CompletedTask; }
        public Task SetSensitiveTextAsync(string text) => SetTextAsync(text);
        public Task<string?> GetTextAsync() => Task.FromResult(_text);
        public Task ClearAsync() { _text = null; return Task.CompletedTask; }
    }

    /// <summary>Ohne Oberfläche: sofort ausführen.</summary>
    internal sealed class ImmediateUiThread : IUiThread
    {
        public void Post(Action action) => action();
    }
}

namespace Mascoro.Presentation
{
    /// <summary>Was die Seiten des Arbeitsbereichs brauchen.</summary>
    public sealed record WorkspaceServices(
        IAuthenticationService Authentication,
        IAnonymizeDocumentUseCase Anonymize,
        IDetokenizeUseCase Detokenize,
        IAuditLogUseCase AuditLog,
        IKritisReportUseCase Reports,
        Services.IFileDialogService Files,
        Services.IClipboardService Clipboard,
        TimeProvider Clock,
        Services.IUiThread Ui,
        Core.Engines.IRecoveryEngine Recovery,
        Application.History.IHistoryRetentionUseCase Retention,
        Theming.IThemeService Theme)
    {
        /// <summary>Gelernte Begriffe (Phase 15d).</summary>
        public Application.Learning.ILearnedTermsUseCase Learning { get; init; } = new Application.Learning.LearnedTermsUseCase(TimeProvider.System);

        /// <summary>Branchenpakete und eigene Begriffe (Phase 15e).</summary>
        public Application.Packages.IDetectionSettingsUseCase Detection { get; init; } = new Application.Packages.DetectionSettingsUseCase();

        /// <summary>Sprache der Oberfläche (Phase 16).</summary>
        public ILanguageService Language { get; init; } = new MemoryLanguageService();
    }
}
