# Snap Copy for Windows

Send files from a Windows PC to a phone or another device with one QR code or download link. Review the files before uploading, then choose whether recipients also need a key. No account is required.

**[Download Snap Copy for Windows from the Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN)**

[Share files](#share-files) · [Privacy](PRIVACY.md) · [Architecture](#architecture) · [Install from source](#install-from-source) · [Store build](#microsoft-store-build) · [Support](mailto:support@snapcopy.cc) · [MIT license](LICENSE)

<table>
  <tr>
    <td>
      <a href="docs/store/01-choose-files.png">
        <img src="docs/store/01-choose-files.png" alt="Snap Copy with a drop area and buttons to choose files or start Secure Copy" />
      </a>
    </td>
    <td>
      <a href="docs/store/02-review-files.png">
        <img src="docs/store/02-review-files.png" alt="Reviewing 14 selected files and their total size before sharing" />
      </a>
    </td>
  </tr>
  <tr>
    <td>
      <a href="docs/store/03-photo-preview.png">
        <img src="docs/store/03-photo-preview.png" alt="A larger photo preview over the list of selected files" />
      </a>
    </td>
    <td>
      <a href="docs/store/04-uploading-files.png">
        <img src="docs/store/04-uploading-files.png" alt="Upload progress with the current file and the Cancel Upload button" />
      </a>
    </td>
  </tr>
  <tr>
    <td colspan="2">
      <a href="docs/store/05-ready-to-share.png">
        <img src="docs/store/05-ready-to-share.png" alt="Ready to share with the QR code and download link for 14 uploaded files" />
      </a>
    </td>
  </tr>
</table>

The screenshots show a [simulated transfer](docs/snap-copy-windows.png) of [14 sample photos](tests/fixtures/photos/README.md). The example QR code and link are inactive.

## Share files

Install [Snap Copy](https://apps.microsoft.com/detail/9N5R51NHG5RN) on **Windows 10 build 17763 or later, or Windows 11, x64**. The Microsoft Store handles updates. Uploads and downloads require an internet connection.

| Where you start   | What to do                                                                                |
| ----------------- | ----------------------------------------------------------------------------------------- |
| Start → Snap Copy | [Drop files into the window](docs/store/01-choose-files.png) or select **Choose Files**.  |
| File Explorer     | Choose **Share with Snap Copy**. Repeat before uploading to add files from other folders. |
| Windows Share     | Select **Share → Snap Copy** to review a separate selection.                              |

Choose individual files or compress a folder into a ZIP first. Snap Copy lists files from oldest to newest by modification time. It keeps the first file with a given name, ignoring capitalization. Rename one to include both copies.

### Choose who can read the files

| Mode                        | What you send                                 | Who can read the files                          |
| --------------------------- | --------------------------------------------- | ----------------------------------------------- |
| **Standard Copy** (default) | A link or QR code                             | The service and anyone with the link or QR code |
| **Secure Copy**             | A link or QR code, plus a key sent separately | Recipients with both the link and key           |

Select **Secure Copy** beside **Choose Files** or at the bottom right of the review screen. Enter your own key or select **Generate Passphrase**. Snap Copy encrypts the files, names and supported image previews on your PC before upload.

**Save the key before copying the link.** With the key visible, press **Ctrl+C** or choose **Copy key**. Paste it into **Confirm key** and select **Continue**. Copying the link replaces the key on the clipboard. Snap Copy cannot recover a lost key. Switching back to **Standard Copy** discards the key and keeps your selection.

### Review and upload

1. [Check the file count and total size](docs/store/02-review-files.png). Hover over a thumbnail for a [larger photo preview](docs/store/03-photo-preview.png). Select **×** to remove an item from the list. The original stays on disk.
2. Select **Standard Share** or **Secure Share**. If the upload notice appears, review it and choose **Upload** to continue or **Cancel** to return to the list.
3. Keep the window open and [follow the upload](docs/store/04-uploading-files.png). Snap Copy retries temporary failures once. Select **Cancel Upload** to see how many files finished. Choose **Continue** to resume with the interrupted file or **Close** to exit Snap Copy. Files already uploaded stay on the server until they expire.
4. When [Ready to share](docs/store/05-ready-to-share.png) appears, scan the QR code or choose **Copy Link**. For Secure Copy, send the key separately. Select **Done** to close the window.

### Start another transfer from File Explorer

If you choose **Share with Snap Copy** while an upload or its result is open, Snap Copy asks **Start a new transfer?**

- **Cancel** keeps the current transfer open. Choose this if you need to copy its link.
- **Continue** stops any unfinished upload and opens the new files for review. Choose the sharing mode again before uploading them.

The next transfer gets its own link. Files already uploaded remain available through the previous link until they expire.

[See the confirmation dialog](docs/new-transfer.png)

### Check the result

- **Some files failed.** Check the file count and the list of errors. Start another transfer for the missing files.
- **No files shared** or **Check transfer**. Read the message under the heading. Snap Copy shows a link only when it can match at least one upload receipt to an available file.
- **Files unavailable.** Files expire individually, normally after an hour. If a recipient still needs a file, share it again from the original.

### Privacy and upload approval

1. Select **Private by Design** at the bottom left of the start or review screen.
2. In **Privacy & sharing**, select **Ask before uploading again** to restore the notice for both modes. This link appears only when you have saved approval. Choose **Close** to keep your current setting.

<table>
  <tr>
    <td>
      <a href="docs/privacy-start.png">
        <img src="docs/privacy-start.png" width="340" alt="Snap Copy start screen with Private by Design at the bottom left" />
      </a>
    </td>
    <td>
      <a href="docs/privacy-and-sharing.png">
        <img src="docs/privacy-and-sharing.png" width="340" alt="Privacy and sharing dialog with Ask before uploading again and Close" />
      </a>
    </td>
  </tr>
</table>

Resetting approval changes future prompts and leaves existing uploads in place. Read the [Windows privacy policy](PRIVACY.md) and the [service privacy policy](https://snapcopy.cc/privacy-policy).

## Architecture

[`App`](App.xaml.cs) opens [`PreviewView`](PreviewView.xaml.cs) from Start, the [Explorer command](ShellExtension/ShareCommand.cpp) or Windows Share. The preview loads [public limits](TransferSettings.cs) and maintains the [file selection](FileSelection.cs). After [approval](UploadPrivacy.cs), the app passes the reviewed files and their total size to [`Transfer`](Transfer.cs). It runs the [queue](UploadQueue.cs), tracks [progress](TransferProgress.cs) and updates [`ShareView`](ShareView.xaml).

When File Explorer sends another selection during a transfer, [`ShareView`](ShareView.xaml.cs) asks for confirmation. Only **Continue** replaces the transfer with a fresh preview. Unloading the transfer stops any unfinished upload.

Dashed arrows mark the Secure Copy path. Both modes use [`TransferApi`](TransferApi.cs) to check which uploaded files remain available.

```mermaid
flowchart TD
  Start --> App
  explorer[File Explorer] --> command[ShareCommand]
  command -->|ActivateForFile| App
  share[Windows Share] --> App
  App --> preview[PreviewView]
  App -->|New selection during transfer| replace{Start a new transfer?}
  replace -->|Cancel| ShareView
  replace -->|Continue| preview
  preview --> FileSelection
  preview --> settings[TransferSettings]
  settings -->|Public limits| api[TransferApi]
  preview --> consent[UploadPrivacy]
  preview -.-> key[SecureKeyView]
  consent -->|Approved| transfer[Transfer]
  key -.-> session[SecureTransfer]
  transfer -.-> session
  transfer --> ShareView
  transfer --> UploadQueue
  transfer --> TransferProgress
  transfer --> api
  transfer -.-> secure[SecureUpload]
  secure -.-> session
  api -->|/api/v2| backend[Snap Copy API]
  api -.->|/api/v2/secure| backend
```

[`SecureKeyView`](SecureKeyView.xaml.cs) creates a [`SecureTransfer`](SecureTransfer.cs) session. [`SecureUpload`](SecureUpload.cs) stages one encrypted file at a time and prepares optional encrypted WebP previews. A retry reuses the encrypted filename. The recipient enters the key separately in the browser.

### Requests and download links

Production requests use `https://snapcopy.cc/api/v2`. The initial `GET /environment` loads public limits once per app session. The remaining paths are relative to that API base.

| Operation                   | Standard Copy           | Secure Copy                    |
| --------------------------- | ----------------------- | ------------------------------ |
| Create transfer             | `PUT /transfer/{uuid}`  | `PUT /secure/transfer/{uuid}`  |
| Publish encryption settings | —                       | `PUT /secure/manifest/{uuid}`  |
| Upload a file               | `POST /upload/{uuid}`   | `POST /secure/upload/{uuid}`   |
| List available files        | `GET /download/{uuid}`  | `GET /secure/download/{uuid}`  |
| Recheck the deadline        | `HEAD /transfer/{uuid}` | `HEAD /secure/transfer/{uuid}` |

The client sends the sender token only with manifest and upload requests. It releases the token when uploads finish. Public checks match each receipt to a listing by `slug` and check both the file expiry and transfer deadline. The app draws the QR code locally from the same public web address used by **Copy Link**, either `/download/{uuid}` or `/secure/download/{uuid}`. Neither includes the API prefix, sender token or key.

## Install from source

Enable Windows Developer Mode for local registration. Install Visual Studio 2022 or Build Tools with UWP C# tools, Windows Application Packaging Project tools, MSVC v143 x64/x86 and Windows SDK 10.0.19041.0. The Store packaging tool and console tests use the .NET 9 SDK.

From the repository root, run this command in Windows PowerShell.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Run-SnapCopy.ps1
```

[Run-SnapCopy.ps1](Run-SnapCopy.ps1) builds the Debug x64 package, registers it for the current user, refreshes Explorer and launches Snap Copy. Run it again to update. Finish any transfers first because registration closes the running app. Use `-NoLaunch` to skip opening the window or `-SkipBuild` to register the last local build. Keep the registered layout in `bin\x64\Debug\PackagedLocal` in place.

For local server testing, start the API on port 3000 and the web app on port 4200, then run the following command.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Run-SnapCopy.ps1 -LocalServer
```

This Debug deployment enables loopback for `SnapCopy.Explorer` and connects directly to `http://localhost:3000` without the web proxy prefix. Download links and QR codes open `http://localhost:4200` and work only on the same PC. The upload notice identifies the local server, and the app remembers local approval separately. **Privacy & sharing** describes the Microsoft Store app and links to the [production privacy policy](https://snapcopy.cc/privacy-policy).

The local server build uses `bin\x64\Debug\PackagedLocalServer`. Pass both `-LocalServer` and `-SkipBuild` to reuse that build. Omit `-LocalServer` to return to snapcopy.cc. To remove the development loopback exemption, run `CheckNetIsolation.exe LoopbackExempt -d "-n=$((Get-AppxPackage SnapCopy.Explorer).PackageFamilyName)"`.

The local app (`SnapCopy.Explorer`) and Store app (`SnapCopy.SnapCopy`) have separate settings. Installing both can show duplicate share commands. Check which build you are testing before sharing files.

If Windows reports [`0x80073CFB`](https://learn.microsoft.com/en-us/windows/win32/appxpkg/troubleshooting) during local registration, check `Get-AppxPackage -Name SnapCopy.Explorer | Select-Object Version, IsDevelopmentMode`. A previously installed package with the same identity can block development registration. Finish any transfers and save anything you need before removing that older installation. Uninstalling can clear its local settings.

In Visual Studio, open [snap-copy-windows.sln](snap-copy-windows.sln), select **Debug**, **x64** and **Local Machine**, then deploy **SnapCopy.Package**. To build without registering the app, run this command in Visual Studio 2022 Developer PowerShell.

```powershell
msbuild .\Packaging\SnapCopy.Package.wapproj /restore /p:Configuration=Debug /p:Platform=x64
```

## Development

- The Explorer command uses `IExplorerCommand` in a Windows COM surrogate. The reserved `.snapcopy` association enables activation without claiming common file types. The [packaging manifest](Packaging/Package.appxmanifest) adds packaged COM registration and `runFullTrust` to the [app contracts](Package.appxmanifest). The [app project](snap-copy-windows.csproj) tracks the manifest content and native build inputs so repeated packaging steps can reuse the command safely across builds.
- Both modes share [progress tracking](TransferProgress.cs) and a [single retry for temporary failures](UploadRetry.cs). Uploads use a multipart `file` field and an optional encrypted `thumbnail`.
- Secure Copy uses libsodium to wrap a random transfer key with Argon2id and XChaCha20-Poly1305, encrypt filenames and stream 1 MiB records. It publishes the v2 manifest before uploading files.

### Checks

Follow [AGENTS.md](AGENTS.md) for formatting, lint and build checks. Run the offline suites from the repository root.

```powershell
dotnet run --project tests/UploadRetry.Tests
dotnet run --project tests/Transfer.Tests
dotnet run --project tests/ActivationError.Tests
dotnet run --project tests/Packaging.Tests
```

The suites cover selection, photo previews, v2 requests and errors, secure framing, retry and progress behavior, activation errors, Store configuration, dependencies, checksums and listing files. The transfer tests use a local HTTP filter so no files leave the PC.

To test the Explorer command before installation, pass a trusted local `.msix` or `.msixupload` to `dotnet run --project tests/ShellExtension.Tests -- --package <path-to-package>`. The [Store guide](docs/store/SUBMISSION.md#validate-and-certify) covers release package checks.

For UI changes, check drag-and-drop, scrolling, file removal, duplicate names, thumbnail placement near the edges, and narrow windows. Try all three entry points. Confirm that canceling the upload notice preserves the selection and sends no files. Use non-sensitive samples for any live test.

## Microsoft Store build

Microsoft Store is the distribution channel for Snap Copy. Use a preview to exercise Store packaging with a separate identity and no Partner Center configuration.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -Preview
```

The [packaging tool](Packaging/Tool/Program.cs) verifies the upload archive and companion test package under `bin\Store\Preview`. It leaves the registered app unchanged. For a release, follow the [submission guide](docs/store/SUBMISSION.md) to configure the reserved identity, review the [listing and seven images](docs/store/LISTING.md#listing-assets), build the upload and complete certification checks.

## Credits and license

Snap Copy for Windows works with the [web app](https://github.com/ricardosaracino/snap-copy) and [API](https://github.com/ricardosaracino/snap-copy-api). The [Windows icons](Assets/README.md) derive from the [web app icon](https://github.com/ricardosaracino/snap-copy/blob/main/src/icon.png) under its [MIT license](Assets/LICENSE.txt). See the [artwork guide](docs/README.md) for the Windows, Store and GitHub graphics and the [sample photo list](tests/fixtures/photos/README.md) for photo credits.

The package includes notices for [Open Sans](Licenses/OpenSans.txt), [libsodium](Licenses/libsodium.txt), [WebP](Licenses/WebP.txt), the [English passphrase list](Licenses/Bip39.txt), [QRCoder](Licenses/QRCoder.txt), [.NET](Licenses/DotNet.txt) and [third-party components](Licenses/DotNet-ThirdParty.txt).

Copyright © 2026 Ricardo Saracino. Licensed under the [MIT License](LICENSE).
