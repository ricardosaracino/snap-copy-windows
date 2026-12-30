using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

internal static class Package {

    internal static readonly XNamespace Foundation = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
    internal static readonly XNamespace Uap = "http://schemas.microsoft.com/appx/manifest/uap/windows10";
    private static readonly XNamespace Com = "http://schemas.microsoft.com/appx/manifest/com/windows10";
    private static readonly XNamespace Desktop = "http://schemas.microsoft.com/appx/manifest/desktop/windows10/5";
    private static readonly XNamespace Restricted = "http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities";

    private const string ExplorerLibrary = @"ShellExtension\SnapCopy.ShellExtension.dll";

    private static void Require(bool condition, string message) {

        if (!condition) {
            throw new InvalidDataException(message);
        }
    }

    internal static XElement RequiredElement(XElement parent, XName name) {

        var matches = parent.Elements(name).Take(2).ToArray();

        return matches.Length == 1 ? matches[0]
            : throw new InvalidDataException($"Expected one {name.LocalName} in {parent.Name.LocalName}.");
    }

    internal static string RequiredAttribute(XElement element, string name) {

        var value = (string?)element.Attribute(name);

        return !string.IsNullOrWhiteSpace(value) ? value
            : throw new InvalidDataException($"Missing {name} on {element.Name.LocalName}.");
    }

    internal static XElement Application(XElement manifest) =>
        RequiredElement(RequiredElement(manifest, Foundation + "Applications"), Foundation + "Application");

    private static ZipArchiveEntry Entry(ZipArchive zip, string path) {

        string name = path.Replace('\\', '/');

        return zip.GetEntry(name) is { Length: > 0 } entry
            ? entry : throw new InvalidDataException($"Missing or empty package file: {name}");
    }

    public static XElement ReadXml(ZipArchive zip, string name = "AppxManifest.xml") {

        using var stream = Entry(zip, name).Open();

        return XElement.Load(stream);
    }

    private static ZipArchive OpenUpload(ZipArchive upload) {

        var packages = upload.Entries.Where(e => e.Name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)).ToArray();
        Require(packages.Length == 1, "Expected one x64 MSIX in the upload archive.");

        string symbols = ChangeExtension(packages[0].FullName, ".appxsym");

        if (upload.Entries.Count != 2 || upload.GetEntry(symbols) is not { Length: > 0 } entry) {
            throw new InvalidDataException("Expected a matching symbols archive.");
        }

        using var pdbs = new ZipArchive(entry.Open(), ZipArchiveMode.Read);
        Entry(pdbs, "SnapCopy.pdb");

