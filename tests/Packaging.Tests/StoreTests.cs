using System.Text.Json.Nodes;
using System.Xml.Linq;

internal static class StoreTests
{
    public static void Configuration(string root)
    {
        const string example = "Packaging/StoreConfig.example.json";
        var source = PackageConfig.Store("--preview");
        var config = PackageConfig.Store(example);

        Check(source.Version == config.Version && source.PrivacyPolicyUrl == config.PrivacyPolicyUrl,
            "Store example matches the source version and privacy URL");
        Check(source.PackageName == "SnapCopy.StorePreview", "Preview uses a separate identity");

        string target = Combine(root, "generated.appxmanifest");
        CheckInvalidManifests(root, source);

        foreach (var package in new[] { source, config })
        {
            package.WriteManifest("Packaging/Package.appxmanifest", target);
            var generated = XElement.Load(target);
            Package.VerifyExplorer(generated);
            var verbs = generated.Descendants(generated.GetNamespaceOfPrefix("desktop5")! + "Verb").ToArray();
            var verb = verbs.Single(v => (string?)v.Attribute("Id") == "ShareWithSnapCopy");
            foreach (var receive in verbs.Where(v => v != verb))
            {
                var original = (string?)receive.Parent!.Attribute("Type");
                receive.Parent.SetAttributeValue("Type", "*");
                Rejects(() => Package.VerifyExplorer(generated), "Invalid Receive with Snap Copy command");
                receive.Parent.SetAttributeValue("Type", original);
            }
            var extra = new XElement(verb);
            extra.SetAttributeValue("Id", "ExtraShare");
            verb.AddAfterSelf(extra);
            Rejects(() => Package.VerifyExplorer(generated), "three Explorer verbs");
            extra.Remove();
            verb.SetAttributeValue("Clsid", Guid.Empty);
            Rejects(() => Package.VerifyExplorer(generated), "Invalid Share with Snap Copy command");
            verb.Remove();
            Rejects(() => Package.VerifyExplorer(generated), "three Explorer verbs");
            var visual = generated.Descendants(generated.GetNamespaceOfPrefix("uap")! + "VisualElements").Single();
            Check((string?)visual.Attribute("AppListEntry") == "default", $"{package.PackageName} appears in Start");
        }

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

    private static void CheckInvalidManifests(string root, PackageConfig source)
    {
        string input = Combine(root, "incomplete.appxmanifest");
        string target = Combine(root, "output.appxmanifest");
        var template = XElement.Load("Packaging/Package.appxmanifest");
        foreach (var name in new[] { "Identity", "Properties", "Applications", "Application", "VisualElements" })
        {
            var incomplete = new XElement(template);
            incomplete.Descendants().Single(element => element.Name.LocalName == name).Remove();
            incomplete.Save(input);
            Rejects(() => source.WriteManifest(input, target), $"Expected one {name} in");
            Check(!File.Exists(target), $"Keep output untouched when {name} is missing");
        }

        string archive = Combine(root, "incomplete.msix");
        source.WriteManifest("Packaging/Package.appxmanifest", target);
        var manifest = XElement.Load(target);
        var ns = Package.Foundation;
        manifest.Element(ns + "Identity")!.SetAttributeValue("ProcessorArchitecture", "x64");
        var requirements = manifest.Element(ns + "Dependencies")!;
        var family = requirements.Element(ns + "TargetDeviceFamily")!;
        family.Remove();
        WriteEntry(archive, "AppxManifest.xml", manifest.ToString());
        Rejects(() => Package.Verify(archive, source), "Expected one TargetDeviceFamily");
        requirements.Add(family, new XElement(ns + "PackageDependency"));
        WriteEntry(archive, "AppxManifest.xml", manifest.ToString());
        Rejects(() => Package.Verify(archive, source), "Missing Name on PackageDependency");
    }

    public static void RuntimeRequirements(string root)
    {
        string directory = Directory.CreateDirectory(Combine(root, "runtimes")).FullName;
        var requirements = XElement.Parse("""
            <Dependencies>
                <PackageDependency Name="Test.Runtime" Publisher="CN=StoreTests" MinVersion="2.0.0.0"/>
            </Dependencies>
            """);

        foreach (var attribute in new[] { "Name", "Publisher", "MinVersion" })
        {
            var incomplete = new XElement(requirements);
            incomplete.Elements().Single().SetAttributeValue(attribute, null);
            Rejects(() => Runtimes.Verify(incomplete, null), $"Missing {attribute} on PackageDependency");
        }
        var invalid = new XElement(requirements);
        invalid.Elements().Single().SetAttributeValue("MinVersion", "bad");
        Rejects(() => Runtimes.Verify(invalid, directory), "Invalid MinVersion");

        string archive = Combine(directory, "renamed.appx");
        WriteEntry(archive, "AppxManifest.xml", """
            <Package><Identity Name="Test.Runtime" Version="bad" ProcessorArchitecture="x64" Publisher="CN=StoreTests"/></Package>
            """);
        Rejects(() => Runtimes.Verify(requirements, directory), "Invalid Version on Identity");

        foreach (var (name, version, architecture, publisher, valid) in new[]
        {
            ("Test.Runtime", 2, "x64", "CN=StoreTests", true),
            ("Test.Runtime", 3, "neutral", "CN=StoreTests", true),
            ("Test.Framework", 2, "x64", "CN=StoreTests", false),
            ("Test.Runtime", 1, "x64", "CN=StoreTests", false),
            ("Test.Runtime", 2, "x86", "CN=StoreTests", false),
            ("Test.Runtime", 2, "x64", "CN=Wrong", false)
        })
        {
            WriteEntry(archive, "AppxManifest.xml", $"""
                <Package><Identity Name="{name}" Version="{version}.0.0.0" ProcessorArchitecture="{architecture}" Publisher="{publisher}"/></Package>
                """);

            if (valid)
                Runtimes.Verify(requirements, directory);
            else
                Rejects(() => Runtimes.Verify(requirements, directory), "Missing required runtime: Test.Runtime");
        }
    }

    public static void Checksum(string root)
    {
        string upload = Combine(root, "sample.msixupload");
        File.WriteAllText(upload, "abc");
        Check(Package.Checksum(upload) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  sample.msixupload\n",
            "Store checksum includes the SHA-256 hash, filename and a single LF");
    }

    public static void UploadSymbols(string root)
    {
        var config = PackageConfig.Store("--preview");
        string path = Combine(root, "symbols.msixupload");
        WriteEntry(path, "sample.msix", "fixture");
        Rejects(() => Package.Verify(path, config), "symbols archive");

        WriteEntry(path, "other.appxsym", "unrelated");
        Rejects(() => Package.Verify(path, config), "symbols archive");

        using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            archive.GetEntry("other.appxsym")!.Delete();
            archive.CreateEntry("sample.appxsym");
        }
        Rejects(() => Package.Verify(path, config), "symbols archive");

        using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
        using (var symbols = new ZipArchive(archive.GetEntry("sample.appxsym")!.Open(), ZipArchiveMode.Create))
            symbols.CreateEntry("other.pdb");

        Rejects(() => Package.Verify(path, config), "SnapCopy.pdb");
        WriteEntry(path, "extra.txt", "unexpected");
        Rejects(() => Package.Verify(path, config), "symbols archive");
    }

