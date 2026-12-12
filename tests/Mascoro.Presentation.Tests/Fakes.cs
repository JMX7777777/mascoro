using Mascoro.Application.Anonymization;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Presentation.Services;

namespace Mascoro.Presentation.Tests;

/// <summary>Anmeldung im Speicher: Konten = Name → (Passwort, Rolle).</summary>
internal sealed class FakeAuth : IAuthenticationService
{
    public Dictionary<string, (string Password, UserRole Role)> Accounts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<FakeSession> Sessions { get; } = [];
    public int FailedAttempts { get; set; }
    public (NewAccount Admin, NewAccount Operator)? SetUpWith { get; private set; }

    public bool IsSetUp => Accounts.Count > 0;

    public IReadOnlyCollection<string>? SetUpPackages { get; private set; }

    public Task SetUpAsync(NewAccount admin, NewAccount @operator, IReadOnlyCollection<string>? packages = null, CancellationToken cancellationToken = default)
    {
        if (admin.Password.Length < NewAccount.MinimumPasswordLength)
            throw new ArgumentException("Das Passwort muss mindestens 12 Zeichen haben.");
        SetUpWith = (admin, @operator);
        SetUpPackages = packages;
        Accounts[admin.UserName] = (admin.Password, UserRole.Admin);
        Accounts[@operator.UserName] = (@operator.Password, UserRole.Operator);
        return Task.CompletedTask;
    }

    public Task<IUserSession> SignInAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        if (!Accounts.TryGetValue(userName, out var account) || account.Password != password)
            throw new VaultException("Benutzername oder Passwort falsch.");
        var session = new FakeSession(new CurrentUser(userName, account.Role), this) { FailedAttemptsSinceLastSignIn = FailedAttempts };
        Sessions.Add(session);
        return Task.FromResult<IUserSession>(session);
    }
}

/// <summary>Sitzung im Speicher (Audit, Verlauf, Konten).</summary>
internal sealed class FakeSession(CurrentUser user, FakeAuth auth) : IUserSession, IAuditRepository, IHistoryRepository, IAccountAdministration
{
    public CurrentUser User { get; } = user;
    public int FailedAttemptsSinceLastSignIn { get; init; }
    public bool Disposed { get; private set; }
    public List<AuditEntry> AuditEntries { get; } = [];
    public List<(HistoryEntry Entry, string Text)> HistoryItems { get; } = [];
    public List<(NewAccount Account, UserRole Role, IUserSession? Witness)> Created { get; } = [];
    public List<string> Deleted { get; } = [];
    public List<(string Current, string New)> PasswordChanges { get; } = [];

    public ITokenEngine Tokens => throw new NotSupportedException();
    public IVaultRepository Vault => throw new NotSupportedException();
    public IAuditRepository Audit => Alive(this);
    public IHistoryRepository History => Alive(this);
    public FakeLearnedTerms Learned { get; } = new();
    public ILearnedTermsRepository LearnedTerms => Alive(Learned);
    public FakeDetectionSettings Detection { get; } = new();
    public IDetectionSettingsRepository DetectionSettings => Alive(Detection);
    public IAccountAdministration Accounts => Alive(this);
    public void Dispose() => Disposed = true;

