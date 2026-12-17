global using System.IO;
global using static System.IO.Path;
using System.Diagnostics;
using System.Text.Json;

internal static class Program {

    [STAThread]
    private static int Main(string[] args) {

        try {

            switch (args) {
                case ["store" or "validate", var path]:
                    bool development = path == "--development";
                    var config = PackageConfig.Store(path);
                    Console.WriteLine($"Valid configuration for {config.PackageName} {config.Version} ({config.PrivacyPolicyUrl}).");

                    if (args[0] == "store") {
                        BuildStore(config, development);
                    }

                    break;

                case ["sideload", var stage, var version, var publisher]:
                    BuildSideload(stage, version, publisher);
                    break;

                case ["listing"]:
                    Listing.Export();
                    break;

                case ["bundle"]:
                    Bundle.Update("releases/latest/download");
                    break;

                case ["bundle", var directory]:
                    Bundle.Update(directory);
                    break;

                default:
                    throw new ArgumentException("Use Build-Store.ps1, Build-Sideload.ps1, or run the listing or bundle command.");
            }

            return 0;

        } catch (Exception error) {

            Console.Error.WriteLine(error.Message);

            return 1;
        }
    }

    private static void BuildStore(PackageConfig config, bool development) {

        string mode = development ? "Development" : "Submission";
        string generated = Combine("obj/Store", mode);
        string stage = GetFullPath(Combine(generated, "Packages"));
        string name = $"SnapCopy.Package_{config.Version}_x64";
        string upload = Combine(stage, name + ".msixupload");
        string testDir = Combine(stage, name + "_Test");
        string test = Combine(testDir, name + ".msix");

        DateTime started = DateTime.UtcNow.AddSeconds(-2);

        Build(config, generated, stage, "StoreUpload");

        foreach (string file in new[] { upload, test }) {
            if (!File.Exists(file) || File.GetLastWriteTimeUtc(file) < started) {
                throw new InvalidDataException($"The build did not produce a fresh {file}.");
            }
        }

        Package.Verify(upload, config);
        Package.Verify(test, config, Combine(testDir, "Dependencies/x64"));

        // WAP deletes the previous build's outputs on Rebuild, even when switching identities.
        // Keep verified releases outside its staging area.
        string output = Directory.CreateDirectory(Combine("bin/Store", mode)).FullName;

        if (!development) {
            Listing.Export();
        }

        foreach (string file in Directory.EnumerateFiles(testDir, "*", SearchOption.AllDirectories)) {
            string destination = Combine(output, GetRelativePath(stage, file));
            Directory.CreateDirectory(GetDirectoryName(destination)!);
            File.Copy(file, destination, true);
        }

        string result = Combine(output, GetFileName(upload));
        File.Copy(upload, result, true);
        File.WriteAllText(result + ".sha256", Bundle.Checksum(result));
        Console.WriteLine($"Verified {result}\nCertification test package: {Combine(output, GetRelativePath(stage, test))}");
    }

    private static void BuildSideload(string stage, string version, string publisher) {

        var config = PackageConfig.Sideload(version, publisher);
        string output = Combine(stage, "Build");

        Build(config, Combine(stage, "Manifests"), output, "SideloadOnly");

        string package = Directory.EnumerateFiles(output, "SnapCopy.Package_*.msix", SearchOption.AllDirectories).Single();
        string dependencies = Combine(GetDirectoryName(package)!, "Dependencies/x64");
        var runtimes = Package.Verify(package, config, dependencies);

        string download = Combine(stage, "Download");

        Directory.CreateDirectory(Combine(download, "Dependencies/x64"));
        File.Copy(package, Combine(download, Bundle.Installer));

        foreach (string file in runtimes) {
            File.Copy(file, Combine(download, "Dependencies/x64", GetFileName(file)));
        }
    }

    // The UWP app, native command and WAP project must all use the same identity.
    private static void Build(PackageConfig config, string generated, string output, string mode) {

        string root = Directory.CreateDirectory(generated).FullName;
        string app = Combine(root, "App.appxmanifest"), package = Combine(root, "Package.appxmanifest");
        string settings = Combine(root, "AppSettings.json");

        config.WriteManifest("Package.appxmanifest", app);
        config.WriteManifest("Packaging/Package.appxmanifest", package);

        if (mode == "SideloadOnly") {
            File.Copy("AppSettings.json", settings);
        } else {
            File.WriteAllText(settings, JsonSerializer.Serialize(new { privacyPolicyUrl = config.PrivacyPolicyUrl }));
        }

        string vswhere = Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            @"Microsoft Visual Studio\Installer\vswhere.exe");
        var locate = new ProcessStartInfo(vswhere, ["-latest", "-products", "*", "-requires",
            "Microsoft.VisualStudio.ComponentGroup.UWP.BuildTools", "-property", "installationPath"]) {
            RedirectStandardOutput = true
        };

        using var locator = Process.Start(locate)!;
        string install = locator.StandardOutput.ReadToEnd().Trim();
        locator.WaitForExit();

        if (locator.ExitCode != 0 || install.Length == 0) {
            throw new InvalidOperationException("Install Visual Studio UWP Build Tools and Windows Application Packaging Project tools.");
        }

        // A full rebuild clears the cached upload manifest when switching identities.
        string msbuild = Combine(install, @"MSBuild\Current\Bin\amd64\MSBuild.exe");
        using var build = Process.Start(msbuild, [
            @"Packaging\SnapCopy.Package.wapproj", "/restore", "/t:Rebuild", "/v:minimal",
            "/p:Configuration=Release", "/p:Platform=x64", "/p:AppxPackageSigningEnabled=false",
            $"/p:UapAppxPackageBuildMode={mode}", $"/p:AppxPackageDir={output}\\",
            $"/p:SnapCopyAppManifest={app}", $"/p:SnapCopyPackageManifest={package}", $"/p:SnapCopyAppSettings={settings}"
        ])!;

        build.WaitForExit();

        if (build.ExitCode != 0) {
            throw new InvalidOperationException($"Packaging failed with exit code {build.ExitCode}.");
        }
    }
}