    public static void Artwork(string root)
    {
        string source = Combine(root, "source"), output = Directory.CreateDirectory(Combine(root, "listing")).FullName;
        Listing.Export(source);
        File.WriteAllText(Combine(output, "Desktop.png"), "Previous overview");
        File.WriteAllText(Combine(output, "AppTile.png"), "Previous tile");
        Listing.Export(output, source);

        string[] images =
        [
            "01-choose-files.png", "02-review-files.png", "03-photo-preview.png", "04-uploading-files.png",
            "05-ready-to-share.png", "AppTile.png", "snap-copy-super-hero-3840x2160.png"
        ];
        Check(Directory.GetFiles(output, "*.png").Select(GetFileName).Order().SequenceEqual(images.Order()),
            "Listing contains exactly the five screenshots, app tile and hero image");

        foreach (string file in images.Append("LISTING.md"))
            Check(File.ReadAllBytes(Combine(output, file)).SequenceEqual(File.ReadAllBytes(Combine("docs/store", file))),
                $"Exported {file} matches the source");

        Check(File.ReadAllBytes(Combine(output, "PRIVACY.md")).SequenceEqual(File.ReadAllBytes("PRIVACY.md")),
            "Exported privacy notes match the source");

        string tile = Combine(source, "AppTile.png"), hero = Combine(source, images[^1]);
        File.Copy(tile, hero, true);
        Rejects(() => Listing.Export(output, source), "3840 x 2160");
        File.Copy(Combine(source, images[0]), tile, true);
        Rejects(() => Listing.Export(output, source), "300 x 300");
        File.Copy(Combine(output, "AppTile.png"), Combine(source, images[0]), true);
        Rejects(() => Listing.Export(output, source), "1920 x 1080");
        File.WriteAllText(Combine(source, images[0]), "Invalid image");
        Rejects(() => Listing.Export(output, source), images[0]);
        File.Delete(Combine(source, images[0]));
        Rejects(() => Listing.Export(output, source), images[0]);
        Check(File.ReadAllBytes(Combine(output, images[0])).SequenceEqual(File.ReadAllBytes(Combine("docs/store", images[0]))),
            "Invalid artwork leaves the last good listing intact");
    }

