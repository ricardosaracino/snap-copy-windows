# Microsoft Store update for Snap Copy

Use the existing [Snap Copy product](https://apps.microsoft.com/detail/9N5R51NHG5RN) in [Partner Center](https://partner.microsoft.com/dashboard). The current release candidate is **1.2.4.0** for x64 Windows desktops. See the [verification record](AUDIT.md) for completed checks and outstanding tests.

## Confirm the release

| Field                  | Value                                             |
| ---------------------- | ------------------------------------------------- |
| Store ID               | `9N5R51NHG5RN`                                    |
| Package name           | `SnapCopy.SnapCopy`                               |
| Publisher              | `CN=4DD4191A-4972-42CF-B99D-7190391B892D`         |
| Publisher display name | Snap Copy                                         |
| Package family         | `SnapCopy.SnapCopy_ew3debd04epa4`                 |
| Minimum OS             | Windows 10 build 17763 on x64                     |
| Privacy policy         | https://snapcopy.cc/privacy-policy                |
| Support                | [support@snapcopy.cc](mailto:support@snapcopy.cc) |

1. Check **Product management → Product identity** against the table. Confirm the version exceeds any existing package for this architecture, including unpublished submissions and flights. The [Store reserves the fourth version component](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements#package-version-numbering) and requires zero there.
2. On a fresh checkout, copy [StoreConfig.example.json](../../Packaging/StoreConfig.example.json) to `Packaging/StoreConfig.json`. Existing checkouts should update the local version and direct policy URL. The local file is ignored by Git. Forks need their own identity, listing and policy.
3. For a new version, update both source manifests, both Store configurations, [the release notes](LISTING.md) and the examples below together. The build rejects different source manifest versions and a Store version older than the source.
4. Review the [privacy checklist](PRIVACY-CHECKLIST.md). The revised notice asks users who previously approved uploads to review it again. **Cancel** sends nothing. **Privacy & sharing → Ask before uploading again** resets the saved choice.

## Build on Windows

Use Windows PowerShell and Visual Studio 2022 or Build Tools with UWP C# tools, Windows Application Packaging Project tools, MSVC v143 x64/x86 and Windows SDK 10.0.19041.0. Install the .NET 9 SDK for packaging and tests. Run commands at the repository root.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -ValidateOnly
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1
```

The [packaging tool](../../Packaging/Tool/Program.cs) generates manifests and settings under `obj/Store/Submission` and rebuilds [SnapCopy.Package](../../Packaging/SnapCopy.Package.wapproj). The [UWP project](../../snap-copy-windows.csproj) and native command use the same generated identity and version. The checked-in manifests retain the local `SnapCopy.Explorer` identity. The native command requires x64 Explorer.

For an optional preview, use `Build-Store.ps1 -Development`. This compiles the same Release code under `SnapCopy.StorePreview` in `bin/Store/Development`. Keep preview builds and direct-download installers out of Partner Center.

## Submission files

The submission build writes the following files under `bin/Store/Submission`.

| Path                                             | Purpose                                                                           |
| ------------------------------------------------ | --------------------------------------------------------------------------------- |
| `SnapCopy.Package_1.2.4.0_x64.msixupload`        | Upload this archive to **Packages**. It contains the MSIX and debugging symbols.  |
| `SnapCopy.Package_1.2.4.0_x64.msixupload.sha256` | Verify the archive after copying it to another machine.                           |
| `SnapCopy.Package_1.2.4.0_x64_Test/`             | Local .NET Native test package, dependencies and deployment tools.                |
| `Listing/Desktop.png`                            | 1536 × 864 desktop screenshot showing the upload and result side by side.         |
| `Listing/AppTile.png`                            | 300 × 300 app tile.                                                               |
| `Listing/LISTING.md`                             | English listing, release notes, caption, test steps and capability justification. |

The [listing exporter](../../Packaging/Tool/Listing.cs) places the existing sample window captures at native resolution and copies the app tile and listing text. Refresh the captures in `docs/images` if the transfer UI changes. Review the [Store image guidance](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images) and regenerate the listing alone after editing its text or screenshots.

```powershell
dotnet run --project Packaging/Tool -- listing
```

## Validate and certify

The build runs the [package checks](../../Packaging/Tool/Package.cs) on the upload and local test MSIX. It checks identity, version, architecture, runtime requirements, activation contracts, permissions, the Explorer command, UI assets, notices and policy settings. It verifies the file contents against each package's SHA-256 block map. The upload must contain matching symbols. The companion x64 runtime files must satisfy the test manifest.

Use the following commands for the archive regression suite and the Explorer checks. The latter load native code, so only pass a trusted local build. These tests do not install the package or upload any files.

```powershell
$base = 'SnapCopy.Package_1.2.4.0_x64'
$folder = '.\bin\Store\Submission'
$upload = Join-Path $folder "$base.msixupload"
$test = Join-Path $folder "$($base)_Test\$base.msix"

dotnet run --configuration Release --project tests/Packaging.Tests -- $upload
dotnet run --configuration Release --project tests/ShellExtension.Tests -- --package $upload
dotnet run --configuration Release --project tests/ShellExtension.Tests -- --package $test
```

Run [Windows App Certification Kit](https://learn.microsoft.com/en-us/windows/uwp/debug-test-perf/windows-app-certification-kit) in an elevated, interactive PowerShell on a test machine with the required development and deployment setup. Use the local test MSIX. The Store build leaves package signing to Microsoft. If local deployment requires a trusted signature, use a separate signed test copy with a matching publisher.

```powershell
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
$test = Resolve-Path .\bin\Store\Submission\SnapCopy.Package_1.2.4.0_x64_Test\SnapCopy.Package_1.2.4.0_x64.msix
$report = Join-Path $PWD 'bin\Store\certification.xml'
& $kit reset
if ($LASTEXITCODE) { throw 'Certification Kit reset failed.' }
$started = Get-Date
& $kit test -appxpackagepath $test -reportoutputpath $report
if ($LASTEXITCODE -or (Get-Item -LiteralPath $report -ErrorAction Stop).LastWriteTime -lt $started) {
    throw 'Check the Certification Kit output and report before submitting.'
}
```

Review every result in `bin/Store/certification.xml`. Test a fresh install, an update from the current Store version and uninstall on supported Windows versions. Exercise both share commands with non-sensitive sample files, review the consent and reset flow, check retries and partial failures, then scan the QR code and open the copied link. Check the deployed Explorer command with `dotnet run --project tests/ShellExtension.Tests`.

## Submit in Partner Center

1. Start an update for the existing product and upload only the submission `.msixupload` on the **Packages** page. Review the reported version, publisher, device targeting and validation results.
2. Use [the listing](LISTING.md) for the English description, features, release notes, [keywords](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/add-additional-information), screenshot caption, support and privacy fields. Attach the desktop screenshot and optional app tile separately.
3. Add the reviewer steps and [restricted capability](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations) explanation from the listing. The native Explorer extension requires `runFullTrust`. The UWP app uses `internetClient` for the HTTPS upload.
4. Review age ratings, markets, pricing, availability and rollout settings. Resolve warnings and review the final listing before submitting for certification.

The build and tests leave the live product unchanged.