    private T Alive<T>(T value)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        return value;
    }

    // Audit
    public Task<AuditEntry> AppendAsync(AuditEventType eventType, string userId, Guid? documentId, string details, CancellationToken cancellationToken = default)
    {
        var entry = new AuditEntry(Guid.NewGuid(), DateTimeOffset.UtcNow, eventType, userId, documentId, details, null, "h");
        AuditEntries.Add(entry);
        return Task.FromResult(entry);
    }
    public Task<IReadOnlyList<AuditEntry>> GetEntriesForDocumentAsync(Guid documentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<AuditEntry>> GetEntriesForPeriodAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<bool> VerifyChainIntegrityAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    // Verlauf
    public Task AddAsync(Guid documentId, string userName, ProcessingMode mode, int placeholderCount, double risk, string anonymizedText, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public Task<IReadOnlyList<HistoryEntry>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<HistoryEntry>>(HistoryItems.Select(h => h.Entry).ToList());
    public Task<string> GetTextAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(HistoryItems.Single(h => h.Entry.DocumentId == documentId).Text);
    public Task RemoveAsync(Guid documentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public int RetentionDays { get; set; } = HistoryRetention.DefaultDays;
    public Task<int> GetRetentionDaysAsync(CancellationToken cancellationToken = default) => Task.FromResult(RetentionDays);
    public Task SetRetentionDaysAsync(int days, CancellationToken cancellationToken = default)
    {
        RetentionDays = days;
        return Task.CompletedTask;
    }
    public Task<int> RemoveReleasedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default) => Task.FromResult(0);

    public void AddHistory(string text, ProcessingMode mode = ProcessingMode.Standard)
    {
        var id = Guid.CreateVersion7();
        HistoryItems.Insert(0, (new HistoryEntry(id, DateTimeOffset.UtcNow, "op.yilmaz", mode, 2, 0.0, text.Length > 20 ? text[..20] + "…" : text), text));
    }

    // Konten
    Task<IReadOnlyList<AccountInfo>> IAccountAdministration.ListAsync(CancellationToken cancellationToken)
    {
        if (User.Role != UserRole.Admin)
            throw new UnauthorizedAccessException("Nur ein Admin darf Konten verwalten.");
        return Task.FromResult<IReadOnlyList<AccountInfo>>(auth.Accounts.Select(a => new AccountInfo(a.Key, a.Value.Role, DateTimeOffset.UnixEpoch)).ToList());
    }

    public Task CreateAsync(NewAccount account, UserRole role, IUserSession? witness = null, CancellationToken cancellationToken = default)
    {
        if (role == UserRole.Operator && witness?.User.Role != UserRole.Operator)
            throw new UnauthorizedAccessException("Ein neues Operator-Konto braucht einen angemeldeten Operator als Zeugen.");
        Created.Add((account, role, witness));
        auth.Accounts[account.UserName] = (account.Password, role);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string userName, CancellationToken cancellationToken = default)
    {
        Deleted.Add(userName);
        auth.Accounts.Remove(userName);
        return Task.CompletedTask;
    }

    public Task ChangeOwnPasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        if (auth.Accounts[User.UserName].Password != currentPassword)
            throw new VaultException("Das aktuelle Passwort ist falsch.");
        PasswordChanges.Add((currentPassword, newPassword));
        return Task.CompletedTask;
    }

    // Notfallschlüssel
    public DateTimeOffset? RecoveryKeyCreated { get; set; }
    public RecoveryKeyParts NextRecoveryKey { get; set; } = new("AAAAA-BBBBB", "CCCCC-DDDDD");
    public List<IUserSession> RecoveryKeyWitnesses { get; } = [];
    public List<(NewAccount Account, string Part1, string Part2)> Rescued { get; } = [];

    public Task<RecoveryKeyParts> CreateRecoveryKeyAsync(IUserSession witness, CancellationToken cancellationToken = default)
    {
        if (User.Role != UserRole.Admin || witness.User.Role != UserRole.Operator)
            throw new UnauthorizedAccessException("Den Notfallschlüssel kann ein Admin nur zusammen mit einem angemeldeten Operator erstellen.");
        RecoveryKeyWitnesses.Add(witness);
        RecoveryKeyCreated = new DateTimeOffset(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);
        return Task.FromResult(NextRecoveryKey);
    }

    public Task<DateTimeOffset?> GetRecoveryKeyCreatedAsync(CancellationToken cancellationToken = default) => Task.FromResult(RecoveryKeyCreated);

    public Task CreateOperatorWithRecoveryKeyAsync(NewAccount account, string part1, string part2, CancellationToken cancellationToken = default)
    {
        if (part1 != NextRecoveryKey.Part1)
            throw new ArgumentException("Teil 1 ist falsch abgetippt (Prüfsumme stimmt nicht).", nameof(part1));
        Rescued.Add((account, part1, part2));
        auth.Accounts[account.UserName] = (account.Password, UserRole.Operator);
        return Task.CompletedTask;
    }
}

