using System.IO.Compression;
using System.Security.Cryptography;

internal static class Bundle {

    public const string Installer = "SnapCopyExplorer-x64.msix";
    private const string Download = "SnapCopyExplorer-x64.zip";
    private const string Sums = "SHA256SUMS.txt";

    public static string Hash(Stream stream) {

        using (stream) {
            return Convert.ToHexStringLower(SHA256.HashData(stream));
        }
    }

    public static string Checksum(string path) => $"{Hash(File.OpenRead(path))}  {GetFileName(path)}\n";

    public static void Update(string directory) {

        string root = GetFullPath(directory);
        string dependencies = Combine(root, "Dependencies/x64");

        if (!root.StartsWith(Directory.GetCurrentDirectory() + DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) {
            throw new InvalidOperationException("The sideload bundle must be inside this project.");
        }

        for (var dir = new DirectoryInfo(dependencies); dir != null && dir.FullName != Directory.GetCurrentDirectory(); dir = dir.Parent) {
            if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) {
                throw new InvalidOperationException($"Refusing a linked directory: {dir.FullName}");
            }
        }

        string zipPath = Combine(root, Download);

        // Allow only installation files, never keys, release notes or local build records.
        List<string> files = [Installer, "README.md", "LICENSE"];

        if (File.Exists(Combine(root, "SnapCopyExplorer.cer"))) {
            files.Add("SnapCopyExplorer.cer");
        }

        using (var installer = ZipFile.OpenRead(Combine(root, Installer))) {
            var runtimes = Runtimes.Select(Package.ReadXml(installer), dependencies, zipPath);
            files.AddRange(runtimes.Select(file => "Dependencies/x64/" + GetFileName(file)));
        }

        files.Sort(StringComparer.Ordinal);
        var hashes = files.ToDictionary(name => name, name => Hash(File.OpenRead(Combine(root, name))));

        string prefix = Combine(root, $".SnapCopyExplorer-{Guid.NewGuid():N}-");
        string[] outputs = [Sums, Download + ".sha256", Download];
        string stagedZip = prefix + Download + ".tmp";
        string stagedSums = prefix + Sums + ".tmp";

        try {

            File.WriteAllText(stagedSums, string.Concat(files.Select(name => $"{hashes[name]}  {name}\n")));
            hashes[Sums] = Hash(File.OpenRead(stagedSums));

            using (var zip = ZipFile.Open(stagedZip, ZipArchiveMode.Create)) {
                foreach (string name in files) {
                    zip.CreateEntryFromFile(Combine(root, name), name);
                }

                zip.CreateEntryFromFile(stagedSums, Sums);
            }

            using (var zip = ZipFile.OpenRead(stagedZip)) {
                if (zip.Entries.Count != hashes.Count) {
                    throw new InvalidDataException("ZIP file count mismatch.");
                }

                foreach (var entry in zip.Entries) {
                    if (!hashes.Remove(entry.FullName, out string? expected) || Hash(entry.Open()) != expected) {
                        throw new InvalidDataException($"ZIP checksum mismatch for {entry.FullName}.");
                    }
                }
            }

            File.WriteAllText(prefix + Download + ".sha256.tmp", $"{Hash(File.OpenRead(stagedZip))}  {Download}\n");

            Commit(root, prefix, outputs);

        } finally {

            foreach (string name in outputs) {
                File.Delete(prefix + name + ".tmp");
            }
        }

        Console.WriteLine($"Verified {zipPath} ({files.Count + 1} entries)");
    }

    // Roll back both checksum files if Windows refuses to replace a locked destination.
    private static void Commit(string directory, string prefix, string[] outputs) {

        var saved = new Stack<(string Target, string? Backup)>();
        string current = "";

        try {

            foreach (string name in outputs) {
                current = name;
                string target = Combine(directory, name);
                string staged = prefix + name + ".tmp";
                string? backup = null;

                if (File.Exists(target)) {
                    backup = prefix + name + ".backup.tmp";
                    File.Replace(staged, target, backup);
                } else {
                    File.Move(staged, target);
                }

                saved.Push((target, backup));
            }

        } catch (Exception error) {

            foreach (var (target, backup) in saved) {
                if (backup == null) {
                    File.Delete(target);
                } else {
                    File.Replace(backup, target, null);
                }
            }

            throw new IOException($"Cannot update {current}. {error.Message}", error);
        }

        foreach (var (_, backup) in saved) {
            if (backup != null) {
                File.Delete(backup);
            }
        }
    }
}
