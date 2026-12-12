using Mascoro.Core.Domain;

namespace Mascoro.Application.Common;

/// <summary>Neues Konto: Name + Passwort (mindestens 12 Zeichen). Wird nie protokolliert.</summary>
public sealed record NewAccount(string UserName, string Password)
{
    public const int MinimumPasswordLength = 12;

    /// <summary>Kein Passwort in Logs oder Fehlermeldungen, auch nicht über ToString().</summary>
    public override string ToString() => $"NewAccount {{ UserName = {UserName} }}";
}

/// <summary>Ein Konto, wie der Admin es in der Liste sieht.</summary>
public sealed record AccountInfo(string UserName, UserRole Role, DateTimeOffset Created);

/// <summary>
/// Die zwei Teile des Notfallschlüssels (Phase 13), je 11 Gruppen à 5 Zeichen. Für zwei verschiedene Personen ausdrucken und getrennt
/// verwahren — nur beide zusammen helfen. Werden nirgends gespeichert und nie protokolliert.
/// </summary>
public sealed record RecoveryKeyParts(string Part1, string Part2)
{
    public override string ToString() => "RecoveryKeyParts { *** }";
}