internal sealed class FakeAnonymize : IAnonymizeDocumentUseCase
{
    public List<AnonymizationRequest> Requests { get; } = [];
    public Queue<Func<AnonymizationRequest, AnonymizationResult>> Results { get; } = new();

    public Task<AnonymizationResult> ExecuteAsync(AnonymizationRequest request, IUserSession session, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return Task.FromResult(Results.Dequeue()(request));
    }
}

internal sealed class FakeDetokenize : IDetokenizeUseCase
{
    public List<(string Text, Guid? Document)> Calls { get; } = [];
    public Func<string, Guid?, DetokenizationResult> Result { get; set; } = (t, d) => new DetokenizationResult(d ?? Guid.Empty, t.Replace("[Person 1 · K7Q2]", "Petra Wollny", StringComparison.Ordinal), 1);

    public Task<DetokenizationResult> ExecuteAsync(string aiAnswer, Guid? documentId, IUserSession session, CancellationToken cancellationToken = default)
    {
        Calls.Add((aiAnswer, documentId));
        return Task.FromResult(Result(aiAnswer, documentId));
    }
}

internal sealed class FakeDialogs : IFileDialogService, IClipboardService
{
    public string? NextFile { get; set; }
    public string? Clipboard { get; set; }
    /// <summary>Phase 14: zuletzt als vertraulich kopiert (nicht in den Zwischenablage-Verlauf, nicht in die Cloud).</summary>
    public bool ClipboardSensitive { get; set; }
    public bool AcceptSave { get; set; } = true;
    public List<(string SuggestedName, string Content)> Saved { get; } = [];

    public Task<string?> PickDocumentAsync(CancellationToken cancellationToken = default) => Task.FromResult(NextFile);
    public Task<bool> SaveTextAsync(string suggestedName, string content, CancellationToken cancellationToken = default)
    {
        if (AcceptSave)
            Saved.Add((suggestedName, content));
        return Task.FromResult(AcceptSave);
    }
    public string? NextBackupTarget { get; set; }
    public string? NextBackupFile { get; set; }
    public List<string> SuggestedBackupNames { get; } = [];
    public Task<string?> PickBackupTargetAsync(string suggestedName, CancellationToken cancellationToken = default)
    {
        SuggestedBackupNames.Add(suggestedName);
        return Task.FromResult(NextBackupTarget);
    }
    public Task<string?> PickBackupFileAsync(CancellationToken cancellationToken = default) => Task.FromResult(NextBackupFile);
    public string? NextPackage { get; set; }
    public Task<string?> OpenPackageAsync(CancellationToken cancellationToken = default) => Task.FromResult(NextPackage);
    public Task SetTextAsync(string text) { Clipboard = text; ClipboardSensitive = false; return Task.CompletedTask; }
    public Task SetSensitiveTextAsync(string text) { Clipboard = text; ClipboardSensitive = true; return Task.CompletedTask; }
    public Task<string?> GetTextAsync() => Task.FromResult(Clipboard);
    public Task ClearAsync() { Clipboard = null; return Task.CompletedTask; }
}

/// <summary>Audit-Log + Bericht: merkt sich die Aufrufe, liefert vorbereitete Ergebnisse.</summary>
internal sealed class FakeAuditLog : Mascoro.Application.Audit.IAuditLogUseCase, Mascoro.Application.Audit.IKritisReportUseCase
{
    public List<(DateTimeOffset From, DateTimeOffset To)> Loads { get; } = [];
    public List<(DateTimeOffset From, DateTimeOffset To)> Exports { get; } = [];
    public List<(DateTimeOffset From, DateTimeOffset To, Mascoro.Application.Audit.AuditAnchor? Earlier)> Reports { get; } = [];
    public List<AuditEntry> Entries { get; } = [];
    public bool ChainIntact { get; set; } = true;
    public Mascoro.Application.Audit.AuditAnchor? Anchor { get; set; } = new(7, new string('a', 64));
    public Mascoro.Application.Audit.AnchorCheck EarlierCheck { get; set; } = Mascoro.Application.Audit.AnchorCheck.Confirmed;
    public Exception? Failure { get; set; }

