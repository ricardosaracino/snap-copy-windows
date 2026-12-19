# Snap Copy for Windows

Send files from a Windows PC to a phone or another device. Drop files into Snap Copy or right-click them in File Explorer, review the selection, then share one QR code or download link. No account is required.

**[Download Snap Copy for Windows from the Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN)**

[Install from source](#install-from-source) · [Store build](#microsoft-store-build) · [Privacy](PRIVACY.md) · [Support](mailto:support@snapcopy.cc) · [MIT license](LICENSE)

![A photo preview in Snap Copy beside the QR code and download link for a completed transfer](docs/snap-copy-windows.png)

The two windows show successive stages of a simulated transfer using [14 sample photos](tests/fixtures/photos/README.md). The example QR code and link are inactive.

## Share files

Install [Snap Copy](https://apps.microsoft.com/detail/9N5R51NHG5RN) on **Windows 10 build 17763 or later, or Windows 11, x64**. The Microsoft Store handles updates. Uploads and downloads require an internet connection.

| Where you start   | What to do                                                                                                           |
| ----------------- | -------------------------------------------------------------------------------------------------------------------- |
| Start → Snap Copy | [Drop files into the window](docs/store/01-choose-files.png) or select **Choose files**.                             |
| File Explorer     | Right-click files and select **Share with Snap Copy**. Repeat to add files from other folders to the open selection. |
| Windows Share     | Select **Share → Snap Copy** to review a separate selection.                                                         |

1. [Check the file count and total size](docs/store/02-review-files.png). Hover over a thumbnail for a [larger photo preview](docs/store/03-photo-preview.png). Select **×** to remove an item from the list. The original stays on disk.
2. Select **Upload**. If the upload notice appears, review it and choose **Upload** to continue or **Cancel** to return to the list.
3. Keep the window open and [follow the upload](docs/store/04-uploading-files.png). Snap Copy retries each failed file once and continues with the remaining files.
4. When [Ready to share](docs/store/05-ready-to-share.png) appears, scan the QR code or choose **Copy link**. Save the link before selecting **Done** to close the window.

Choose individual files or compress a folder into a ZIP first. Snap Copy keeps the first file with a given name, ignoring case. Rename a file to include both copies. Once uploading starts, a new selection from Explorer leaves the active transfer and its link in place. Finish the current transfer before starting another.

If only some files upload, the link covers the successful ones. Check the failure details and share the others again separately. If every file fails, no link appears.

**Anyone with the link or QR code can download the files.** The service can read uploads and schedules cleanup after about an hour. Keep your originals. To review the notice or reset approval, open **Privacy & sharing** on the selection screen. See [Windows sharing and privacy](PRIVACY.md) and the [service privacy policy](https://snapcopy.cc/privacy-policy).

## Install from source

Enable Windows Developer Mode for local registration. Install Visual Studio 2022 or Build Tools with UWP C# tools, Windows Application Packaging Project tools, MSVC v143 x64/x86 and Windows SDK 10.0.19041.0. The Store packaging tool and console tests use the .NET 9 SDK.

From the repository root, run this command in Windows PowerShell.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Run-SnapCopy.ps1
```

[Run-SnapCopy.ps1](Run-SnapCopy.ps1) builds the Debug x64 package, registers it for the current user, refreshes Explorer and launches Snap Copy. Run it again to update. Finish any transfers first because registration closes the running app. Use `-NoLaunch` to skip opening the window or `-SkipBuild` to register the last local build. Keep the registered layout in `bin\x64\Debug\PackagedLocal` in place.

The local app (`SnapCopy.Explorer`) and Store app (`SnapCopy.SnapCopy`) have separate settings. Installing both can show duplicate share commands. Check which build you are testing before sharing files.

If Windows reports [`0x80073CFB`](https://learn.microsoft.com/en-us/windows/win32/appxpkg/troubleshooting) during local registration, check `Get-AppxPackage -Name SnapCopy.Explorer | Select-Object Version, IsDevelopmentMode`. A previously installed package with the same identity can block development registration. Finish any transfers and save anything you need before removing that older installation. Uninstalling can clear its local settings.

In Visual Studio, open [snap-copy-windows.sln](snap-copy-windows.sln), select **Debug**, **x64** and **Local Machine**, then deploy **SnapCopy.Package**. To build without registering the app, run this command in Visual Studio 2022 Developer PowerShell.

```powershell
msbuild .\Packaging\SnapCopy.Package.wapproj /restore /p:Configuration=Debug /p:Platform=x64
```

## Development

The [UWP app](App.xaml.cs) handles Start, Windows Share and file activation. The [native Explorer command](ShellExtension/ShareCommand.cpp) uses `IExplorerCommand` in a Windows COM surrogate. It checks the selection and passes files to the app through Windows file activation. The reserved `.snapcopy` association enables this without claiming common file types. The [packaging manifest](Packaging/Package.appxmanifest) adds packaged COM registration and `runFullTrust` to the [app contracts](Package.appxmanifest).

[FileSelection.cs](FileSelection.cs) orders files by modification time, oldest first. Ties keep selection order. After [approval](UploadPrivacy.cs), the app sends each file as multipart field `file` to `https://snapcopy.cc/api/upload/{uuid}`. A transfer uses one new UUID. The client requires a successful HTTP response and a nonempty `encFilename` in the JSON receipt.

[Progress](TransferProgress.cs) combines confirmed bytes and the current attempt. A [retry](UploadRetry.cs) resets unconfirmed progress. Empty selections cannot upload. Transfers containing only empty files use the completed count. After at least one success, QRCoder generates a QR code for `https://snapcopy.cc/download/{uuid}`.

### Checks

Follow [AGENTS.md](AGENTS.md) for formatting, lint and build checks. Run the offline suites from the repository root.

```powershell
dotnet run --project tests/UploadRetry.Tests
dotnet run --project tests/ActivationError.Tests
dotnet run --project tests/Packaging.Tests
```

The suites cover selection, photo previews, retry and progress behavior, activation errors, Store configuration, dependencies, checksums and listing files. The [Store guide](docs/store/SUBMISSION.md#validate-and-certify) covers package and Explorer tests.

For UI changes, check drag-and-drop, scrolling, file removal, duplicate names, thumbnail placement near the edges, and narrow windows. Try all three entry points. Confirm that canceling the upload notice preserves the selection and sends nothing. Use non-sensitive samples for any live test.

## Microsoft Store build

Microsoft Store is the distribution channel for Snap Copy. Use a preview to exercise Store packaging with a separate identity and no Partner Center configuration.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -Preview
```

The [packaging tool](Packaging/Tool/Program.cs) verifies the upload archive and companion test package under `bin\Store\Preview`. It leaves the registered app unchanged. For a release, follow the [submission guide](docs/store/SUBMISSION.md) to configure the reserved identity, review the [listing and seven images](docs/store/LISTING.md#listing-assets), build the upload and complete certification checks.

## Credits and license

Snap Copy for Windows works with the [web app](https://github.com/ricardosaracino/snap-copy) and [API](https://github.com/ricardosaracino/snap-copy-api). The [Windows icons](Assets/README.md) derive from the [web app icon](https://github.com/ricardosaracino/snap-copy/blob/main/src/icon.png) under its [MIT license](Assets/LICENSE.txt). The screenshot photos are credited in the [sample photo list](tests/fixtures/photos/README.md).

The package includes notices for [QRCoder](Licenses/QRCoder.txt), [.NET](Licenses/DotNet.txt) and [third-party components](Licenses/DotNet-ThirdParty.txt).

Copyright © 2026 Ricardo Saracino. Licensed under the [MIT License](LICENSE).
