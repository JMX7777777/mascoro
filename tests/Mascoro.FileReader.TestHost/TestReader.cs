using Mascoro.Infrastructure.Files.Isolation;

namespace Mascoro.FileReader.TestHost;

/// <summary>Startbefehl für Tests: Testprojekte haben kein Mascoro-Programm neben sich, darum antwortet dieses Testprogramm.</summary>
public static class TestReader
{
    /// <summary><c>dotnet Mascoro.FileReader.TestHost.dll --mascoro-file-reader</c></summary>
    public static ReaderCommand Command { get; } = new(
        Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet",
        [typeof(TestReader).Assembly.Location, FileReaderHost.Argument]);
}