    public Task<Mascoro.Application.Audit.AuditLogPage> LoadAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        Loads.Add((from, to));
        return Failure is null ? Task.FromResult(new Mascoro.Application.Audit.AuditLogPage(Entries.ToList(), ChainIntact, Anchor)) : Task.FromException<Mascoro.Application.Audit.AuditLogPage>(Failure);
    }

    public Task<string> ExportCsvAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        Exports.Add((from, to));
        return Task.FromResult("Zeitpunkt (UTC);Ereignis");
    }

    public Task<Mascoro.Application.Audit.AnchorCheck> CheckAnchorAsync(IUserSession session, Mascoro.Application.Audit.AuditAnchor? earlier, CancellationToken cancellationToken = default) =>
        Task.FromResult(EarlierCheck);

    public Task<Mascoro.Application.Audit.KritisReport> CreateAsync(IUserSession session, DateTimeOffset from, DateTimeOffset to, Mascoro.Application.Audit.AuditAnchor? earlier,
        CancellationToken cancellationToken = default)
    {
        Reports.Add((from, to, earlier));
        var modes = Enum.GetValues<ProcessingMode>().ToDictionary(m => m, _ => 0);
        var figures = new Mascoro.Application.Audit.KritisFigures(0, modes, 0, modes, 0, 0, null, null, [], 0, 0, 0, 0, 0, 0, 0, 0);
        return Task.FromResult(new Mascoro.Application.Audit.KritisReport(from, to, DateTimeOffset.UnixEpoch, 0, ChainIntact, Anchor,
            earlier is null ? Mascoro.Application.Audit.AnchorCheck.NotGiven : EarlierCheck, figures));
    }
}

/// <summary>Führt alles sofort aus (statt über den Oberflächen-Thread).</summary>
internal sealed class ImmediateUiThread : IUiThread
{
    public void Post(Action action) => action();
}

/// <summary>Sicherung/Wiederherstellung: merkt sich die Aufrufe, liefert einen vorbereiteten Beleg oder einen Fehler.</summary>
internal sealed class FakeRecovery : IRecoveryEngine
{
    public List<(string Path, Credential Admin)> Backups { get; } = [];
    public List<(string Path, Credential Admin, Credential Operator)> Verified { get; } = [];
    public List<(string Path, Credential Admin, Credential Operator)> Restored { get; } = [];
    public BackupReceipt Receipt { get; set; } = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero), new string('c', 64), 42, 3, 120, 7, true);
    public Exception? Failure { get; set; }

    public Task<BackupReceipt> CreateBackupAsync(string backupPath, Credential admin, CancellationToken cancellationToken = default)
    {
        Backups.Add((backupPath, admin));
        return Failure is null ? Task.FromResult(Receipt) : Task.FromException<BackupReceipt>(Failure);
    }

    public Task<BackupReceipt> VerifyBackupAsync(string backupPath, Credential admin, Credential @operator, CancellationToken cancellationToken = default)
    {
        Verified.Add((backupPath, admin, @operator));
        return Failure is null ? Task.FromResult(Receipt) : Task.FromException<BackupReceipt>(Failure);
    }

    public Task<BackupReceipt> RestoreAsync(string backupPath, Credential admin, Credential @operator, CancellationToken cancellationToken = default)
    {
        Restored.Add((backupPath, admin, @operator));
        return Failure is null ? Task.FromResult(Receipt) : Task.FromException<BackupReceipt>(Failure);
    }
}

internal sealed class FakeTheme : Mascoro.Presentation.Theming.IThemeService
{
    public Mascoro.Application.Settings.AppStyle Selected { get; private set; } = Mascoro.Application.Settings.AppStyle.Automatic;
    public List<Mascoro.Application.Settings.AppStyle> Applied { get; } = [];
    public void Apply(Mascoro.Application.Settings.AppStyle style) { Selected = style; Applied.Add(style); }
}
