namespace Mascoro.Integration.Tests;

/// <summary>Wurzel der Projektmappe: erster Elternordner mit einer <c>*.sln</c> und einem Ordner <c>src</c> (unabhängig vom Produktnamen).</summary>
internal static class RepositoryRoot
{
    public static string Find()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (directory.EnumerateFiles("*.sln").Any() && Directory.Exists(Path.Combine(directory.FullName, "src")))
                return directory.FullName;
        throw new InvalidOperationException("Projektmappe nicht gefunden — der Test muss innerhalb des Repos laufen.");
    }
}
