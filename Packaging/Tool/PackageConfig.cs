using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

internal sealed record PackageConfig(string PackageName, string Publisher, string PublisherDisplayName,
    string Version, string PrivacyPolicyUrl) {

    private const string Preview = "SnapCopy.StorePreview";

    private static PackageConfig Source() {

        var package = XElement.Load("Packaging/Package.appxmanifest");
        var identity = Package.RequiredElement(package, Package.Foundation + "Identity");
        var properties = Package.RequiredElement(package, Package.Foundation + "Properties");
        using var settings = JsonDocument.Parse(File.ReadAllText("AppSettings.json"));

        return new(Package.RequiredAttribute(identity, "Name"), Package.RequiredAttribute(identity, "Publisher"),
            Package.RequiredElement(properties, Package.Foundation + "PublisherDisplayName").Value,
            Package.RequiredAttribute(identity, "Version"), settings.RootElement.GetProperty("privacyPolicyUrl").GetString() ?? "");
    }

    public static PackageConfig Store(string path) {

        var source = Source();
        ValidateVersion(source.Version);
        var app = XElement.Load("Package.appxmanifest");

        if ((string?)app.Element(Package.Foundation + "Identity")?.Attribute("Version") != source.Version) {
            throw new InvalidDataException("The app and packaging manifests must have the same release version.");
        }

        if (path == "--preview") {
            var preview = source with { PackageName = Preview, PublisherDisplayName = "Snap Copy Development" };
            preview.Validate();

            return preview;
        }

        if (!File.Exists(path)) {
            throw new FileNotFoundException(
                $"Copy Packaging/StoreConfig.example.json to {path} and confirm the Partner Center identity, or use -Preview.");
        }

        var config = JsonSerializer.Deserialize<PackageConfig>(File.ReadAllText(path), JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing Store configuration.");

        config.Validate();

        if (config.PackageName.Equals(Preview, StringComparison.OrdinalIgnoreCase) ||
            config.PackageName.Equals(source.PackageName, StringComparison.OrdinalIgnoreCase) ||
            config.Publisher.Equals(source.Publisher, StringComparison.OrdinalIgnoreCase)) {
            throw new InvalidDataException("The local development identity cannot be submitted to the Store.");
        }

        if (System.Version.Parse(config.Version) < System.Version.Parse(source.Version)) {
            throw new InvalidDataException($"Store version {config.Version} is older than the source release {source.Version}.");
        }

        return config;
    }

    private static void ValidateVersion(string version) {

        if (!System.Version.TryParse(version, out var v) || v.Revision != 0 || v.ToString() != version ||
            v.Major is < 1 or > 65535 || v.Minor > 65535 || v.Build > 65535) {
            throw new InvalidDataException("Use a four-part version with a zero final component.");
        }
    }

    private void Validate() {

        if (string.IsNullOrWhiteSpace(PublisherDisplayName) || string.IsNullOrWhiteSpace(PrivacyPolicyUrl) ||
            string.IsNullOrWhiteSpace(PackageName) || string.IsNullOrWhiteSpace(Publisher) || string.IsNullOrWhiteSpace(Version)) {
            throw new InvalidDataException("Missing packageName, publisher, publisherDisplayName, version or privacyPolicyUrl.");
        }

        if (!Regex.IsMatch(PackageName, @"\A[A-Za-z0-9.-]{3,50}\z") ||
            !Regex.IsMatch(Publisher, @"\ACN=.+\z", RegexOptions.IgnoreCase)) {
            throw new InvalidDataException("Check the package name and full publisher value starting with CN=.");
        }

        ValidateVersion(Version);

        if (!Uri.TryCreate(PrivacyPolicyUrl, UriKind.Absolute, out var policy) || policy.Scheme != "https" ||
            policy.IsLoopback || policy.UserInfo.Length > 0 || Regex.IsMatch(policy.Host, @"(^|\.)example\.(com|org|net)$")) {
            throw new InvalidDataException("privacyPolicyUrl must be a public HTTPS URL.");
        }

        if (policy.Host == "snapcopy.cc" && policy.AbsolutePath == "/") {
            throw new InvalidDataException("Use the direct privacy policy URL https://snapcopy.cc/privacy-policy.");
        }
    }

    public void WriteManifest(string source, string destination) {

        var manifest = XElement.Load(source);
        var identity = Package.RequiredElement(manifest, Package.Foundation + "Identity");
        var properties = Package.RequiredElement(manifest, Package.Foundation + "Properties");
        var app = Package.Application(manifest);

        identity.SetAttributeValue("Name", PackageName);
        identity.SetAttributeValue("Publisher", Publisher);
        identity.SetAttributeValue("Version", Version);
        properties.SetElementValue(Package.Foundation + "PublisherDisplayName", PublisherDisplayName);
        Package.RequiredElement(app, Package.Uap + "VisualElements").SetAttributeValue("AppListEntry", "default");
        manifest.Save(destination);
    }
}
