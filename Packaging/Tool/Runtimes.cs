using System.IO.Compression;
using System.Xml.Linq;

internal static class Runtimes {

    private static bool IsPackage(string name) => GetExtension(name).ToLowerInvariant() is ".appx" or ".msix";

    private static XElement Identity(Stream stream) {

        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var manifest = Package.ReadXml(archive);

        return manifest.Element(manifest.Name.Namespace + "Identity")!;
    }

    private static string? Match(XElement required, Dictionary<string, XElement> candidates) =>
        candidates
            .Where(pair =>
                (string?)pair.Value.Attribute("Name") == (string?)required.Attribute("Name") &&
                (string?)pair.Value.Attribute("Publisher") == (string?)required.Attribute("Publisher") &&
                (string?)pair.Value.Attribute("ProcessorArchitecture") is "x64" or "neutral" &&
                Version.Parse((string)pair.Value.Attribute("Version")!) >= Version.Parse((string)required.Attribute("MinVersion")!))
            .OrderByDescending(pair => Version.Parse((string)pair.Value.Attribute("Version")!))
            .Select(pair => pair.Key)
            .FirstOrDefault();

    public static string[] Select(XElement manifest, string directory, string? previousZip = null) {

        XNamespace ns = manifest.Name.Namespace;
        var required = manifest.Element(ns + "Dependencies")!.Elements(ns + "PackageDependency");
        var local = Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory)
                .Where(IsPackage)
                .ToDictionary(file => GetFileName(file), file => Identity(File.OpenRead(file)))
            : new Dictionary<string, XElement>();

        List<string> files = [];
        List<XElement> missing = [];

        foreach (var dependency in required) {
            if (Match(dependency, local) is string name) {
                files.Add(Combine(directory, name));
            } else {
                missing.Add(dependency);
            }
        }

        if (missing.Count == 0) {
            return files.ToArray();
        }

        // Loose files are ignored by Git. Only consult the previous ZIP for missing dependencies.
        using var zip = File.Exists(previousZip) ? ZipFile.OpenRead(previousZip) : null;
        var candidates = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);
        const string prefix = "Dependencies/x64/";

        if (zip != null) {
            var sums = zip.GetEntry("SHA256SUMS.txt") ?? throw new InvalidDataException("The ZIP is missing its runtime checksums.");
            using var reader = new StreamReader(sums.Open());
            var checksums = reader.ReadToEnd().Split('\n')
                .Select(line => line.TrimEnd('\r'))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in zip.Entries) {
                if (entry.FullName != prefix + entry.Name || !IsPackage(entry.Name)) {
                    continue;
                }

                if (entry.Name.IndexOfAny(GetInvalidFileNameChars()) >= 0) {
                    throw new InvalidDataException("Invalid runtime filename in ZIP.");
                }

                if (File.Exists(Combine(directory, entry.Name))) {
                    continue;
                }

                if (!checksums.Contains($"{Bundle.Hash(entry.Open())}  {entry.FullName}")) {
                    throw new InvalidDataException($"Invalid runtime checksum for {entry.FullName}.");
                }

                candidates.Add(entry.Name, Identity(entry.Open()));
            }
        }

        // Resolve the entire set before extracting any files from a potentially stale release.
        var restore = missing
            .Select(dependency => Match(dependency, candidates) ??
                throw new InvalidDataException(
                    $"Missing required runtime: {(string?)dependency.Attribute("Name")}. Rebuild the sideload package."))
            .ToArray();

        Directory.CreateDirectory(directory);

        foreach (string name in restore) {
            string path = Combine(directory, name);
            zip!.GetEntry(prefix + name)!.ExtractToFile(path);
            files.Add(path);
        }

        return files.ToArray();
    }
}