        return new ZipArchive(packages[0].Open(), ZipArchiveMode.Read);
    }

    public static string Checksum(string path) {

        using var file = File.OpenRead(path);

        return $"{Convert.ToHexStringLower(SHA256.HashData(file))}  {GetFileName(path)}\n";
    }

    public static void Verify(string path, PackageConfig expected, string? dependencies = null) {

        using var outer = ZipFile.OpenRead(path);
        using var nested = GetExtension(path).Equals(".msixupload", StringComparison.OrdinalIgnoreCase)
            ? OpenUpload(outer) : null;
        var zip = nested ?? outer;
        var manifest = ReadXml(zip);
        VerifyIdentity(manifest, expected);
        VerifyDependencies(manifest, dependencies);
        VerifyApplication(zip, manifest);
        VerifyPayload(zip, expected);
        VerifyBlocks(zip);
        Console.WriteLine($"Verified {GetFileName(path)}");
    }

    private static void VerifyIdentity(XElement manifest, PackageConfig expected) {

        var id = RequiredElement(manifest, Foundation + "Identity");

        Require((string?)id.Attribute("Name") == expected.PackageName &&
            (string?)id.Attribute("Publisher") == expected.Publisher,
            "Package identity mismatch.");
        Require((string?)id.Attribute("Version") == expected.Version && Version.Parse(expected.Version).Revision == 0,
            "Package version mismatch.");
        Require((string?)id.Attribute("ProcessorArchitecture") == "x64", "Expected an x64 package.");
        Require((string?)manifest.Element(Foundation + "Properties")?.Element(Foundation + "PublisherDisplayName")
            == expected.PublisherDisplayName, "Publisher display name mismatch.");
    }

    private static void VerifyDependencies(XElement manifest, string? dependencies) {

        var requirements = RequiredElement(manifest, Foundation + "Dependencies");
        var family = RequiredElement(requirements, Foundation + "TargetDeviceFamily");

        Require((string?)family.Attribute("Name") == "Windows.Desktop" &&
            (string?)family.Attribute("MinVersion") == "10.0.17763.0",
            "Unexpected Windows target.");

        var names = requirements.Elements(Foundation + "PackageDependency")
            .Select(e => RequiredAttribute(e, "Name"))
            .ToArray();

        Require(!names.Any(n => n.Contains(".Debug") ||
                n.Contains("Microsoft.NET.CoreRuntime") ||
                n.Contains("Microsoft.NET.CoreFramework")) &&
            names.Count(n => n.StartsWith("Microsoft.NET.Native.Framework.")) == 1 &&
            names.Count(n => n.StartsWith("Microsoft.NET.Native.Runtime.")) == 1 &&
            names.Contains("Microsoft.VCLibs.140.00") && names.Contains("Microsoft.VCLibs.140.00.UWPDesktop"),
            "Expected Release .NET Native and Visual C++ dependencies.");

        Runtimes.Verify(requirements, dependencies);
    }

    private static void VerifyApplication(ZipArchive zip, XElement manifest) {

        var app = Application(manifest);
        Require((string?)app.Attribute("EntryPoint") == "SnapCopy.App" && (string?)app.Attribute("Id") == "App",
            "Unexpected app activation target.");
        Require((string?)app.Element(Uap + "VisualElements")?.Attribute("AppListEntry") == "default",
            "Snap Copy must be visible in Start.");
        Entry(zip, RequiredAttribute(app, "Executable"));

        var extensions = app.Descendants(Uap + "Extension");
        Require(extensions.Any(e => (string?)e.Attribute("Category") == "windows.shareTarget" &&
            e.Descendants(Uap + "SupportsAnyFileType").Any()), "Windows Share must accept all files.");

        var types = extensions.Where(e => (string?)e.Attribute("Category") == "windows.fileTypeAssociation")
            .Descendants(Uap + "FileType").Select(e => e.Value);
        Require(types.SequenceEqual([".snapcopy"]), "Only .snapcopy may be associated.");

        var capabilities = RequiredElement(manifest, Foundation + "Capabilities");
        Require((string?)capabilities.Element(Foundation + "Capability")?.Attribute("Name") == "internetClient",
            "Internet access is missing.");
        Require((string?)capabilities.Element(Restricted + "Capability")?.Attribute("Name") == "runFullTrust" &&
            capabilities.Elements().Count() == 2, "Expected only the two reviewed capabilities.");

        VerifyExplorer(app);
    }

    private static void VerifyPayload(ZipArchive zip, PackageConfig expected) {

        using var dll = Entry(zip, ExplorerLibrary).Open();
        using var bytes = new MemoryStream();
        dll.CopyTo(bytes);
        string native = Encoding.Unicode.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);

        Require(native.Contains(expected.PackageName) && native.Contains(expected.Publisher), "Native command identity mismatch.");

        Entry(zip, "resources.pri");

        foreach (string asset in new[] {
            "StoreLogo", "Square44x44Logo", "Square150x150Logo",
            "Square71x71Logo", "Square310x310Logo", "Wide310x150Logo"
        }) {
            Entry(zip, $"Assets/{asset}.scale-100.png");
        }

        foreach (string name in new[] {
            "Assets/Splash.png", "LICENSE", "Assets/LICENSE.txt",
            "Assets/English.txt", "libsodium.dll", "libwebp.dll", "libsharpyuv.dll",
            "Assets/Fonts/OpenSans-Regular.ttf", "Assets/Fonts/OpenSans-SemiBold.ttf",
            "Assets/Fonts/OpenSans-Bold.ttf", "Licenses/OpenSans.txt",
            "Licenses/libsodium.txt", "Licenses/WebP.txt", "Licenses/Bip39.txt",
            "Licenses/QRCoder.txt", "Licenses/DotNet.txt", "Licenses/DotNet-ThirdParty.txt"
        }) {
            Entry(zip, name);
        }

        using var settings = Entry(zip, "AppSettings.json").Open();
        using var json = JsonDocument.Parse(settings);
        Require(json.RootElement.GetProperty("privacyPolicyUrl").GetString() == expected.PrivacyPolicyUrl, "Privacy URL mismatch.");
    }

    internal static void VerifyExplorer(XElement app) {

        const string share = "f671511c-2c34-4ef6-bafe-de89cff5cb09";
        const string receive = "6938ed37-5e2c-4eb5-8287-41ac6330ce4f";
        var verbs = app.Descendants(Desktop + "Verb").ToArray();
        var servers = app.Descendants(Com + "Class").ToArray();

        Require(verbs.Length == 3 && servers.Length == 2, "Expected three Explorer verbs and two command classes.");
        Require(Registered("*", "ShareWithSnapCopy", share), "Invalid Share with Snap Copy command.");
        Require(Registered("Directory", "ReceiveWithSnapCopy", receive) &&
            Registered(@"Directory\Background", "ReceiveHereWithSnapCopy", receive), "Invalid Receive with Snap Copy command.");

        bool Registered(string type, string verb, string id) =>
            verbs.Any(v => v.Parent?.Name == Desktop + "ItemType" && (string?)v.Parent.Attribute("Type") == type &&
                (string?)v.Attribute("Id") == verb && (string?)v.Attribute("Clsid") == id) &&
            servers.Any(s => (string?)s.Attribute("Id") == id &&
                (string?)s.Attribute("Path") == ExplorerLibrary &&
                (string?)s.Attribute("ThreadingModel") == "STA");
    }

    private static void VerifyBlocks(ZipArchive zip) {

        var map = ReadXml(zip, "AppxBlockMap.xml");
        XNamespace ns = map.Name.Namespace;
        Require((string?)map.Attribute("HashMethod") == "http://www.w3.org/2001/04/xmlenc#sha256" && map.Elements(ns + "File").Any(),
            "Missing SHA-256 block map.");

        // Package metadata is outside the block map. Every payload must appear exactly once.
        var remaining = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in zip.Entries) {
            if (entry.FullName is not ("AppxBlockMap.xml" or "[Content_Types].xml" or "AppxSignature.p7x")) {
                Require(remaining.Add(entry.FullName), $"Duplicate package file: {entry.FullName}.");
            }
        }

        // MSIX hashes uncompressed blocks of up to 64 KiB. A single stream read can be short.
        byte[] buffer = new byte[65536];
        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];

        foreach (var file in map.Elements(ns + "File")) {
            string name = RequiredAttribute(file, "Name").Replace('\\', '/');
            var entry = zip.GetEntry(name);

            if (entry == null || !long.TryParse((string?)file.Attribute("Size"), out long sizeInBytes) ||
                entry.Length != sizeInBytes) {
                throw new InvalidDataException($"Block map size mismatch for {name}.");
            }

            Require(remaining.Remove(name), $"Duplicate or unexpected block map file: {name}.");
            using var stream = entry.Open();

            foreach (var block in file.Elements(ns + "Block")) {
                int size = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                SHA256.HashData(buffer.AsSpan(0, size), digest);
                Require(size > 0 && Convert.ToBase64String(digest) == (string?)block.Attribute("Hash"),
                    $"Block map hash mismatch for {name}.");
            }

            Require(stream.ReadByte() == -1, $"Incomplete block map for {name}.");
        }

        if (remaining.Count > 0) {
            throw new InvalidDataException($"Missing block map entry for {remaining.First()}.");
        }
    }
}
