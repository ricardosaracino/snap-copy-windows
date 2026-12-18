using System.IO.Compression;
using System.Xml.Linq;

internal static class Runtimes {

    private static XElement Identity(string path) {

        using var archive = ZipFile.OpenRead(path);
        var manifest = Package.ReadXml(archive);

        return manifest.Element(manifest.Name.Namespace + "Identity")
            ?? throw new InvalidDataException($"Missing runtime identity in {path}.");
    }

    public static void Verify(XElement requirements, string directory) {

        var available = Directory.EnumerateFiles(directory)
            .Where(path => GetExtension(path).ToLowerInvariant() is ".appx" or ".msix")
            .Select(Identity)
            .ToArray();

        foreach (var dependency in requirements.Elements(requirements.Name.Namespace + "PackageDependency")) {
            string name = (string)dependency.Attribute("Name")!;
            var minimum = Version.Parse((string)dependency.Attribute("MinVersion")!);

            if (!available.Any(id =>
                (string?)id.Attribute("Name") == name &&
                (string?)id.Attribute("Publisher") == (string?)dependency.Attribute("Publisher") &&
                (string?)id.Attribute("ProcessorArchitecture") is "x64" or "neutral" &&
                Version.Parse((string)id.Attribute("Version")!) >= minimum)) {
                throw new InvalidDataException($"Missing required runtime: {name} ({minimum} or later).");
            }
        }
    }
}
