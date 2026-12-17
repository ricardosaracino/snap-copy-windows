# Snap Copy for Windows

Share files from Windows File Explorer to your phone with a QR code.

[Get Snap Copy from Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN) · [Privacy policy](https://snapcopy.cc/privacy-policy) · [Contact support](mailto:support@snapcopy.cc)

Right-click one or more files and choose **Share with Snap Copy**. Keep the window open while the files upload. When **Ready to share** appears, scan the QR code with your phone or choose **Copy link**.

| [![Snap Copy uploading the first of two files with 45% overall progress](./docs/images/uploading-files.png)](./docs/images/uploading-files.png) | [![Snap Copy showing the QR code and download link for two uploaded files](./docs/images/ready-to-share.png)](./docs/images/ready-to-share.png) |
| :---------------------------------------------------------------------------------------------------------------------------------------------: | :---------------------------------------------------------------------------------------------------------------------------------------------: |

## Features

- Right-click one or more files and choose **Share with Snap Copy** directly in the Windows 11 context menu.
- Continue using **Share → Snap Copy** from the Windows share dialog or Explorer toolbar.
- See the current filename and overall upload percentage during transfers.
- Scan a QR code or copy the download link after uploading.
- Automatically retry each failed file once, then continue uploading the remaining files.
- See the uploaded file count and any failure details after the progress bar disappears.
- Share any file type; folders and duplicate filenames are rejected before uploading.
- Review what the service receives before the first transfer and reset your choice through **Privacy & sharing**.

## Requirements

- Windows 10, build 17763 or later, or Windows 11, on **x64**.
- An internet connection for uploads and downloads.
- To build: Visual Studio 2022 with the UWP C# development tools, Windows Application Packaging Project tools, **MSVC v143 x64/x86 C++ build tools**, and Windows SDK **10.0.19041.0**.
- The [release packaging tool](Packaging/Tool) and console tests use the **.NET 9 SDK**.
- Windows 11 provides the modern context menu; Windows 10 uses its classic context menu.
- Windows **Developer Mode** enabled for local development deployment. Store installations do not require it.

## Install from Microsoft Store

Open [Snap Copy](https://apps.microsoft.com/detail/9N5R51NHG5RN) on your x64 Windows PC and choose **Install**. Windows manages updates. Open File Explorer to start sharing. Launching Snap Copy from Start shows instructions and privacy controls.

The Store app (`SnapCopy.SnapCopy`) and direct download (`SnapCopy.Explorer`) have separate identities and settings. If both are installed, you may see duplicate share commands. Finish any transfers before removing an older copy.

## Build and deploy

1. Clone the repository:

   ```powershell
   git clone https://github.com/ricardosaracino/snap-copy-windows.git
   cd snap-copy-windows
   ```

2. Open [snap-copy-windows.sln](snap-copy-windows.sln) in Visual Studio and restore NuGet packages.
3. Select **Debug**, **x64**, and **Local Machine**.
4. Set **SnapCopy.Package** as the startup project, then build and deploy it to register the app, its Explorer command, and its share target with Windows.

To build and redeploy locally from PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Run-SnapCopy.ps1
```

The script registers the latest build and refreshes Explorer's associations. Changed development builds receive a higher local package revision so Windows refreshes the native command registration. Finish any active uploads before redeploying; deployment closes the running app. `-NoLaunch` skips opening the instructions window, and `-SkipBuild` deploys the most recently generated local package.

If you installed Snap Copy from an MSIX, Windows can block unpacked development registration with `0x80073CFB`. To keep your app settings, install a [newer signed package](releases/latest/download/BUILD.md#signing) with the same package name and publisher. Check the installed version first with `Get-AppxPackage -Name SnapCopy.Explorer | Select-Object Version`.

You can also build from a Visual Studio Developer PowerShell prompt:

```powershell
msbuild .\Packaging\SnapCopy.Package.wapproj /restore /p:Configuration=Debug /p:Platform=x64
```

Building alone does not register either entry point. Complete the deployment step before trying to share files, then open a fresh context menu. The native DLL is compiled and included automatically by [ShellExtension/Build.ps1](ShellExtension/Build.ps1).

The packaging project owns the native COM registration and `runFullTrust` capability. Package signing is disabled for local registration and Store upload; independently distributed installable MSIX files need their own signing setup.

## Installer for direct downloads

Build an x64 Release sideload package with its runtime dependencies and installation README:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Sideload.ps1
```

The installer is written to `releases/latest/download/SnapCopyExplorer-x64.msix`. That folder contains the installer, ZIP with all required runtimes, public test certificate when applicable, license, checksums, and all release documentation: the [installation instructions](releases/latest/download/README.md), [build and signing guide](releases/latest/download/BUILD.md), and [manual upload instructions](releases/latest/download/UPLOAD.md). Each successful build refreshes the download files, preserves the Markdown documents, and removes its temporary build files.

The default build is **unsigned** and must be signed before normal installation or public distribution. Commit the refreshed downloads and checksums together. Runtime packages are distributed inside the ZIP; their loose local copies are ignored by Git. Build metadata and test reports stay local and are excluded from Git and the installation ZIP. Private signing keys remain ignored.

## Microsoft Store builds

The current Store release candidate is **1.2.4.0** for x64. See [the Store submission guide](docs/store/SUBMISSION.md) for packaging, certification and upload steps. On a fresh checkout, copy `Packaging/StoreConfig.example.json` to `Packaging/StoreConfig.json` and confirm the identity, version and policy URL. Forks need their own Partner Center identity.

```powershell
# Optional packaging check with a separate development identity
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -Development

# Validate the Store configuration and build the submission
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -ValidateOnly
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1
```

The submission build produces a checked `.msixupload`, its SHA-256 checksum, a test MSIX with x64 dependencies and a `Listing` folder under `bin/Store/Submission`. The folder includes [listing text and release notes](docs/store/LISTING.md), a desktop screenshot and a 300 × 300 app tile. Only the submission `.msixupload` goes on the Partner Center **Packages** page. The build does not publish anything. Keep the `bin/Store/Development` preview for local testing.

## Usage

1. Select one or more files in File Explorer.
2. Right-click and choose **Share with Snap Copy**. Alternatively, open the Windows **Share** dialog from the context menu or toolbar and select **Snap Copy**.
3. On first use or after a disclosure update, review the upload notice and choose **Upload files**, or **Cancel** to send nothing. Keep the share window open while the files upload.
4. Once the QR code appears, scan it with your phone to open the download page, or choose **Copy link**.
5. Download the files, then choose **Done** to close the share window.

Launching Snap Copy from the Start menu displays usage instructions. Both Explorer entry points use the same upload, retry, progress, and QR-code flow.

![Snap Copy launch window with File Explorer sharing instructions and Privacy & sharing at the top right](docs/images/launch-instructions.png)

Launching the app again keeps an existing transfer screen and its link. Finish and close the current Explorer transfer before sharing another selection; the app prompts you if a transfer window is already open.

**Privacy & sharing** shows how files are transferred and lets you choose **Ask before uploading again**. Resetting applies to future transfers. It leaves existing uploads and active transfers alone. **Read the privacy policy** opens the [Snap Copy privacy policy](https://snapcopy.cc/privacy-policy) directly.

The app requests a **550 × 713** content area in effective pixels, matching the completed upload screen. Startup, uploading, and results use the same window size without resizing between states. Windows adds its title bar and frame and may constrain the size to fit the display. The privacy link stays at the top right on every screen. The progress bar disappears after uploading, and the result remains scrollable when needed.

If an upload fails, Snap Copy retries that file once from the beginning. A second failure appears in the failure details, and the remaining files continue uploading. The final QR code and link include the successfully uploaded files. To try failed files again, select them in File Explorer and start a new share. Closing the window does not preserve progress for a later session.

### File selection and sharing

- Select individual files, not folders. To share a folder, create a ZIP archive first.
- Filenames must be unique within a selection, including when compared without regard to letter case.
- Files go to `snapcopy.cc` over HTTPS. The service can read the files and generate image previews. Anyone with the link or QR code can access the files while available. The service schedules cleanup after about an hour. Keep your own copy and share only with intended recipients.

## How it works

Snap Copy is a C# Universal Windows Platform (UWP) app with a native File Explorer menu command. It also supports the Windows Share dialog.

Each share operation creates a new UUID and uploads files sequentially from oldest to newest by last-modified time. Files with the same timestamp keep their original selection order. Each file is sent as multipart form data:

```text
POST https://snapcopy.cc/api/upload/{uuid}
Multipart field: file
```

The app requires a successful HTTP response and a JSON receipt with a nonempty `encFilename` to count a file as uploaded. Once all files have been attempted, it uses QRCoder to generate a QR code if at least one upload succeeded:

```text
https://snapcopy.cc/download/{uuid}
```

[TransferProgress.cs](TransferProgress.cs) combines confirmed file bytes with the active upload attempt. It ignores repeated percentages and older progress notifications within an attempt. A failed attempt resets the display to the confirmed bytes. Selections containing only empty files use the completed file count. The percentage reaches 100% only after every file has a successful receipt.

The client uses `Microsoft.NETCore.UniversalWindowsPlatform` 6.2.14 and `QRCoder` 1.9.0. [App.xaml.cs](App.xaml.cs) defines the upload and download URLs. [Package.appxmanifest](Package.appxmanifest) declares UWP activation contracts, and [Packaging/Package.appxmanifest](Packaging/Package.appxmanifest) adds Explorer registration.

[ShellExtension/ShareCommand.cpp](ShellExtension/ShareCommand.cpp) implements `IExplorerCommand` in a native C++ DLL hosted by Windows' COM surrogate. It passes the selected shell items to the UWP file activation contract so Windows grants access to those files. A reserved `.snapcopy` association enables that contract without changing associations for common file types. The native command hides itself for folders or mixed file/folder selections. Its menu-state checks inspect shell attributes without opening files or contacting the upload service.

The application UI lives in [ShareView.xaml](ShareView.xaml), activation and transfer handling in [App.xaml.cs](App.xaml.cs), and the two-attempt retry policy in [UploadRetry.cs](UploadRetry.cs). Explorer and Windows Share use the same transfer-view setup. Activation handlers catch failures from setup and awaited uploads; [ActivationError.cs](ActivationError.cs) reports them through the share host or app window, including when either has already closed. Console test projects under `tests/` are separate from the packaged app.

## Contributing

Issues and pull requests are welcome. Include your Windows version, reproduction steps, and any error message when reporting a problem.

For changes to the share flow, build and deploy the app, then manually check:

1. Share two small files with distinct names through each entry point, confirm upload progress, scan the QR code, and download both files.
2. Interrupt an upload and confirm it is retried once. If both attempts fail, confirm the failed count increases and the remaining files are attempted.
3. Confirm that folders and duplicate filenames are rejected before uploading.
4. Check **Copy link**, **Done**, and the layout in a narrow window. The progress bar should disappear after completion. When all uploads fail, no QR code or share link should appear.
5. Reset the upload choice through **Privacy & sharing**, start a new transfer, and confirm that **Cancel** sends no files. Repeat and accept the disclosure to confirm uploading resumes normally.
6. Launch the app again while a transfer is open and confirm its screen remains visible. Share a second selection before closing the first and confirm the existing transfer and link are preserved.

Run the offline checks for progress, retries, activation errors, Store configuration and sideload bundles with the .NET 9 SDK.

```powershell
dotnet run --project tests/UploadRetry.Tests
dotnet run --project tests/ActivationError.Tests
dotnet run --project tests/Packaging.Tests
```

Use the .NET 9 SDK to check the native command's title, icon and selection rules. The first command loads the DLL from a trusted local build without registering it. The second tests the installed COM registration.

```powershell
dotnet run --project tests/ShellExtension.Tests -- --package .\bin\Store\Submission\SnapCopy.Package_1.2.4.0_x64.msixupload
dotnet run --project tests/ShellExtension.Tests
```

Add `-- --invoke` to the installed-command test to upload two generated sample files. This optional integration check contacts `snapcopy.cc` and retains its temporary sample folder until you remove it after the upload finishes.

These test commands do not upload files unless `--invoke` is supplied. The app itself has no preview or simulated-upload launch modes; use the real share flow for layout checks.

See the [bundle guide](releases/latest/download/BUILD.md#test-bundle-generation) for runtime recovery and archive integrity checks. To test a built submission, pass the upload to the [Store regression checks](docs/store/SUBMISSION.md#validate-and-certify). The [audit record](docs/store/AUDIT.md) lists previous results and their limits.

## Related projects and credits

- [Snap Copy web app](https://github.com/ricardosaracino/snap-copy)
- [Snap Copy API](https://github.com/ricardosaracino/snap-copy-api)

The package icons are derived from [the Snap Copy web app icon](https://github.com/ricardosaracino/snap-copy/blob/main/src/icon.png). Their MIT license is included in [Assets/LICENSE.txt](Assets/LICENSE.txt).

The [Windows icon assets](Assets/README.md) include scaled Start and Store logos, transparent taskbar variants for light and dark themes, and a multi-size ICO shared by the executable and Explorer command.

Packaged dependency notices are included in [Licenses/QRCoder.txt](Licenses/QRCoder.txt), [Licenses/DotNet.txt](Licenses/DotNet.txt), and [Licenses/DotNet-ThirdParty.txt](Licenses/DotNet-ThirdParty.txt). The QRCoder notice matches the [1.9.0 source license](https://github.com/Shane32/QRCoder/blob/9bfb5c881abce1ea64145ac14195929468c7fbdd/LICENSE.txt). System.Drawing.Common and System.Text.Encoding.CodePages ship the same .NET notices.

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 Ricardo Saracino.