    private static void EditArchiveCopy(string source, string destination, Action<ZipArchive> edit)
    {
        // Keep the copy open so another process cannot lock it before the edit.
        using var copy = File.Create(destination);
        using (var input = File.OpenRead(source))
            input.CopyTo(copy);

        copy.Position = 0;
        using var zip = new ZipArchive(copy, ZipArchiveMode.Update);
        edit(zip);
    }

    public static void Archive(string root, string upload, string configPath)
    {
        var config = PackageConfig.Store(configPath);
        Package.Verify(upload, config);

        string original = Combine(root, "original.msix"), changed = Combine(root, "changed.msix");
        string noSymbols = Combine(root, "changed.msixupload");

        using (var outer = ZipFile.OpenRead(upload))
            outer.Entries.Single(e => e.Name.EndsWith(".msix")).ExtractToFile(original);

        EditArchiveCopy(upload, noSymbols, outer => outer.Entries.Single(e => e.Name.EndsWith(".appxsym")).Delete());

        Rejects(() => Package.Verify(noSymbols, config), "symbols archive");
        Rejects(() => Package.Verify(original, config with { PackageName = "Wrong.Identity" }), "Package identity");
        Rejects(() => Package.Verify(original, config with { Version = "99.0.0.0" }), "Package version");
        Rejects(() => Package.Verify(original, config with { PublisherDisplayName = "Wrong" }), "Publisher display name");
        Rejects(() => Package.Verify(original, config with { PrivacyPolicyUrl = "https://snapcopy.cc/other" }), "Privacy URL");

        foreach (string name in new[]
        {
            "ShellExtension/SnapCopy.ShellExtension.dll", "Assets/StoreLogo.scale-100.png", "Licenses/QRCoder.txt",
            "Assets/Fonts/OpenSans-Regular.ttf", "Assets/Fonts/OpenSans-SemiBold.ttf",
            "Assets/Fonts/OpenSans-Bold.ttf", "Licenses/OpenSans.txt",
            "libsodium.dll", "libwebp.dll", "libsharpyuv.dll", "Assets/English.txt"
        })
        {
            EditArchiveCopy(original, changed, zip => zip.GetEntry(name)!.Delete());
            Rejects(() => Package.Verify(changed, config), name);
        }

        EditArchiveCopy(original, changed, zip =>
        {
            using var exe = zip.GetEntry("SnapCopy.exe")!.Open();
            exe.Position = 65536;
            int value = exe.ReadByte();
            exe.Position--;
            exe.WriteByte((byte)(value ^ 1));
        });

        Rejects(() => Package.Verify(changed, config), "Block map hash mismatch");

        EditArchiveCopy(original, changed, zip => zip.CreateEntry("missing-from-map.txt"));
        Rejects(() => Package.Verify(changed, config), "Missing block map entry");
        EditArchiveCopy(original, changed, zip => zip.CreateEntry("LICENSE"));
        Rejects(() => Package.Verify(changed, config), "Duplicate package file");
        EditArchiveCopy(original, changed, zip =>
        {
            var map = Package.ReadXml(zip, "AppxBlockMap.xml");
            var file = map.Elements().First();
            file.AddAfterSelf(new XElement(file));
            using var stream = zip.GetEntry("AppxBlockMap.xml")!.Open();
            stream.SetLength(0);
            map.Save(stream);
        });
        Rejects(() => Package.Verify(changed, config), "Duplicate or unexpected block map file");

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
            EditArchiveCopy(original, changed, zip =>
            {
                using var stream = zip.GetEntry("AppxManifest.xml")!.Open();
                stream.SetLength(0);
                copy.Save(stream);
            });
            Rejects(() => Package.Verify(changed, expected), reason);
        }

        ChangeManifest(m => m.Element(ns + "Capabilities")!.Add(new XElement(ns + "Capability",
            new XAttribute("Name", "broadFileSystemAccess"))), "reviewed capabilities", config);
        ChangeManifest(m => m.Descendants(ns + "Capability").Single().Remove(), "Internet access", config);
        ChangeManifest(m => m.Descendants(m.GetNamespaceOfPrefix("uap")! + "VisualElements").Single()
            .SetAttributeValue("AppListEntry", "none"), "visible in Start", config);

        var other = config with { PackageName = "Changed.PackageIdentity" };
        ChangeManifest(m => m.Element(ns + "Identity")!.SetAttributeValue("Name", other.PackageName), "Native command", other);
    }
}
