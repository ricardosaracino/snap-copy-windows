using System.IO.Compression;
using System.Xml.Linq;

internal static class Runtimes {

    private static XElement Identity(string path) {

        using var archive = ZipFile.OpenRead(path);
        var manifest = Package.ReadXml(archive);

        return manifest.Element(manifest.Name.Namespace + "Identity")
            ?? throw new InvalidDataException($"Missing runtime identity in {path}.");
    }

    private static Version ReadVersion(XElement element, string attribute) {

        var value = Package.RequiredAttribute(element, attribute);

        return Version.TryParse(value, out var version) && version.Revision >= 0 ? version
            : throw new InvalidDataException($"Invalid {attribute} on {element.Name.LocalName}.");
    }

    public static void Verify(XElement requirements, string? directory) {

        var available = directory == null ? null : Directory.EnumerateFiles(directory)
            .Where(path => GetExtension(path).ToLowerInvariant() is ".appx" or ".msix")
            .Select(Identity)
            .ToArray();

        foreach (var dependency in requirements.Elements(requirements.Name.Namespace + "PackageDependency")) {
            var name = Package.RequiredAttribute(dependency, "Name");
            var publisher = Package.RequiredAttribute(dependency, "Publisher");
            var minimum = ReadVersion(dependency, "MinVersion");

            if (available != null && !available.Any(id =>
                (string?)id.Attribute("Name") == name &&
                (string?)id.Attribute("Publisher") == publisher &&
                (string?)id.Attribute("ProcessorArchitecture") is "x64" or "neutral" &&
                ReadVersion(id, "Version") >= minimum)) {
                throw new InvalidDataException($"Missing required runtime: {name} ({minimum} or later).");
            }
        }
    }
}
