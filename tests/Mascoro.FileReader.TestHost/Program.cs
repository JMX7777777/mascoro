using System.Text;
using Mascoro.Infrastructure.Files.Isolation;

namespace Mascoro.FileReader.TestHost;

/// <summary>Antwortet wie Mascoro mit <see cref="FileReaderHost.Argument"/> — plus Testformate, die einen Leser „kaputt machen“.</summary>
internal static class Program
{
    public static int Main(string[] args)
    {
        if (args is not [FileReaderHost.Argument])
            return 64;
        return FileReaderHost.RunOnConsole(TestFormats);
    }

    private static readonly Dictionary<string, Func<byte[], string>> TestFormats = new()
    {
        [".crash"] = _ => { Environment.FailFast("Testformat: Absturz"); return ""; },
        [".overflow"] = _ => Recurse(0).ToString(System.Globalization.CultureInfo.InvariantCulture),
        [".hang"] = _ => { Thread.Sleep(Timeout.Infinite); return ""; },
        [".hog"] = _ => Hog(),
        [".noisy"] = _ => Noisy(),
        [".garbage"] = _ => Garbage(),
        [".longmessage"] = _ => throw new Mascoro.Core.Exceptions.DocumentProcessingException(new string('x', 400)),
        [".controlmessage"] = _ => throw new Mascoro.Core.Exceptions.DocumentProcessingException("Zeile 1\nZeile 2"),
        [".blank"] = _ => "   ",
        [".chatty"] = _ => { Console.WriteLine("Bibliothek schreibt etwas auf die Konsole"); return "ok"; },
        [".limit"] = _ => GC.GetGCMemoryInfo().TotalAvailableMemoryBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>Echter Stapelüberlauf — lässt sich in .NET nicht abfangen und beendet den Prozess.</summary>
    private static int Recurse(int depth)
    {
        Span<byte> frame = stackalloc byte[256];
        frame[0] = (byte)depth;
        return Recurse(depth + 1) + frame[0];
    }

    private static string Hog()
    {
        var blocks = new List<byte[]>();
        while (true)
        {
            var block = new byte[64 * 1024 * 1024];
            Array.Fill(block, (byte)1);
            blocks.Add(block);
        }
    }

    private static string Noisy()
    {
        using var error = Console.OpenStandardError();
        var line = Encoding.UTF8.GetBytes(new string('w', 1023) + "\n");
        for (var i = 0; i < 10 * 1024; i++)
            error.Write(line);
        return "ok";
    }

    private static string Garbage()
    {
        using var output = Console.OpenStandardOutput();
        var bytes = new byte[4096];
        new Random(18).NextBytes(bytes);
        output.Write(bytes);
        output.Flush();
        Environment.Exit(0);
        return "";
    }
}
