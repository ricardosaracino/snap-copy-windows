using System.Security.Cryptography;

internal static class BundleTests
{
    private const string Zip = "SnapCopyExplorer-x64.zip";
    private const string Framework = "Dependencies/x64/framework.appx";
    private const string Runtime = "Dependencies/x64/runtime.appx";

    private static void WriteManifest(string directory, int minimum = 2) =>
        WriteEntry(Combine(directory, "SnapCopyExplorer-x64.msix"), "AppxManifest.xml", $"""
            <Package><Dependencies>
              <PackageDependency Name="Test.Runtime" Publisher="CN=BundleTests" MinVersion="1.0.0.0"/>
              <PackageDependency Name="Test.Framework" Publisher="CN=BundleTests" MinVersion="{minimum}.0.0.0"/>
            </Dependencies></Package>
            """);

    private static void WriteRuntime(string path, string name = "Test.Framework", int version = 2,
        string architecture = "x64", string publisher = "CN=BundleTests") =>
        WriteEntry(path, "AppxManifest.xml", $"""
            <Package><Identity Name="{name}" Version="{version}.0.0.0" ProcessorArchitecture="{architecture}" Publisher="{publisher}"/></Package>
            """);

    private static string Create(string root, string name)
    {
        string dir = Combine(root, name);
        Directory.CreateDirectory(Combine(dir, "Dependencies/x64"));
        WriteManifest(dir);
        WriteRuntime(Combine(dir, Framework));
        WriteRuntime(Combine(dir, Runtime), "Test.Runtime", 1, "neutral");

        foreach (string file in new[]
        {
            "README.md", "LICENSE", "SnapCopyExplorer.cer", "BUILD.md", "build-info.json", "test.key"
        })
        {
            File.WriteAllText(Combine(dir, file), "Fixture " + file);
        }

        return dir;
    }

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    private static void Verify(string dir)
    {
        string path = Combine(dir, Zip);
        using var zip = ZipFile.OpenRead(path);
        string[] expected = [Framework, Runtime, "LICENSE", "README.md", "SnapCopyExplorer-x64.msix", "SnapCopyExplorer.cer"];

        Check(zip.Entries.Select(e => e.FullName).Order().SequenceEqual(expected.Append("SHA256SUMS.txt").Order()),
            "ZIP contains only installation files and required runtimes");

        using var reader = new StreamReader(zip.GetEntry("SHA256SUMS.txt")!.Open());
        string sums = reader.ReadToEnd();
        Check(!sums.Contains('\r') && sums.EndsWith('\n') && sums.Count(c => c == '\n') == expected.Length,
            "One LF-terminated checksum per file");

        foreach (string file in expected)
        {
            using var stream = zip.GetEntry(file)!.Open();
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            Check(sums.Split('\n').Contains($"{hash}  {file}") && hash == Hash(Combine(dir, file)), $"Verified {file}");
        }

        Check(File.ReadAllText(path + ".sha256") == $"{Hash(path)}  {Zip}\n", "ZIP checksum matches");
    }

    public static void Run(string root)
    {
        string dir = Create(root, "restore");
        string framework = Combine(dir, Framework), runtime = Combine(dir, Runtime), zip = Combine(dir, Zip);

        Bundle.Update(dir);
        Verify(dir);

        File.Delete(framework);
        File.Delete(runtime);
        Directory.Delete(Combine(dir, "Dependencies/x64"));
        Directory.Delete(Combine(dir, "Dependencies"));
        File.WriteAllText(Combine(dir, "README.md"), "Edited instructions");
        Bundle.Update(dir);
        Verify(dir);

        WriteRuntime(framework, version: 3);
        string newer = Hash(framework);
        File.Delete(runtime);
        Bundle.Update(dir);
        Check(File.Exists(runtime) && Hash(framework) == newer, "Partial restore preserves newer local packages");

        WriteRuntime(Combine(dir, "Dependencies/x64/unused.appx"), "Test.Unrelated");
        WriteRuntime(Combine(dir, "Dependencies/x64/older.appx"));
        Bundle.Update(dir);
        Verify(dir);

        WriteEntry(zip, Runtime, "Corrupt");
        string damaged = Hash(zip);
        File.Delete(framework);
        File.Delete(runtime);
        Rejects(() => Bundle.Update(dir), "invalid runtime checksum");
        Check(!File.Exists(framework) && !File.Exists(runtime) && Hash(zip) == damaged, "Corrupt ZIP leaves inputs unchanged");

        string complete = Create(root, "complete");
        File.WriteAllText(Combine(complete, Zip), "Unreadable");
        Bundle.Update(complete);
        Verify(complete);

        string missing = Create(root, "no-checksums");
        WriteEntry(Combine(missing, Zip), Runtime, "No checksum");
        File.Delete(Combine(missing, Runtime));
        Rejects(() => Bundle.Update(missing), "missing its runtime checksums");

        string stale = Create(root, "stale");
        Bundle.Update(stale);
        File.Delete(Combine(stale, Framework));
        File.Delete(Combine(stale, Runtime));
        WriteManifest(stale, 3);
        Rejects(() => Bundle.Update(stale), "Missing required runtime: Test.Framework");
        Check(!Directory.EnumerateFiles(Combine(stale, "Dependencies/x64")).Any(), "Stale ZIP restores no partial inputs");

        WriteRuntime(Combine(stale, "Dependencies/x64/newer.appx"), version: 3);
        Bundle.Update(stale);
        Check(!File.Exists(Combine(stale, Framework)) && File.Exists(Combine(stale, Runtime)), "Accept renamed local runtime");

        foreach (var (name, version, architecture, publisher) in new[]
        {
            ("version", 1, "x64", "CN=BundleTests"),
            ("architecture", 2, "x86", "CN=BundleTests"),
            ("publisher", 2, "x64", "CN=Wrong")
        })
        {
            string invalid = Create(root, name);
            WriteRuntime(Combine(invalid, Framework), "Test.Framework", version, architecture, publisher);
            Rejects(() => Bundle.Update(invalid), "Missing required runtime: Test.Framework");
            Check(!File.Exists(Combine(invalid, Zip)), $"Wrong {name} produces no ZIP");
        }

        string locked = Create(root, "locked");
        Bundle.Update(locked);
        string[] outputs = [Zip, Zip + ".sha256", "SHA256SUMS.txt"];
        var before = outputs.ToDictionary(name => name, name => Hash(Combine(locked, name)));
        File.WriteAllText(Combine(locked, "README.md"), "Updated instructions");

        foreach (string name in outputs)
        {
            using (File.OpenRead(Combine(locked, name)))
                Rejects(() => Bundle.Update(locked), name);

            Check(before.All(file => Hash(Combine(locked, file.Key)) == file.Value), $"Roll back when {name} is locked");
            Check(!Directory.EnumerateFiles(locked, "*.tmp").Any(), "No staging files left");
        }

        Bundle.Update(locked);
        Verify(locked);
    }
}
