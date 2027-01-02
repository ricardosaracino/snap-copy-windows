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

Before submitting, check the privacy notice, sender list, photo preview and QR dialog against the current build. Use disposable data in both modes. Verify an older saved approval prompts again. After approval, confirm files upload automatically and that adding files keeps the existing link and Secure Copy key.

Check uploaded, failed, transferred and burned counts below the main buttons. Only a nonzero failure count should be red. Verify the original size, local expiration and green **Uploaded** or **Transferred** below each filename. Check that **Delete all** sits immediately left of **Burn all** at the top right. Hover over each control and compare its background with the mode menu. Toggle **Burn all** and check that its flame stays fuchsia while the individual flames switch between gray and orange. Confirm that a burn removes the row and retains the totals. Repeat after reconnecting. Cancel each deletion prompt first. Delete one test file with **×** and verify another file still downloads. Confirm **Delete all** and verify the link stops working and local originals remain intact.

Review the [five screenshots, app tile and hero](LISTING.md#listing-assets) under `docs/store/` before regenerating a release. Replace outdated files in place. Keep the numbered order and dimensions. Use [sample photos](../../tests/fixtures/photos/README.md) and simulated progress. Check the filenames and sizes, thumbnail preview, progress bar and QR dialog against the app. Decode the QR code offline and confirm it matches the inactive `snapcopy.example` address used for the capture. Keep personal data and real transfer URLs out of the images.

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

Launch Snap Copy from Start. No sign-in is required. Drag in one small sample file. Cancel the first upload notice and verify the file is absent. Add it again, choose Upload and verify that the file uploads in the list. Select Standard share. Check that the dialog is at most 384 px wide and the QR code is at most 256 px square. At 360 × 500, verify the whole code is visible with Close on the left and Copy link on the right below it. Scan the code and verify that Copy link gives the same address. In both send and receive modes, copy twice in quick succession. Verify that Copied returns to Copy link two seconds after the second click. Select Close and verify the file is still listed. Add another file with Choose files and confirm that both files appear under the same link.

Start a new transfer with the Snap Copy logo. Right-click a sample file and verify that Share with Snap Copy is a single command. Cancel the mode prompt and check that nothing uploads. Repeat and choose Secure Copy. Generate a passphrase, copy it with Ctrl+C and paste it into Confirm key. Save the test key separately. Select Continue, wait for the upload and choose Secure share. Open the link in the web app and unlock it with the separate key. Verify the filename, original and preview, then select Close in Snap Copy.

During a separate upload, select Pause and verify the button changes to Resume. Select Cancel and then Continue. Verify the upload stays paused. Change the flame for an earlier uploaded file. Check that the change takes effect without resuming. Select Resume and verify completed files are skipped. While uploading, select Cancel and then Continue. Check that uploading continues. Select Cancel again and choose Stop upload. Check that the window stays open and existing uploads remain accessible.

With the QR dialog open, choose Share with Snap Copy for another file in Explorer. Check that the dialog closes, the file joins the same link and the original files stay in the list. Repeat with both copy modes. Open the QR dialog again, choose Receive with Snap Copy from Explorer and verify that Snap Copy asks before leaving the link.

Right-click a folder and then empty space inside it in separate tests. Verify that Receive with Snap Copy opens Standard Copy directly with no submenu. Send a sample file, check the destination and verify that nothing is saved until you select Download. Check that files and mixed selections do not offer the receive command.

From an empty Start window, open the header menu and choose Receive with Standard Copy. Scan the private code on another device and send two sample files. Check that the sender’s deadline sits below the instructions and above the QR code. Shorten the window and check that the code shrinks before a scrollbar appears. Verify that the list updates automatically and the deadline disappears. Check that the saved, failed and burned counts below the buttons align with the left edge of the thumbnails and the progress bar is hidden. Toggle burn on the sender and verify that the flame updates without reloading the preview or changing selection. Check that both files show Pending in orange. Clear one checkbox and select Download. On first use, cancel the folder picker and check that nothing is saved. Try a subfolder and verify that Snap Copy rejects it. Select the Windows Downloads folder itself and choose Use Downloads. Verify that only the selected file appears directly in Downloads. Check that Windows did not create an app-specific subfolder. Check that the saved file shows Saved in green and the other stays Pending. The progress bar should disappear as soon as the download finishes. Use the other file’s download icon and check that it also saves directly to Downloads. In a separate test, interrupt the connection during a download. Verify that the file shows Failed in red, then restore the connection and retry. Confirm that the file returns to Pending and the failed count updates before the file shows Saved. Press Esc to close the invitation and confirm another upload cannot start. Restart the app and repeat with Secure Copy. Verify that the saved Downloads permission works without another prompt. Verify that the unlock screen explains which key to enter and that the key stays on this device. Check that the deadline sits below these instructions, above the Key label and aligned with the left edge of the field. Enter the sender’s key, test the reveal button and select Continue. Check a preview. Save one file with its download arrow and verify the bar disappears even with another file pending. Start two overlapping downloads. Check that the bar stays above the file rows while scrolling and disappears after both finish. Select a saved file and check that the bar reappears only when the download starts. Check that a new arrival leaves the bar hidden. Check that Sequential and Download have the same color. Choose Sequential and verify that the files go directly to Downloads and an existing file with the same name stays intact. Check that the new file shows only Saved and the list omits the destination path. Press Esc to return to the start screen.

Check the default 694 × 848 client area and a compact window. Check that the totals for 35 files uploaded and 35 transferred fit on one line beside **Private by Design**. Below 620 px, the privacy link moves under the totals. During uploads and downloads, verify a single 4 px progress bar between the top controls and the scrolling rows. Check that the two large buttons and the totals stay below the files in both lists. Check that deleting a file, deleting all files and changing burn settings use the same bar. Verify that the first visible row, scroll position and buttons stay in place as progress appears and clears. Check the bottom indicator while reading a file selection. At 360 px wide, hover over and press **Cancel**, **Pause** and **Resume** above the uploads. Check that each rounded highlight matches **Burn all** and stays clear of nearby controls. Verify that both lists expand as the window grows and that long lists show the slim scrollbar. Switch modes at 699 px wide, then resize above and below 694 px. Verify that the menu, QR code, key fields and both buttons stay inside the card. Compare the 12 px gaps between the 40 px file controls in both lists. At 360 px wide, check that the receive controls sit below the file details.

Hover over the remove button in the sender list. Check that the × stays gray inside a gray circle. In the receive list, check for a round fuchsia tint behind the download arrow and checkbox on hover. Check that Cancel at the top left is disabled before a download. Start one download, then confirm that Cancel is enabled and only that row is disabled. Check that Sequential and Download stay in place. Choose another file while the first is saving. Verify that overlapping requests save each file once and at most three files at a time. Clear a waiting checkbox to skip a queued file. Start a separate Sequential download, check that the list and header are disabled, then choose Cancel and verify that the controls work again.

Open the privacy notice and a mode switch confirmation at both the default size and a narrow window size. Check that the dialogs fit inside the card, the privacy notice scrolls to the last line and the buttons remain visible.

In the sender list, hover over Choose files and verify it brightens to `#EF79FF`. Hover over the logo and the mode selector. Both should stay fuchsia with a rounded `#201B24` background. Open the menu and check that the hovered row has a `#27272A` highlight inset 4 px from the border. Verify the hand cursor over each icon, label and description and the default cursor outside the menu. Hover over Private by Design, then tab to it. Verify its text and lock turn `#ED6AFF` in both cases and return to gray when the pointer and focus move away. Verify the menu offers four modes on the start screen, during key setup, while uploading, while paused and while receiving. In the sender list, open the menu. Choose a receive mode. Select Cancel and verify the selection remains. Check that selecting the title leaves the screen unchanged. Select the Snap Copy logo at the top left and confirm that Continue clears the selection without deleting the originals. Check that the same control asks before leaving an active invitation, key, upload or download link.

Repeat through Share → Snap Copy in File Explorer. This opens a separate transfer. Choose a mode, approve the upload if prompted, open the QR dialog, select Close and then Done. Return to the main app. Select Private by Design at the bottom right inside the selection card and verify that Privacy & sharing opens. Check that Read the privacy policy opens https://snapcopy.cc/privacy-policy and that Close leaves approval unchanged. Select the Ask before uploading again link. Reopen the dialog to verify the link is gone, then start a transfer and confirm the notice appears again.
