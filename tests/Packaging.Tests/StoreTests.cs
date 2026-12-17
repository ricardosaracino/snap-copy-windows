using System.Text.Json.Nodes;
using System.Xml.Linq;

internal static class StoreTests
{
    public static void Configuration(string root)
    {
        const string example = "Packaging/StoreConfig.example.json";
        var source = PackageConfig.Store("--development");
        var config = PackageConfig.Store(example);

        Check(source.Version == config.Version && source.PrivacyPolicyUrl == config.PrivacyPolicyUrl,
            "Store example matches the source version and privacy URL");
        Check(source.PackageName == "SnapCopy.StorePreview", "Development uses a separate identity");

        string path = Combine(root, "config.json");

        foreach (var (key, value, reason) in new[]
        {
            ("version", "1.2.1.1", "final component"),
            ("version", "1.0.0.0", "older than the source"),
            ("privacyPolicyUrl", "", "missing"),
            ("privacyPolicyUrl", "http://snapcopy.cc/", "HTTPS"),
            ("privacyPolicyUrl", "https://example.com/privacy", "HTTPS"),
            ("privacyPolicyUrl", "https://snapcopy.cc/", "direct privacy policy"),
            ("privacyPolicyUrl", "https://localhost/privacy", "public HTTPS"),
            ("packageName", "SnapCopy.Explorer", "local development identity"),
            ("packageName", source.PackageName, "local development identity"),
            ("publisher", source.Publisher, "local development identity")
        })
        {
            var json = JsonNode.Parse(File.ReadAllText(example))!;
            json[key] = value;
            File.WriteAllText(path, json.ToJsonString());
            Rejects(() => PackageConfig.Store(path), reason);
        }
    }

    public static void Archive(string root, string upload, string configPath)
    {
        var config = PackageConfig.Store(configPath);
        Package.Verify(upload, config);

        string original = Combine(root, "original.msix"), changed = Combine(root, "changed.msix");
        string noSymbols = Combine(root, "changed.msixupload");

        using (var outer = ZipFile.OpenRead(upload))
            outer.Entries.Single(e => e.Name.EndsWith(".msix")).ExtractToFile(original);

        File.Copy(upload, noSymbols);

        using (var outer = ZipFile.Open(noSymbols, ZipArchiveMode.Update))
            outer.Entries.Single(e => e.Name.EndsWith(".appxsym")).Delete();

        Rejects(() => Package.Verify(noSymbols, config), "symbols archive");
        Rejects(() => Package.Verify(original, config with { PackageName = "Wrong.Identity" }), "Package identity");
        Rejects(() => Package.Verify(original, config with { Version = "99.0.0.0" }), "Package version");
        Rejects(() => Package.Verify(original, config with { PublisherDisplayName = "Wrong" }), "Publisher display name");
        Rejects(() => Package.Verify(original, config with { PrivacyPolicyUrl = "https://snapcopy.cc/other" }), "Privacy URL");

        foreach (string name in new[]
        {
            "ShellExtension/SnapCopy.ShellExtension.dll", "Assets/StoreLogo.scale-100.png", "Licenses/QRCoder.txt"
        })
        {
            File.Copy(original, changed, true);

            using (var zip = ZipFile.Open(changed, ZipArchiveMode.Update))
                zip.GetEntry(name)!.Delete();

            Rejects(() => Package.Verify(changed, config), name);
        }

        File.Copy(original, changed, true);

        using (var zip = ZipFile.Open(changed, ZipArchiveMode.Update))
        using (var exe = zip.GetEntry("SnapCopy.exe")!.Open())
        {
            exe.Position = 65536;
            int value = exe.ReadByte();
            exe.Position--;
            exe.WriteByte((byte)(value ^ 1));
        }

        Rejects(() => Package.Verify(changed, config), "Block map hash mismatch");

        XElement manifest;
        using (var zip = ZipFile.OpenRead(original))
            manifest = Package.ReadXml(zip);

        XNamespace ns = manifest.Name.Namespace;
        var dependency = manifest.Descendants(ns + "PackageDependency").First();
        var stale = new XElement("Package", new XElement("Identity", dependency.Attribute("Name"), dependency.Attribute("Publisher"),
            new XAttribute("ProcessorArchitecture", "x64"), new XAttribute("Version", "0.0.0.0")));
        WriteEntry(Combine(root, "stale.appx"), "AppxManifest.xml", stale.ToString());
        Rejects(() => Package.Verify(original, config, root), $"Missing required runtime: {(string?)dependency.Attribute("Name")}");

        void ChangeManifest(Action<XElement> mutate, string reason, PackageConfig expected)
        {
            var copy = new XElement(manifest);
            mutate(copy);
            File.Copy(original, changed, true);
            WriteEntry(changed, "AppxManifest.xml", copy.ToString());
            Rejects(() => Package.Verify(changed, expected), reason);
        }

        ChangeManifest(m => m.Element(ns + "Capabilities")!.Add(new XElement(ns + "Capability",
            new XAttribute("Name", "broadFileSystemAccess"))), "reviewed capabilities", config);
        ChangeManifest(m => m.Descendants(ns + "Capability").Single().Remove(), "Internet access", config);

        var other = config with { PackageName = "Changed.PackageIdentity" };
        ChangeManifest(m => m.Element(ns + "Identity")!.SetAttributeValue("Name", other.PackageName), "Native command", other);
    }
}
