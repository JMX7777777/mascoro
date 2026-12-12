using Mascoro.Core.Domain;

namespace Mascoro.Presentation;

/// <summary>Rollennamen für die Oberfläche („Operator“ heißt auf dem Bildschirm „Bearbeiter“).</summary>
public static class RoleTitles
{
    public static string For(UserRole role) => UserMessages.RoleTitle(role);
}
