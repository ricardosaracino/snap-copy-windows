using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

internal sealed record PackageConfig(string PackageName, string Publisher, string PublisherDisplayName,
    string Version, string PrivacyPolicyUrl) {

    private const string Preview = "SnapCopy.StorePreview";
    private static readonly XNamespace Foundation = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    private static PackageConfig Source() {

        var package = XElement.Load("Packaging/Package.appxmanifest");
        var identity = package.Element(Foundation + "Identity")!;
        using var settings = JsonDocument.Parse(File.ReadAllText("AppSettings.json"));

        return new((string)identity.Attribute("Name")!, (string)identity.Attribute("Publisher")!,
            package.Element(Foundation + "Properties")!.Element(Foundation + "PublisherDisplayName")!.Value,
            (string)identity.Attribute("Version")!, settings.RootElement.GetProperty("privacyPolicyUrl").GetString()!);
    }

    public static PackageConfig Store(string path) {

        var source = Source();
        var app = XElement.Load("Package.appxmanifest");

        if ((string?)app.Element(Foundation + "Identity")?.Attribute("Version") != source.Version) {
            throw new InvalidDataException("The app and packaging manifests must have the same release version.");
        }

        if (path == "--development") {
            var preview = source with { PackageName = Preview, PublisherDisplayName = "Snap Copy Development" };
            preview.Validate();

            return preview;
        }

        if (!File.Exists(path)) {
            throw new FileNotFoundException(
                $"Copy Packaging/StoreConfig.example.json to {path} and confirm the Partner Center identity, or use -Development.");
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

    public static PackageConfig Sideload(string version, string publisher) {

        ValidateVersion(version);

        return Source() with { Version = version, Publisher = publisher };
    }

    private static void ValidateVersion(string version) {

        if (!System.Version.TryParse(version, out var v) || v.Revision != 0 || v.ToString() != version ||
            v.Major is < 1 or > 65535 || v.Minor > 65535 || v.Build > 65535) {
            throw new InvalidDataException("Use a four-part version with a zero final component, such as 1.2.4.0.");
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
        var identity = manifest.Element(Foundation + "Identity")!;

        identity.SetAttributeValue("Name", PackageName);
        identity.SetAttributeValue("Publisher", Publisher);
        identity.SetAttributeValue("Version", Version);
        manifest.Element(Foundation + "Properties")!.SetElementValue(Foundation + "PublisherDisplayName", PublisherDisplayName);
        manifest.Save(destination);
    }
}
