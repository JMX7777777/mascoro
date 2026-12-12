namespace Mascoro.Core.Domain;

/// <summary>
/// Rollen des RBAC-Modells (security-concept.md §7).
/// De-Tokenisieren darf nur <see cref="Operator"/> — der Admin bewusst nicht (Trennung von Zuständigkeiten,
/// Entscheidung JMX 2026-12-04).
/// </summary>
public enum UserRole
{
    /// <summary>Sieht nur anonymisierte Ergebnisse.</summary>
    Viewer = 0,

    /// <summary>Verarbeitet Dokumente und wandelt KI-Antworten zurück.</summary>
    Operator = 1,

    /// <summary>Verwaltet Richtlinien, Benutzer und Backups — sieht keine Originalwerte.</summary>
    Admin = 2,
}
