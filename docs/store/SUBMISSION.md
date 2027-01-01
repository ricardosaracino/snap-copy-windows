# Microsoft Store release

Use the existing [Snap Copy product](https://apps.microsoft.com/detail/9N5R51NHG5RN) in [Partner Center](https://partner.microsoft.com/dashboard). Snap Copy is a UWP app for Windows 10 build 17763 or later and Windows 11 on x64. The current source version is `2.2.0.0`.

| Identity                | Purpose                                                                   |
| ----------------------- | ------------------------------------------------------------------------- |
| `SnapCopy.Explorer`     | Local Debug deployment through [Run-SnapCopy.ps1](../../Run-SnapCopy.ps1) |
| `SnapCopy.StorePreview` | Packaging checks under `bin\Store\Preview`                                |
| `SnapCopy.SnapCopy`     | Partner Center submission under `bin\Store\Submission`                    |

Snap Copy opens from Start and accepts files from Explorer and Windows Share. The [packaging tool](../../Packaging/Tool/Program.cs) sets [`AppListEntry="default"`](https://learn.microsoft.com/en-us/uwp/schemas/appxpackage/uapmanifestschema/element-uap-visualelements) for preview and submission builds. It generates the app and packaging manifests and settings under `obj\Store`. Both native Explorer commands use the same identity and version as the app. Building leaves the source manifests and local registration unchanged.

## Build

Before distribution, verify the [file UUID contract](../../handoffs/file-uuids.md) on `/api/v2` for both Standard and Secure Copy. Test upload receipts, listings, previews and downloads, including replacement of a file with the same name.

Use Windows PowerShell from the repository root with the .NET 9 SDK, Visual Studio 2022 UWP and Windows Application Packaging Project tools, MSVC v143 and Windows SDK 10.0.19041.0. See [local setup](../../README.md#install-from-source).

For a preview, run the [offline checks](../../README.md#checks) and build with the preview identity. This works without a local Store configuration.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -Preview
```

For a submission, confirm **Product management → Product identity** before building.

| Field                  | Value                                             |
| ---------------------- | ------------------------------------------------- |
| Store ID               | `9N5R51NHG5RN`                                    |
| Package name           | `SnapCopy.SnapCopy`                               |
| Publisher              | `CN=4DD4191A-4972-42CF-B99D-7190391B892D`         |
| Publisher display name | Snap Copy                                         |
| Package family         | `SnapCopy.SnapCopy_ew3debd04epa4`                 |
| Privacy policy         | https://snapcopy.cc/privacy-policy                |
| Support                | [support@snapcopy.cc](mailto:support@snapcopy.cc) |

1. If the local file is missing, copy [StoreConfig.example.json](../../Packaging/StoreConfig.example.json) to `Packaging\StoreConfig.json`. Git ignores the local file. For another reservation, use `-ConfigPath` with your own configuration.
2. Check published packages, pending submissions and flights. Increase the version for a new update and [keep the fourth part zero](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements#package-version-numbering). Update the [app manifest](../../Package.appxmanifest), [packaging manifest](../../Packaging/Package.appxmanifest), the example and local configurations, the [release notes](LISTING.md) and version examples together. Preserve the previous upload and its matching symbols before rebuilding the same version.
3. Complete the [artwork and privacy review](#artwork-and-privacy-review). Validate the configured identity and listing inputs, then build the submission separately.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -ValidateOnly
if ($LASTEXITCODE) { throw 'Store validation failed' }
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1
if ($LASTEXITCODE) { throw 'Store build failed' }
```

## Artwork and privacy review

Before submitting 2.2.0.0, recapture the privacy notice and check the review, photo preview and sharing result against the current build. Test **Burn all**, individual flames, **View files**, reconnect and the completion totals in both modes with disposable data. Verify that **Burn all** sits at the top right of both lists. Switch between **View files** and **Show QR code**. Check that **Show QR code** sits opposite **Burn all** and **Delete all** and the heading gap and action buttons stay in place. Cancel each deletion prompt first. Delete one test file with **×** and check that another file still downloads. Confirm **Delete all** and verify that the link stops working and all local originals remain intact. Check that uploaded, failed, transferred and burned counts appear together in light gray under **Ready to share**. Only a nonzero failure count should be red. Under **View files**, check the original size and local expiration date and time below each filename, including for Secure Copy. Verify green **Uploaded** and **Transferred** labels and a brief red **Burned** label to the left of each flame. Check that the flame changes between gray and orange without replacing the status. Verify that an older saved approval prompts again.

Review the [five screenshots, app tile and hero](LISTING.md#listing-assets) under `docs/store/` before regenerating a release. Replace outdated files in place. Keep the numbered order and dimensions. Use [sample photos](../../tests/fixtures/photos/README.md) and simulated progress. Check the filenames and sizes, thumbnail preview, progress and result against the app. Decode the QR code offline and confirm it matches the inactive `snapcopy.example` address used for the capture. Keep personal data and real transfer URLs out of the images.

Follow the [Store image guidance](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images). When the interface changes, refresh the [README overview](../snap-copy-windows.png) alongside the screenshots. Keep the [GitHub previews, social graphics and alternate Store icons](../README.md) outside the listing and installable package. Check that the [package logos](../../Assets/README.md) match the active Store tile.

Review the [Windows privacy notes](../../PRIVACY.md), [upload notice](../../UploadPrivacy.cs), Store description and Partner Center answers against the [public policy](https://snapcopy.cc/privacy-policy) and [Store privacy requirements](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies#105-personal-information). Confirm the policy opens without signing in and reflects actual hosting, file access, retention, deletion and support practices. Check the direct policy URL in `AppSettings.json` and the Store configuration. If disclosure or data use changes materially, increase `ConsentVersion` and test an upgrade with an earlier approval.

## Submission files

The [package checks](../../Packaging/Tool/Package.cs) verify the identity, architecture, .NET Native and Visual C++ requirements, Start entry, activation contracts, file, folder and folder background commands, permissions, assets, licenses, privacy URL and SHA-256 block maps. Each payload file must appear exactly once in the block map. The companion MSIX also requires matching x64 or neutral dependencies. Keep the .NET Native dependency checks when upgrading the UWP metapackage.

Find the submission in `bin\Store\Submission`. Preview builds produce the same layout under `bin\Store\Preview` with a separate identity.

| File                                          | Purpose                                                                |
| --------------------------------------------- | ---------------------------------------------------------------------- |
| `SnapCopy.Package_2.2.0.0_x64.msixupload`     | Partner Center **Packages** archive with the MSIX and matching symbols |
| `*.msixupload.sha256`                         | Local archive integrity check                                          |
| `SnapCopy.Package_2.2.0.0_x64_Test\`          | Local certification MSIX, dependencies and deployment tools            |
| `Listing\01-*.png` through `Listing\05-*.png` | Five 1920 × 1080 desktop screenshots                                   |
| `Listing\AppTile.png`                         | Transparent 300 × 300 tile                                             |
| `Listing\snap-copy-super-hero-3840x2160.png`  | 3840 × 2160 hero image                                                 |
| `Listing\LISTING.md`                          | English listing, features, keywords, captions and release notes        |
| `Listing\PRIVACY.md`                          | Windows privacy summary for reference                                  |

The [listing exporter](../../Packaging/Tool/Listing.cs) checks format and dimensions before replacing the seven images. To refresh only the submission listing from the checked-in files, run `dotnet run --project Packaging/Tool -- listing`. This leaves the upload and its checksum untouched.

## Validate and certify

Verify the submission checksum, compare the seven exported PNGs byte for byte and run the package regression tests. The Explorer tests load native code from a trusted local build without installing it. For a preview set `$mode` to `'Preview'`.

```powershell
$mode = 'Submission'
$folder = Join-Path '.\bin\Store' $mode
$config = if ($mode -eq 'Preview') { '--preview' } else { 'Packaging\StoreConfig.json' }
$version = if ($mode -eq 'Preview') {
    ([xml](Get-Content -Raw .\Packaging\Package.appxmanifest)).Package.Identity.Version
} else {
    (Get-Content -Raw -LiteralPath $config | ConvertFrom-Json).version
}
$base = "SnapCopy.Package_$($version)_x64"
$upload = Get-Item -LiteralPath "$folder\$base.msixupload" -ErrorAction Stop
$test = Join-Path $folder "$($base)_Test\$base.msix"
$sum = (Get-Content -LiteralPath "$($upload.FullName).sha256" -Raw -ErrorAction Stop).Trim()
$hash = (Get-FileHash -LiteralPath $upload.FullName -Algorithm SHA256 -ErrorAction Stop).Hash
if ($sum -ne "$hash  $($upload.Name)") { throw 'Store upload checksum mismatch' }

$images = @(Get-ChildItem .\docs\store\*.png)
if ($images.Count -ne 7 -or @(Get-ChildItem "$folder\Listing\*.png").Count -ne 7) {
    throw 'Expected seven listing images'
}
foreach ($image in $images) {
    $copy = Get-FileHash -LiteralPath "$folder\Listing\$($image.Name)" -ErrorAction Stop
    if ($copy.Hash -ne (Get-FileHash -LiteralPath $image.FullName).Hash) { throw $image.Name }
}

dotnet run --project tests/Packaging.Tests -- $upload.FullName $config
if ($LASTEXITCODE) { throw 'Archive checks failed' }
dotnet run --project tests/ShellExtension.Tests -- --package $upload.FullName
if ($LASTEXITCODE) { throw 'Upload Explorer checks failed' }
dotnet run --project tests/ShellExtension.Tests -- --package $test
if ($LASTEXITCODE) { throw 'Test MSIX Explorer checks failed' }
```

Run the [Windows App Certification Kit](https://learn.microsoft.com/en-us/windows/uwp/debug-test-perf/windows-app-certification-kit) in an elevated interactive session on a test PC. Use the submission companion MSIX. Keep the upload unchanged if test deployment requires a separately signed copy with a matching publisher.

```powershell
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
$report = Join-Path $PWD 'bin\Store\certification.xml'
& $kit reset
if ($LASTEXITCODE) { throw 'Certification Kit reset failed' }
$started = Get-Date
& $kit test -appxpackagepath (Resolve-Path -LiteralPath $test).Path -reportoutputpath $report
if ($LASTEXITCODE -or (Get-Item -LiteralPath $report -ErrorAction Stop).LastWriteTime -lt $started) {
    throw 'Check the Certification Kit output and report before submitting'
}
```

Review every result in the report. On supported Windows versions, test a fresh install, an update from the current Store version and uninstall. Check the installed Explorer commands with `dotnet run --project tests/ShellExtension.Tests`. Exercise canceled approval, reset, retry and partial failure using non-sensitive samples.

## Submit in Partner Center

1. Upload only the submission `.msixupload` to **Packages**. Check the identity, architecture, version, target devices and validation results.
2. Use the [English listing](LISTING.md). Upload the five screenshots in numeric order with their captions and add the app tile and hero image separately. Confirm the support and public privacy URLs.
3. Supply the capability explanation and reviewer steps below. Review age ratings, markets, pricing and rollout settings. Resolve warnings before submitting for certification.

## Restricted capability explanation

### runFullTrust

Snap Copy registers an x64 IExplorerCommand DLL through packaged COM. Windows hosts it in a COM surrogate. The commands check shell attributes and pass the selected files or a single destination folder to the UWP app through Windows file activation. The DLL never opens file contents or contacts the upload service. The UWP app uses internetClient to upload over HTTPS after the user approves sharing. Snap Copy requires neither administrator privileges nor broad file system access.

## Notes for certification

Launch Snap Copy from Start. No sign-in is required. Drag one small sample file into the window. Right-click another file with a different name in File Explorer and choose Share with Snap Copy. Remove one file, add it back with Choose files and select Standard share. On first use, cancel the notice and verify that the selection remains. Select Standard share again, accept the notice and keep the window open. Check that Close and Copy link sit 24 px below the QR code. Verify the same gap above Choose files, the upload controls and the receive buttons at the default window size. Scan the code and verify that Copy link gives the same address. On both send and receive screens, check that the label changes to Copied for two seconds and then returns to Copy link. Copy twice in quick succession and time the reset from the second click. Select Close and check that both files remain available.

Right-click a sample file and verify that Share with Snap Copy appears as a single command. Select it, open the menu at the top right, choose Send with Secure Copy and cancel. Verify the file remains selected for Standard share. Choose Send with Secure Copy again, generate a passphrase, copy it with Ctrl+C and paste it into Confirm key. Save the test key separately. Select Continue and then Secure share. Open the secure link in the web app and unlock with the separate key. Verify the filename, original and preview, then select Close in Snap Copy.

During a separate sample upload, select Pause. Verify the right button changes to Resume and the upload icon remains visible. Select Cancel, then Continue in the dialog. Verify the upload stays paused. Select Resume on the upload screen and check that completed files are skipped. While uploading, select Cancel and then Continue in the dialog. Check that the upload keeps running. Select Cancel again, choose Close and verify that the window closes.

While a result is open, choose Share with Snap Copy for another file in Explorer. Select Cancel and verify that the QR code and Copy link button stay visible. Repeat and select Continue. Check that the new selection opens for review and waits for you to choose a sharing mode.

Right-click a folder and then empty space inside it in separate tests. Verify that Receive with Snap Copy opens Standard Copy directly with no submenu. Send a sample file, check the destination and verify that nothing is saved until you select Download. Check that files and mixed selections do not offer the receive command.

From an empty Start window, open the header menu and choose Receive with Standard Copy. Scan the private code on another device and send two sample files. Check that the sender’s deadline sits below the instructions and above the QR code. Shorten the window and check that the code shrinks before a scrollbar appears. Verify that the list updates automatically and the deadline disappears. Check that the saved, failed and burned counts align with the left edge of the thumbnails and the progress bar spans the width directly below the counts. Toggle burn on the sender and verify that the flame updates without reloading the preview or changing selection. Check that both files show Pending in orange. Clear one checkbox and select Download. On first use, cancel the folder picker and check that nothing is saved. Try a subfolder and verify that Snap Copy rejects it. Select the Windows Downloads folder itself and choose Use Downloads. Verify that only the selected file appears directly in Downloads. Check that Windows did not create an app-specific subfolder. Check that the saved file shows Saved in green and the other stays Pending. Use the other file’s download icon and check that it also saves directly to Downloads. In a separate test, interrupt the connection during a download. Verify that the file shows Failed in red, then restore the connection and retry. Confirm that the file returns to Pending and the failed count updates before the file shows Saved. Press Esc to close the invitation and confirm another upload cannot start. Restart the app and repeat with Secure Copy. Verify that the saved Downloads permission works without another prompt. Verify that the unlock screen explains which key to enter and that the key stays on this device. Check that the deadline sits below these instructions, above the Key label and aligned with the left edge of the field. Enter the sender’s key, test the reveal button and select Continue. Check a preview and verify that the progress bar stays under the counts while scrolling. Save every file and verify that the progress bar disappears. Select a saved file and check that the bar reappears only when the download starts. Check that a new arrival also restores the bar. Check that Sequential and Download have the same color. Choose Sequential and verify that the files go directly to Downloads and an existing file with the same name stays intact. Check that the new file shows only Saved and the list omits the destination path. Press Esc to return to the start screen.

Compare the upload and receive icons with the four menu items. The arrow points up for uploads and down for receiving. Secure Copy shows the arrow inside a shield. Pause and resume an upload and check that the icon stays the same.

Hover over the remove button in file review. Check that the × stays gray inside a gray circle. In the receive list, check for a round fuchsia tint behind the download arrow and checkbox on hover. Start one download and confirm that only that row is disabled. Choose another file while the first is saving. Verify that overlapping requests save each file once and at most three files at a time. Clear a waiting checkbox to skip a queued file. Start a separate Sequential download, check that the list and header are disabled, then choose Cancel and verify that the controls work again.

Open the privacy notice and a mode switch confirmation at both the default size and a narrow window size. Check that the dialogs fit inside the card, the privacy notice scrolls to the last line and the buttons remain visible.

In review, hover over Choose files and verify it brightens to `#EF79FF`. Hover over the logo and the mode selector. Both should stay fuchsia with a rounded `#201B24` background. Open the menu and check that the hovered row has a `#27272A` highlight inset 4 px from the border. Verify the hand cursor over each icon, label and description and the default cursor outside the menu. Hover over Private by Design, then tab to it. Verify its text and lock turn `#ED6AFF` in both cases and return to gray when the pointer and focus move away. Verify the menu offers four modes on review, key setup, upload, pause, receive and result screens. During file review, open the menu. Choose a receive mode. Select Cancel and verify the selection remains. Check that selecting the title leaves the screen unchanged. Select the Snap Copy logo at the top left and confirm that Continue clears the selection without deleting the originals. Check that the same control asks before leaving an active invitation, key, upload or download link.

Repeat through Share → Snap Copy in File Explorer. This opens a separate preview. Verify removal before upload and select Close on the result screen. Select Private by Design at the bottom right inside the selection card and verify that Privacy & sharing opens. Check that Read the privacy policy opens https://snapcopy.cc/privacy-policy and that Close leaves approval unchanged. Select the Ask before uploading again link. Reopen the dialog to verify the link is gone, then start a transfer and confirm the notice appears again.
