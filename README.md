# Snap Copy for Windows

Share files from your PC to your phone with a QR code or download link.

[Get Snap Copy from Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN) · [Privacy policy](https://snapcopy.cc/privacy-policy) · [Contact support](mailto:support@snapcopy.cc)

Open **Snap Copy** from Start and drag in files, or right-click files in Explorer and choose **Share with Snap Copy**. Review the selection and select **Upload**. When **Ready to share** appears, scan the QR code with your phone or choose **Copy link**.

| Preview a photo | Share by QR code or link |
| :---: | :---: |
| [![Hovering over the third thumbnail opens a large preview of Mountain reflections.jpg](docs/images/photo-preview.png)](docs/images/photo-preview.png) | [![Ready to share shows a QR code, a download link and the Copy link and Done buttons](docs/images/ready-to-share.png)](docs/images/ready-to-share.png) |

The screenshots show a simulated transfer of [14 sample photos](tests/fixtures/photos/README.md). The example QR code and link won’t download files.

## Features

- Drag files into the app or select **Choose files** to browse for them.
- Use **Share with Snap Copy** in File Explorer to start a selection or add to an open preview.
- Review thumbnails, filenames and sizes before uploading. The file count and total size appear in the top right as you add or remove files.
- Continue using **Share → Snap Copy** from the Windows share dialog or Explorer toolbar.
- See the current filename and overall upload percentage during transfers.
- Scan a QR code or copy the download link after uploading.
- Automatically retry each failed file once, then continue uploading the remaining files.
- See the uploaded file count and any failure details after the progress bar disappears.
- Share any file type. Snap Copy skips folders and duplicate filenames and explains what it skipped.
- Review what the service receives before the first transfer and reset your choice through **Privacy & sharing**.

## Requirements

- Windows 10, build 17763 or later, or Windows 11, on **x64**.
- An internet connection for uploads and downloads.
- To build: Visual Studio 2022 with the UWP C# development tools, Windows Application Packaging Project tools, **MSVC v143 x64/x86 C++ build tools**, and Windows SDK **10.0.19041.0**.
- The [release packaging tool](Packaging/Tool) and console tests use the **.NET 9 SDK**.
- Windows 11 provides the modern context menu; Windows 10 uses its classic context menu.
- Windows **Developer Mode** enabled for local development deployment. Store installations do not require it.

## Install from Microsoft Store

Open [Snap Copy](https://apps.microsoft.com/detail/9N5R51NHG5RN) on your x64 Windows PC and choose **Install**. Windows manages updates. You can launch Snap Copy from Start or share files from File Explorer.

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

The script registers the latest build and refreshes Explorer's associations. Changed development builds receive a higher local package revision so Windows refreshes the native command registration. Finish any active uploads before redeploying; deployment closes the running app. `-NoLaunch` skips opening the app, and `-SkipBuild` deploys the most recently generated local package.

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

1. Open **Snap Copy** from Start. Drop files anywhere in the window or select **Choose files** to browse. You can also start here by choosing **Share with Snap Copy** in File Explorer.
2. Hover over a thumbnail for a larger preview, filename and size. Move off the thumbnail or scroll to dismiss it. Drop more files anywhere in the window, select **Choose files** or use the Explorer command. Select **×** beside a file to remove it. Your originals stay on disk.
3. Select **Upload**. The app waits for this step on every transfer. If the upload notice appears, select **Upload** to continue or **Cancel** to return to the preview without sending anything.
4. Keep the window open while files upload. Scan the QR code or choose **Copy link** when the transfer finishes.
5. Save the link if you still need it, then select **Done** to close the window. Closing the window leaves the uploaded files on the server.

| Choose files | Review the selection | Track the upload |
| :---: | :---: | :---: |
| [![Snap Copy prompts you to drop files anywhere or choose files](docs/images/launch-instructions.png)](docs/images/launch-instructions.png) | [![Thumbnails, sizes and remove buttons for a selection of 14 photos totaling 774.4 KB](docs/images/review-files.png)](docs/images/review-files.png) | [![Snap Copy uploading Breaking waves.jpg, file 6 of 14, at 65% overall progress](docs/images/uploading-files.png)](docs/images/uploading-files.png) |

Windows **Share → Snap Copy** opens a separate preview. You can remove files, cancel, or upload the selection. Use **Done** to close that share window. To combine files from multiple folders, use Start or **Share with Snap Copy**.

Launching the app again keeps the open preview or transfer. Once uploading starts, the Explorer command leaves the transfer and its download link in place. To share more files, select **Done** when the transfer finishes, then reopen Snap Copy or use the Explorer command again.

On the file selection screen, open **Privacy & sharing** below the card to review how files are transferred or choose **Ask before uploading again**. Resetting applies to future transfers. It leaves existing uploads and active transfers alone. Both this dialog and the upload notice link to the [Snap Copy privacy policy](https://snapcopy.cc/privacy-policy).

The app requests a **550 × 713** content area in effective pixels, matching the completed upload screen. Startup, uploading, and results use the same window size without resizing between states. Windows adds its title bar and frame and may constrain the size to fit the display. The progress bar disappears after uploading, and the result remains scrollable when needed.

If an upload fails, Snap Copy retries that file once from the beginning. A second failure appears in the failure details, and the remaining files continue uploading. The final QR code and link include the successfully uploaded files. To retry failed files, save any successful link, select **Done**, then share the failed files again from Explorer. Closing the window does not preserve progress for a later session.

### File selection and sharing

- Select individual files, not folders. To share a folder, create a ZIP archive first.
- Filenames must be unique, ignoring letter case. Snap Copy keeps the first file and skips later matches. Remove the first file to replace it, or rename one on disk to include both.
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

[PreviewView.xaml](PreviewView.xaml) handles the selection screen. [FileSelection.cs](FileSelection.cs) pairs files with their metadata and creates an ordered snapshot for upload. [ShareView.xaml](ShareView.xaml) displays progress and results. [App.xaml.cs](App.xaml.cs) handles activation and transfers, [UploadRetry.cs](UploadRetry.cs) manages retries, and [ActivationError.cs](ActivationError.cs) reports failures through the share host or app window. Console test projects under `tests/` are separate from the packaged app.

## Contributing

Issues and pull requests are welcome. Include your Windows version, reproduction steps, and any error message when reporting a problem.

For changes to the share flow, build and deploy the app, then manually check:

1. Launch from Start and drag files over the window. Check that the fuchsia overlay clears when you leave or drop. Add enough files to scroll using the picker and the Explorer command. Remove a file near the bottom and check that the list keeps its position and the count and size update in the header. Remove the remaining files individually and verify that the totals disappear and an empty selection cannot upload. Repeat with a previous privacy approval.
2. Share two small files with distinct names through each entry point. Confirm that the preview waits for **Upload**, then check upload progress, scan the QR code and download both files.
3. Interrupt an upload and confirm it is retried once. If both attempts fail, confirm the failed count increases and the remaining files are attempted.
4. Hover over the first and last visible thumbnails in a long list. Confirm the preview stays inside the list and leaves the remove buttons accessible. Scroll, resize the window and move quickly between thumbnails to check for stale previews. Confirm that folders show a warning and duplicate filenames are skipped silently.
5. Check **Copy link** and the layout in a narrow window. After both successful and failed transfers, confirm that **Done** closes the window in the app and in Windows Share. Reopen the app from Start and check that the list is empty. The progress bar should disappear after completion. When all uploads fail, no QR code or share link should appear.
6. Reset the upload choice through **Privacy & sharing**, start a new transfer, and confirm that **Cancel** sends no files. Repeat and accept the disclosure to confirm uploading resumes normally.
7. Launch the app again while a transfer is open and confirm its screen remains visible. Share a second selection before closing the first and confirm the existing transfer and link are preserved.

Run the offline checks for file selection, progress, retries, activation errors, Store configuration and sideload bundles with the .NET 9 SDK.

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

Add `-- --invoke` to the installed-command test to send two generated sample files to the installed app. This build opens the preview and waits for **Upload**. Older versions may upload immediately. The sample folder is retained for manual cleanup after testing. The other test commands run without uploading files.

See the [bundle guide](releases/latest/download/BUILD.md#test-bundle-generation) for runtime recovery and archive integrity checks. To test a built submission, pass the upload to the [Store regression checks](docs/store/SUBMISSION.md#validate-and-certify). The [audit record](docs/store/AUDIT.md) lists previous results and their limits.

## Related projects and credits

- [Snap Copy web app](https://github.com/ricardosaracino/snap-copy)
- [Snap Copy API](https://github.com/ricardosaracino/snap-copy-api)

The [screenshot photos](tests/fixtures/photos/README.md) are covered by the [Unsplash License](https://unsplash.com/license).

The package icons are derived from [the Snap Copy web app icon](https://github.com/ricardosaracino/snap-copy/blob/main/src/icon.png). Their MIT license is included in [Assets/LICENSE.txt](Assets/LICENSE.txt).

The [Windows icon assets](Assets/README.md) include scaled Start and Store logos, transparent taskbar variants for light and dark themes, and a multi-size ICO shared by the executable and Explorer command.

Packaged dependency notices are included in [Licenses/QRCoder.txt](Licenses/QRCoder.txt), [Licenses/DotNet.txt](Licenses/DotNet.txt), and [Licenses/DotNet-ThirdParty.txt](Licenses/DotNet-ThirdParty.txt). The QRCoder notice matches the [1.9.0 source license](https://github.com/Shane32/QRCoder/blob/9bfb5c881abce1ea64145ac14195929468c7fbdd/LICENSE.txt). System.Drawing.Common and System.Text.Encoding.CodePages ship the same .NET notices.

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 Ricardo Saracino.
