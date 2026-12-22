global using System.IO.Compression;
global using static System.IO.Path;
global using static PackagingTests;

internal static class PackagingTests
{
    private static int checks;

    private static void Main(string[] args)
    {
        if (args.Length > 2)
            throw new ArgumentException("Pass an optional .msixupload and Store configuration path.");

        var root = Directory.CreateDirectory("bin/Packaging.Tests");
        var work = root.CreateSubdirectory(Guid.NewGuid().ToString("N"));

        try
        {
            StoreTests.Configuration(work.FullName);
            StoreTests.RuntimeRequirements(work.FullName);
            StoreTests.Checksum(work.FullName);
            StoreTests.UploadSymbols(work.FullName);
            StoreTests.Artwork(work.FullName);

            if (args.Length > 0)
                StoreTests.Archive(work.FullName, args[0], args.ElementAtOrDefault(1) ?? "Packaging/StoreConfig.json");

            Console.WriteLine($"Passed {checks} packaging checks.");
        }
        finally
        {
            if (work.Parent?.FullName == root.FullName && !work.Attributes.HasFlag(FileAttributes.ReparsePoint))
                work.Delete(recursive: true);
        }
    }

    public static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException(description);

        checks++;
        Console.WriteLine($"PASS: {description}");
    }

    public static void Rejects(Action action, string reason)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is IOException or InvalidDataException &&
            error.Message.Contains(reason, StringComparison.OrdinalIgnoreCase))
        {
            Check(true, "Rejected: " + reason);
            return;
        }

        throw new InvalidOperationException("Expected rejection: " + reason);
    }

    public static void WriteEntry(string path, string name, string content)
    {
        using var zip = ZipFile.Open(path, File.Exists(path) ? ZipArchiveMode.Update : ZipArchiveMode.Create);

        if (zip.Mode == ZipArchiveMode.Update)
            zip.GetEntry(name)?.Delete();

        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
